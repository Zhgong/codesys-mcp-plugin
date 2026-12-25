<#
.SYNOPSIS
    Automated GitHub Release publisher for codesys-mcp-plugin.

.DESCRIPTION
    Builds the latest binaries, runs tests (optional), packages release zip,
    extracts version notes from CHANGELOG.md, and creates a GitHub Release.
    - Target Private: Publishes a Pre-release to Zhgong/codesys-mcp-plugin-private (Default)
    - Target Public:  Publishes a Latest Release to Zhgong/codesys-mcp-plugin (Requires explicit -Force or confirmation)

.PARAMETER Target
    Destination repository: 'Private' (default) or 'Public'.

.PARAMETER SkipTests
    Skip running unit & protocol tests before publishing.

.PARAMETER Draft
    Create the release as a draft instead of immediately publishing.

.PARAMETER Force
    Required for Target Public to prevent accidental public releases.
#>

[CmdletBinding()]
param(
    [ValidateSet("Private", "Public")]
    [string]$Target = "Private",

    [switch]$SkipTests,
    [switch]$SkipRemoteCiCheck,
    [switch]$Draft,
    [switch]$Force,
    [string]$Tag = "",
    [string]$Title = ""
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path

# 1. Target repository and policy check
$PrivateRepo = "Zhgong/codesys-mcp-plugin-private"
$PublicRepo  = "Zhgong/codesys-mcp-plugin"

if ($Target -eq "Public") {
    $Repo = $PublicRepo
    $IsPreRelease = $false
    Write-Host "`n[!] TARGET IS PUBLIC REPOSITORY: $PublicRepo" -ForegroundColor Yellow
    if (-not $Force) {
        $confirm = Read-Host "Are you sure you want to publish a public release? Type 'YES' to continue"
        if ($confirm -ne "YES") {
            Write-Host "Aborted by user." -ForegroundColor Red
            exit 1
        }
    }
} else {
    $Repo = $PrivateRepo
    $IsPreRelease = $true
}

# 2. Get current version
$versionFile = Join-Path $Root "VERSION"
if (-not (Test-Path $versionFile)) {
    Write-Error "VERSION file not found at $versionFile"
}
$version = (Get-Content $versionFile -Raw).Trim()
if ([string]::IsNullOrWhiteSpace($Tag)) {
    $Tag = "v$version"
}
if ([string]::IsNullOrWhiteSpace($Title)) {
    if ($IsPreRelease) {
        $Title = "v$version (Pre-release)"
    } else {
        $Title = "v$version"
    }
}

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host " Publishing Release: $Tag -> $Repo" -ForegroundColor Cyan
Write-Host " Type: $(if ($IsPreRelease) { 'Pre-release' } else { 'Latest Release' })" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

# 3. Run Tests
if (-not $SkipTests) {
    Write-Host "`n[Step 1/5] Running tests..." -ForegroundColor Green
    $testScript = Join-Path $Root "run_tests.ps1"
    if (Test-Path $testScript) {
        & powershell -ExecutionPolicy Bypass -File $testScript
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Tests failed! Aborting release."
        }
    }
} else {
    Write-Host "`n[Step 1/5] Skipping tests (-SkipTests specified)" -ForegroundColor Gray
}

# 4. Package binaries (preserve clean tracked bin/Release state if clean beforehand)
Write-Host "`n[Step 2/5] Packaging release binaries..." -ForegroundColor Green
$binReleaseWasClean = -not (git -C $Root status --porcelain -- bin/Release)
try {
    $packageScript = Join-Path $Root "package_release.ps1"
    & powershell -ExecutionPolicy Bypass -File $packageScript
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Packaging failed! Aborting release."
    }
} finally {
    if ($binReleaseWasClean) {
        git -C $Root checkout -- bin/Release 2>$null
    }
}

$distZip = Join-Path $Root "dist\codesys-mcp-plugin-v$version.zip"
if (-not (Test-Path $distZip)) {
    Write-Error "Release package not found: $distZip"
}
Write-Host "Verified release asset: $distZip" -ForegroundColor Green

# 5. Extract release notes from CHANGELOG.md
Write-Host "`n[Step 3/5] Extracting release notes from CHANGELOG.md..." -ForegroundColor Green
$changelogFile = Join-Path $Root "CHANGELOG.md"
$notesContent = ""
if (Test-Path $changelogFile) {
    $changelog = Get-Content $changelogFile -Raw -Encoding UTF8
    $pattern = '(?s)## \[' + [regex]::Escape($version) + '\][^\r\n]*\r?\n(.*?)(?=\r?\n## \[|\Z)'
    if ($changelog -match $pattern) {
        $notesContent = $matches[1].Trim()
    }
}

if ([string]::IsNullOrWhiteSpace($notesContent)) {
    $notesContent = "Release $Tag"
}

$tempNotesFile = [System.IO.Path]::GetTempFileName()
Set-Content -Path $tempNotesFile -Value $notesContent -Encoding UTF8
Write-Host "Extracted notes preview:" -ForegroundColor DarkGray
Write-Host ($notesContent | Out-String).Trim() -ForegroundColor DarkGray

# 6. Tagging and Target branch handling
if ($Target -eq "Public") {
    Write-Host "`n[Step 4/5] Preparing public release target (master)..." -ForegroundColor Green
    $targetBranch = "master"
    if (-not $SkipRemoteCiCheck) {
        $masterSha = (gh api "repos/$PublicRepo/commits/master" --jq ".sha").Trim()
        if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($masterSha)) {
            Write-Error "Could not fetch public/master HEAD commit SHA from $PublicRepo."
        }
        $remoteVerB64 = (gh api "repos/$PublicRepo/contents/VERSION?ref=master" --jq ".content")
        if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($remoteVerB64)) {
            Write-Error "Could not read VERSION from public/master on $PublicRepo."
        }
        $remoteVersion = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String(($remoteVerB64 -replace '\s', ''))).Trim()
        if ($remoteVersion -ne $version) {
            Write-Error "VERSION mismatch! Local VERSION is '$version' but public/master VERSION is '$remoteVersion'. Sync public/master first."
        }
        Write-Host "   Verified public/master ($($masterSha.Substring(0, 7))) VERSION = $remoteVersion" -ForegroundColor Green

        Write-Host "   Verifying GitHub Actions CI on public/master ($($masterSha.Substring(0, 7)))..." -ForegroundColor Cyan
        $runs = $null
        for ($attempt = 1; $attempt -le 6; $attempt++) {
            $raw = gh run list --repo $PublicRepo --commit $masterSha --workflow ci.yml --limit 5 --json databaseId,status,conclusion,url 2>$null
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
            Write-Error "No GitHub Actions CI run found on $PublicRepo master ($masterSha). Aborting public release."
        }
        $run = $runs[0]
        Write-Host "   CI Run: $($run.url) (status=$($run.status), conclusion=$($run.conclusion))" -ForegroundColor Gray
        if ($run.status -ne "completed") {
            gh run watch $run.databaseId --repo $PublicRepo --exit-status
            if ($LASTEXITCODE -ne 0) {
                Write-Error "Public master CI failed! Aborting release. ($($run.url))"
            }
        } elseif ($run.conclusion -ne "success") {
            Write-Error "Public master CI concluded with '$($run.conclusion)'! Aborting release. ($($run.url))"
        }
        Write-Host "   [PASS] public/master CI is GREEN!" -ForegroundColor Green
    } else {
        Write-Host "   [WARN] Skipping remote CI verification (-SkipRemoteCiCheck)." -ForegroundColor Yellow
    }
} else {
    Write-Host "`n[Step 4/5] Checking Git Tag $Tag on origin..." -ForegroundColor Green
    $existingTags = git -C $Root tag -l $Tag
    if (-not $existingTags) {
        Write-Host "Creating local tag: $Tag" -ForegroundColor Yellow
        git -C $Root tag -a $Tag -m "Release $Tag"
    }
    Write-Host "Pushing tag $Tag to origin..." -ForegroundColor Green
    git -C $Root push origin $Tag --force
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Could not push tag directly to origin (or already up to date)."
    }
    $targetBranch = ""
}

# 7. Create GitHub Release via gh CLI
Write-Host "`n[Step 5/5] Creating GitHub Release via gh CLI..." -ForegroundColor Green
$ghArgs = @(
    "release", "create", $Tag,
    $distZip,
    "--repo", $Repo,
    "--title", $Title,
    "--notes-file", $tempNotesFile
)

if (-not [string]::IsNullOrWhiteSpace($targetBranch)) {
    $ghArgs += @("--target", $targetBranch)
}

if ($IsPreRelease) {
    $ghArgs += "--prerelease"
} else {
    $ghArgs += "--latest"
}

if ($Draft) {
    $ghArgs += "--draft"
}

& gh @ghArgs
if ($LASTEXITCODE -ne 0) {
    # If release already exists, attempt to update/upload asset
    Write-Warning "gh release create failed. Checking if release already exists..."
    & gh release upload $Tag $distZip --repo $Repo --clobber
}

Remove-Item -Force $tempNotesFile -ErrorAction SilentlyContinue

Write-Host "`n==========================================================" -ForegroundColor Cyan
Write-Host " Release successfully processed for $Repo ($Tag)!" -ForegroundColor Green
Write-Host " View online at: https://github.com/$Repo/releases/tag/$Tag" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan
