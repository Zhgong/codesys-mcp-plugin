<#
.SYNOPSIS
    Safe Public Release Synchronization Tool
.DESCRIPTION
    Safely synchronizes approved commits from private development to the public repository.
    Enforces the Gatekeeper security checks before prompting for confirmation.
    Supports -FilterIgnored to automatically strip internal files (wiki/, roadmaps) during release.
#>
[CmdletBinding()]
param (
    [string]$Branch = "",
    [string]$TargetBranch = "master",
    [switch]$DryRun = $false,
    [switch]$SkipTests = $false,
    [switch]$IncludeTags = $false,
    [switch]$FilterIgnored = $true,
    [switch]$Squash = $true,
    [string]$SquashMessage = "",
    [string]$StagingBranch = "release-sync",
    [switch]$DirectPush = $false,
    [switch]$SkipRemoteCiCheck = $false,
    [switch]$Force = $false
)

$ErrorActionPreference = "Continue"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$PrivateRepo = "Zhgong/codesys-mcp-plugin-private"
$PublicRepo  = "Zhgong/codesys-mcp-plugin"

if (-not $Branch) {
    $Branch = (git -C $ScriptDir branch --show-current).Trim()
}

if (-not $TargetBranch) {
    $TargetBranch = "master"
}

$usePrFlow = (-not $DirectPush) -and ($TargetBranch -eq "master")

function Wait-GitHubWorkflowRun {
    param(
        [Parameter(Mandatory=$true)][string]$Repo,
        [Parameter(Mandatory=$true)][string]$CommitSha,
        [Parameter(Mandatory=$true)][string]$Label
    )

    Write-Host "`n>>> [$Label] Checking GitHub Actions CI for $Repo @ $($CommitSha.Substring(0, [Math]::Min(7, $CommitSha.Length)))..." -ForegroundColor Cyan
    $runs = $null
    for ($attempt = 1; $attempt -le 6; $attempt++) {
        $raw = gh run list --repo $Repo --commit $CommitSha --workflow ci.yml --limit 5 --json databaseId,status,conclusion,url 2>$null
        if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($raw)) {
            $parsed = $raw | ConvertFrom-Json
            if ($parsed -and $parsed.Count -gt 0) {
                $runs = $parsed
                break
            }
        }
        if ($attempt -lt 6) {
            Start-Sleep -Seconds 4
        }
    }

    if (-not $runs -or $runs.Count -eq 0) {
        Write-Host "[ERROR] No GitHub Actions CI run found for $Repo commit $CommitSha. Push the commit first or verify CI workflow." -ForegroundColor Red
        return $false
    }

    $run = $runs[0]
    Write-Host "   Run URL: $($run.url) (status=$($run.status), conclusion=$($run.conclusion))" -ForegroundColor Gray

    if ($run.status -ne "completed") {
        Write-Host "   Waiting for $Label run #$($run.databaseId) to finish..." -ForegroundColor Yellow
        gh run watch $run.databaseId --repo $Repo --exit-status
        if ($LASTEXITCODE -ne 0) {
            Write-Host "[ERROR] $Label failed! ($($run.url))" -ForegroundColor Red
            return $false
        }
        Write-Host "   [PASS] $Label passed!" -ForegroundColor Green
        return $true
    }

    if ($run.conclusion -ne "success") {
        Write-Host "[ERROR] $Label concluded with '$($run.conclusion)'! ($($run.url))" -ForegroundColor Red
        return $false
    }

    Write-Host "   [PASS] $Label passed!" -ForegroundColor Green
    return $true
}

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host " [PUBLIC RELEASE SYNC] CODESYS MCP Plugin Release Tool" -ForegroundColor Cyan
Write-Host " Source Branch : $Branch" -ForegroundColor Gray
Write-Host " Target Remote : public (https://github.com/$PublicRepo.git)" -ForegroundColor Gray
Write-Host " Target Branch : $TargetBranch" -ForegroundColor Gray
Write-Host " Merge Flow    : $(if ($usePrFlow) { "PR-GATED ($StagingBranch -> $TargetBranch)" } else { "DIRECT PUSH" })" -ForegroundColor Gray
Write-Host " Remote CI Gate: $(if ($SkipRemoteCiCheck) { 'SKIPPED (-SkipRemoteCiCheck)' } else { 'ENABLED (Private CI + Public PR CI)' })" -ForegroundColor Gray
Write-Host " Filter Mode   : $(if ($FilterIgnored) { 'AUTO-STRIP (.publicignore)' } else { 'STRICT CHECK' })" -ForegroundColor Gray
Write-Host " Squash Mode   : $(if ($Squash) { 'ENABLED (Single squashed release commit)' } else { 'DISABLED (Preserve commits)' })" -ForegroundColor Gray
Write-Host " Mode          : $(if ($DryRun) { 'DRY RUN (Preview Only)' } else { 'LIVE SYNC' })" -ForegroundColor Gray
Write-Host "==========================================================" -ForegroundColor Cyan

# 1. Ensure working tree is clean
$status = git -C $ScriptDir status --porcelain
if ($status) {
    Write-Host "[FAIL] Working tree has uncommitted changes! Please commit or stash before syncing to public." -ForegroundColor Red
    git -C $ScriptDir status -s
    exit 1
}

# Gate 0: Ensure Private GitHub Actions CI passed for the exact source commit
if (-not $SkipRemoteCiCheck -and -not $DryRun) {
    $sourceSha = (git -C $ScriptDir rev-parse $Branch).Trim()
    if (-not (Wait-GitHubWorkflowRun -Repo $PrivateRepo -CommitSha $sourceSha -Label "Private CI")) {
        Write-Host "`n[ABORTED] Sync to public blocked because Private CI did not pass on $sourceSha." -ForegroundColor Red
        exit 1
    }
} elseif ($SkipRemoteCiCheck) {
    Write-Host "`n>>> [Private CI] Skipped (-SkipRemoteCiCheck)." -ForegroundColor Yellow
}

# Fetch latest public remote refs so squash base is always strictly up-to-date with public/master
Write-Host "`n>>> [FETCH] Fetching latest remote refs from public..." -ForegroundColor Cyan
git -C $ScriptDir fetch public --quiet 2>$null

# 2. If FilterIgnored or Squash is requested, prepare clean public-release branch
$originalBranch = $Branch
$pushBranch = $Branch

if ($FilterIgnored -or $Squash) {
    Write-Host "`n>>> [RELEASE PREPARATION] Creating clean public release tree..." -ForegroundColor Cyan
    $releaseBranch = "public-release-$Branch"
    $hasPublicRef = (git -C $ScriptDir rev-parse --verify --quiet "public/$Branch")

    if ($Squash) {
        $baseRef = if (git -C $ScriptDir rev-parse --verify --quiet "public/$TargetBranch") {
            "public/$TargetBranch"
        } elseif (git -C $ScriptDir rev-parse --verify --quiet "public/master") {
            "public/master"
        } else {
            "public/$Branch"
        }
        Write-Host "   - Squashing commits cleanly onto $baseRef base..." -ForegroundColor Cyan
        git -C $ScriptDir checkout -B $releaseBranch $baseRef 2>$null
        git -C $ScriptDir rm -rf --quiet . 2>$null
        git -C $ScriptDir checkout $Branch -- . 2>$null
    } else {
        # Check out release branch from current branch
        git -C $ScriptDir checkout -B $releaseBranch $Branch 2>$null
    }

    # Load publicignore patterns
    if ($FilterIgnored) {
        $publicIgnorePath = Join-Path $ScriptDir ".publicignore"
        if (Test-Path $publicIgnorePath) {
            $patterns = Get-Content $publicIgnorePath | Where-Object { $_ -and -not $_.StartsWith("#") }
            foreach ($pat in $patterns) {
                $p = $pat.Trim().TrimEnd("/")
                if (Test-Path (Join-Path $ScriptDir $p)) {
                    git -C $ScriptDir rm -r -f --quiet $p 2>$null
                    Write-Host "   - Stripped: $p" -ForegroundColor Yellow
                }
            }
        }
    }

    $filterStatus = git -C $ScriptDir status --porcelain
    if ($filterStatus) {
        $shortRev = (git -C $ScriptDir rev-parse --short $Branch).Trim()
        $commitMsg = if ($SquashMessage) {
            $SquashMessage
        } elseif ($Squash) {
            "release: sync squashed updates from $Branch ($shortRev)"
        } else {
            "chore(release): strip internal wiki and planning docs for public release"
        }
        git -C $ScriptDir commit -m $commitMsg --quiet
        Write-Host "   [DONE] Clean release commit created on $releaseBranch." -ForegroundColor Green
    }
    $pushBranch = $releaseBranch
}

try {
    # 3. Run Gatekeeper Checks
    $gateScript = Join-Path $ScriptDir "check_public_gate.ps1"
    $gateArgs = @("-Branch", $pushBranch, "-Remote", "public")
    if ($SkipTests) { $gateArgs += "-SkipTests" }

    & powershell -ExecutionPolicy Bypass -File $gateScript @gateArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Host "`n[ERROR] Gatekeeper validation failed! Sync to public repository has been aborted." -ForegroundColor Red
        if (-not $FilterIgnored) {
            Write-Host "[TIP] If the rejection was caused by internal docs (e.g. wiki/), run with -FilterIgnored to publish without them:" -ForegroundColor Yellow
            Write-Host "      powershell ./sync_to_public.ps1 -FilterIgnored`n" -ForegroundColor Yellow
        }
        exit 1
    }

    # 4. Review outgoing commits
    Write-Host "`n>>> Outgoing commits to be merged into public/${TargetBranch}:" -ForegroundColor Cyan
    $outgoing = git -C $ScriptDir log "public/${TargetBranch}..$pushBranch" --oneline
    if ($outgoing) {
        $outgoing | ForEach-Object { Write-Host "   $_" -ForegroundColor Green }
    } else {
        Write-Host "   (Public repository branch '$TargetBranch' is already up to date with $Branch. No new commits to push.)" -ForegroundColor Yellow
        return
    }

    # 5. Check DryRun
    if ($DryRun) {
        Write-Host "`n[DRY RUN COMPLETE] Gate passed and outgoing commits verified. No changes were pushed to public." -ForegroundColor Yellow
        return
    }

    # 6. Prompt for explicit confirmation
    if (-not $Force) {
        Write-Host ""
        $confirmation = Read-Host "Are you sure you want to push these commits to the PUBLIC repository? (yes/no)"
        if ($confirmation -ne "yes" -and $confirmation -ne "y") {
            Write-Host "[ABORTED] Public sync cancelled by user." -ForegroundColor Yellow
            return
        }
    }

    # 7. Execute push / PR-gated merge
    if ($usePrFlow) {
        $shortRev = (git -C $ScriptDir rev-parse --short $Branch).Trim()
        $prTitle = if ($SquashMessage) {
            $SquashMessage
        } else {
            "release: sync squashed updates from $Branch ($shortRev)"
        }
        $prBody = "Automated clean release sync from private ``$Branch`` (``$shortRev``).`n`n- Internal files stripped via ``.publicignore```n- Local Gatekeeper (forbidden paths, secret scan, full build & tests) passed`n- Private GitHub Actions CI passed`n`nWaiting for Public GitHub Actions CI (Leak Check + Build & Test) before squash-merging into ``$TargetBranch``."

        Write-Host "`n>>> Pushing $pushBranch to staging branch public/$StagingBranch..." -ForegroundColor Cyan
        $pushArgs = @("push", "--force")
        if ($SkipTests) { $pushArgs += "--no-verify" }
        $pushArgs += @("public", "${pushBranch}:${StagingBranch}")
        git -C $ScriptDir @pushArgs
        if ($LASTEXITCODE -ne 0) {
            Write-Host "[ERROR] Failed to push staging branch public/$StagingBranch!" -ForegroundColor Red
            exit 1
        }

        Write-Host "`n>>> Creating/updating Pull Request ($StagingBranch -> $TargetBranch) on $PublicRepo..." -ForegroundColor Cyan
        $existingPrRaw = gh pr list --repo $PublicRepo --head $StagingBranch --base $TargetBranch --state open --json number,url 2>$null
        $existingPrs = if (-not [string]::IsNullOrWhiteSpace($existingPrRaw)) { $existingPrRaw | ConvertFrom-Json } else { @() }
        if ($existingPrs -and $existingPrs.Count -gt 0) {
            $prNumber = $existingPrs[0].number
            $prUrl = $existingPrs[0].url
            Write-Host "   Reusing open PR #$prNumber : $prUrl" -ForegroundColor Yellow
            gh pr edit $prNumber --repo $PublicRepo --title $prTitle | Out-Null
        } else {
            gh pr create --repo $PublicRepo --base $TargetBranch --head $StagingBranch --title $prTitle --body $prBody
            if ($LASTEXITCODE -ne 0) {
                Write-Host "[ERROR] Failed to create Pull Request on $PublicRepo!" -ForegroundColor Red
                exit 1
            }
            $prInfo = (gh pr view $StagingBranch --repo $PublicRepo --json number,url | ConvertFrom-Json)
            $prNumber = $prInfo.number
            $prUrl = $prInfo.url
            Write-Host "   Created PR #$prNumber : $prUrl" -ForegroundColor Green
        }

        if (-not $SkipRemoteCiCheck) {
            Write-Host "`n>>> Waiting for Public PR #$prNumber CI checks to register..." -ForegroundColor Cyan
            $hasChecks = $false
            for ($attempt = 1; $attempt -le 12; $attempt++) {
                $checksRaw = gh pr checks $prNumber --repo $PublicRepo --json name,state,bucket 2>$null
                if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($checksRaw)) {
                    $checks = $checksRaw | ConvertFrom-Json
                    if ($checks -and $checks.Count -gt 0) {
                        $hasChecks = $true
                        break
                    }
                }
                if ($attempt -lt 12) {
                    Start-Sleep -Seconds 5
                }
            }
            if (-not $hasChecks) {
                Write-Host "[ERROR] No CI checks appeared on PR #$prNumber ($prUrl). Refusing to merge!" -ForegroundColor Red
                exit 1
            }

            Write-Host ">>> Watching Public PR #$prNumber CI checks..." -ForegroundColor Cyan
            gh pr checks $prNumber --repo $PublicRepo --watch --fail-fast
            if ($LASTEXITCODE -ne 0) {
                Write-Host "[ERROR] Public PR #$prNumber CI checks failed! PR was NOT merged into $TargetBranch ($prUrl)" -ForegroundColor Red
                exit 1
            }
            Write-Host "   [PASS] All Public PR #$prNumber CI checks passed!" -ForegroundColor Green
        } else {
            Write-Host "`n>>> [Public PR CI] Skipped (-SkipRemoteCiCheck)." -ForegroundColor Yellow
        }

        Write-Host "`n>>> Squash-merging PR #$prNumber into $TargetBranch and deleting $StagingBranch..." -ForegroundColor Cyan
        gh pr merge $prNumber --repo $PublicRepo --squash --delete-branch --subject $prTitle
        if ($LASTEXITCODE -ne 0) {
            Write-Host "[ERROR] Failed to merge PR #$prNumber into $TargetBranch! ($prUrl)" -ForegroundColor Red
            exit 1
        }
        git -C $ScriptDir fetch public --prune --quiet 2>$null
    } else {
        Write-Host "`n>>> Pushing $pushBranch to public/$TargetBranch..." -ForegroundColor Cyan
        $pushArgs = @("push")
        if ($SkipTests) { $pushArgs += "--no-verify" }
        if ($FilterIgnored -or $Squash) { $pushArgs += "--force-with-lease" }
        $pushArgs += @("public", "${pushBranch}:${TargetBranch}")
        git -C $ScriptDir @pushArgs
        if ($LASTEXITCODE -ne 0) {
            Write-Host "[ERROR] git push public failed!" -ForegroundColor Red
            exit 1
        }
    }

    if ($IncludeTags) {
        Write-Host ">>> Pushing tags to public..." -ForegroundColor Cyan
        git -C $ScriptDir push public --tags
    }

    Write-Host "`n[SUCCESS] Successfully synced to the public repository!" -ForegroundColor Green
}
finally {
    if (($FilterIgnored -or $Squash) -and (git -C $ScriptDir branch --show-current).Trim() -ne $originalBranch) {
        git -C $ScriptDir checkout $originalBranch --quiet 2>$null
    }
}
