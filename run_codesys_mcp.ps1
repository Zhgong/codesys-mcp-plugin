[CmdletBinding()]
param(
    [switch]$NoUI = $false,
    [string]$ProjectPath = "",
    [string]$Version = "",
    [string]$Profile = "",
    [string]$AdditionalFolder = "",
    [switch]$ListVersions = $false,
    [switch]$CreateDesktopShortcut = $false,
    [string]$ShortcutPath = "",
    [switch]$DryRun = $false,
    [string[]]$SearchRoots = @()
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$scriptPath = Join-Path $Root "codesys_mcp_session.py"
$VerifiedVersionLabel = "3.5.20, 3.5.22"

function Test-VerifiedCodesysVersion {
    param([string]$Ver)
    if ([string]::IsNullOrWhiteSpace($Ver)) { return $false }
    return ($Ver -match '^3\.5\.(20|22)(\.|$)')
}

function ConvertTo-SafeVersion {
    param([string]$Ver)
    $parsed = $null
    if (-not [string]::IsNullOrWhiteSpace($Ver)) {
        $clean = $Ver.Trim()
        if ([version]::TryParse($clean, [ref]$parsed)) {
            return $parsed
        }
    }
    return [version]"0.0.0.0"
}

function Get-FallbackProfileName {
    param([string]$Ver)
    if ($Ver -match '^(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?$') {
        $major = $Matches[1]
        $minor = $Matches[2]
        $sp = [int]$Matches[3]
        $patch = if ($Matches[4]) { [int]$Matches[4] } else { 0 }
        $name = "CODESYS V$major.$minor SP$sp"
        if ($patch -ge 10 -and ($patch % 10) -eq 0) {
            $name = "$name Patch $([int]($patch / 10))"
        } elseif ($patch -gt 0) {
            $name = "$name Patch $patch"
        }
        return $name
    }
    return "CODESYS V$Ver"
}

function Get-ProfileCandidatesFromDir {
    param([string]$ProfilesDir)
    $candidates = @()
    if ([string]::IsNullOrWhiteSpace($ProfilesDir)) {
        return ,$candidates
    }
    if (-not (Test-Path -LiteralPath $ProfilesDir -PathType Container)) {
        return ,$candidates
    }

    $xmlFiles = @(Get-ChildItem -LiteralPath $ProfilesDir -Filter "*.profile.xml" -File -ErrorAction SilentlyContinue)
    if ($xmlFiles.Count -gt 0) {
        foreach ($f in $xmlFiles) {
            $name = $f.Name.Substring(0, $f.Name.Length - ".profile.xml".Length)
            if (-not [string]::IsNullOrWhiteSpace($name)) { $candidates += $name }
        }
    } else {
        $profFiles = @(Get-ChildItem -LiteralPath $ProfilesDir -Filter "*.profile" -File -ErrorAction SilentlyContinue)
        foreach ($f in $profFiles) {
            $name = $f.Name.Substring(0, $f.Name.Length - ".profile".Length)
            if (-not [string]::IsNullOrWhiteSpace($name)) { $candidates += $name }
        }
    }
    return ,$candidates
}

function Resolve-DefaultAdditionalFolder {
    param([string]$InstallDir)
    $additionalRoot = Join-Path $InstallDir "CODESYS\AdditionalFolders"
    if (-not (Test-Path -LiteralPath $additionalRoot -PathType Container)) {
        return ""
    }

    $defaultDir = Join-Path $additionalRoot "Default"
    if (Test-Path -LiteralPath $defaultDir -PathType Container) {
        $defaultCandidates = @(Get-ProfileCandidatesFromDir -ProfilesDir (Join-Path $defaultDir "Profiles"))
        if ($defaultCandidates.Count -gt 0) {
            return [System.IO.Path]::GetFullPath($defaultDir)
        }
    }

    $matchingSubDirs = @()
    $subDirs = @(Get-ChildItem -LiteralPath $additionalRoot -Directory -ErrorAction SilentlyContinue | Sort-Object -Property Name)
    foreach ($d in $subDirs) {
        $subCandidates = @(Get-ProfileCandidatesFromDir -ProfilesDir (Join-Path $d.FullName "Profiles"))
        if ($subCandidates.Count -gt 0) {
            $matchingSubDirs += [System.IO.Path]::GetFullPath($d.FullName)
        }
    }

    if ($matchingSubDirs.Count -eq 1) {
        return $matchingSubDirs[0]
    }
    if ($matchingSubDirs.Count -gt 1) {
        $baseCandidates = @(Get-ProfileCandidatesFromDir -ProfilesDir (Join-Path $InstallDir "CODESYS\Profiles"))
        if ($baseCandidates.Count -eq 0) {
            return $matchingSubDirs[0]
        }
    }
    return ""
}

function Get-DefaultProfileForInstall {
    param(
        [string]$InstallDir,
        [string]$Ver,
        [string]$AdditionalFolder = ""
    )
    $candidates = @()

    if (-not [string]::IsNullOrWhiteSpace($AdditionalFolder)) {
        $candidates = @(Get-ProfileCandidatesFromDir -ProfilesDir (Join-Path $AdditionalFolder "Profiles"))
    }
    if ($candidates.Count -eq 0) {
        $profilesDir = Join-Path $InstallDir "CODESYS\Profiles"
        $candidates = @(Get-ProfileCandidatesFromDir -ProfilesDir $profilesDir)
    }

    if ($candidates.Count -eq 1) {
        return $candidates[0]
    }

    if ($candidates.Count -gt 1) {
        $spToken = $null
        $patchToken = $null
        if ($Ver -match '^3\.5\.(\d+)(?:\.(\d+))?') {
            $spToken = "SP$($Matches[1])"
            if ($Matches[2]) {
                $patchNum = [int]$Matches[2]
                if ($patchNum -ge 10 -and ($patchNum % 10) -eq 0) {
                    $patchToken = "Patch $([int]($patchNum / 10))"
                } elseif ($patchNum -gt 0) {
                    $patchToken = "Patch $patchNum"
                }
            }
        }

        if ($spToken -and $patchToken) {
            $exact = @($candidates | Where-Object { $_ -match [regex]::Escape($spToken) -and $_ -match [regex]::Escape($patchToken) })
            if ($exact.Count -gt 0) { return ($exact | Sort-Object -Descending | Select-Object -First 1) }
        }
        if ($spToken) {
            $spMatch = @($candidates | Where-Object { $_ -match [regex]::Escape($spToken) })
            if ($spMatch.Count -gt 0) { return ($spMatch | Sort-Object -Descending | Select-Object -First 1) }
        }
        return ($candidates | Sort-Object -Descending | Select-Object -First 1)
    }

    return (Get-FallbackProfileName -Ver $Ver)
}

function Expand-SearchRoots {
    param([string[]]$ExplicitRoots)
    $raw = @()
    if ($ExplicitRoots -and $ExplicitRoots.Count -gt 0) {
        foreach ($entry in $ExplicitRoots) {
            if ([string]::IsNullOrWhiteSpace($entry)) { continue }
            foreach ($part in ($entry -split ';')) {
                $trimmed = $part.Trim()
                if (-not [string]::IsNullOrWhiteSpace($trimmed)) {
                    $raw += $trimmed
                }
            }
        }
    } else {
        foreach ($candidate in @($env:CODESYS_INSTALL_DIR, $env:ProgramFiles, ${env:ProgramFiles(x86)})) {
            if (-not [string]::IsNullOrWhiteSpace($candidate)) {
                $raw += $candidate.Trim()
            }
        }
    }

    $unique = @()
    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($r in $raw) {
        if (-not (Test-Path $r)) { continue }
        try {
            $full = [System.IO.Path]::GetFullPath($r)
            if ($seen.Add($full)) {
                $unique += $full
            }
        } catch {
            if ($seen.Add($r)) {
                $unique += $r
            }
        }
    }
    return $unique
}

function Find-CodesysInstallations {
    param([string[]]$Roots)
    $results = @()
    $seenExes = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

    foreach ($rootDir in $Roots) {
        $candidateDirs = @()

        $directExe = Join-Path $rootDir "CODESYS\Common\CODESYS.exe"
        if (Test-Path $directExe) {
            $candidateDirs += $rootDir
        }

        $subDirs = @(Get-ChildItem -Path $rootDir -Directory -Filter "CODESYS*" -ErrorAction SilentlyContinue)
        foreach ($d in $subDirs) {
            $subExe = Join-Path $d.FullName "CODESYS\Common\CODESYS.exe"
            if (Test-Path $subExe) {
                $candidateDirs += $d.FullName
            }
        }

        foreach ($installDir in $candidateDirs) {
            $exePath = [System.IO.Path]::GetFullPath((Join-Path $installDir "CODESYS\Common\CODESYS.exe"))
            if (-not $seenExes.Add($exePath)) { continue }

            $leafName = Split-Path -Leaf $installDir
            $ver = $null
            if ($leafName -match '(\d+\.\d+\.\d+(?:\.\d+)?)') {
                $ver = $Matches[1]
            }
            if ([string]::IsNullOrWhiteSpace($ver)) {
                try {
                    $vi = (Get-Item $exePath).VersionInfo
                    if (-not [string]::IsNullOrWhiteSpace($vi.FileVersion)) {
                        if ($vi.FileVersion -match '(\d+\.\d+\.\d+(?:\.\d+)?)') {
                            $ver = $Matches[1]
                        }
                    }
                    if ([string]::IsNullOrWhiteSpace($ver) -and -not [string]::IsNullOrWhiteSpace($vi.ProductVersion)) {
                        if ($vi.ProductVersion -match '(\d+\.\d+\.\d+(?:\.\d+)?)') {
                            $ver = $Matches[1]
                        }
                    }
                } catch { }
            }
            if ([string]::IsNullOrWhiteSpace($ver)) {
                $ver = "0.0.0.0"
            }

            $arch = if ($exePath -match 'Program Files \(x86\)') { "x86" } else { "x64" }
            $defaultAdditionalFolder = Resolve-DefaultAdditionalFolder -InstallDir $installDir
            $defaultProfile = Get-DefaultProfileForInstall -InstallDir $installDir -Ver $ver -AdditionalFolder $defaultAdditionalFolder
            $verified = Test-VerifiedCodesysVersion -Ver $ver

            $results += [PSCustomObject]@{
                Version          = $ver
                ParsedVersion    = (ConvertTo-SafeVersion -Ver $ver)
                Verified         = $verified
                Support          = $(if ($verified) { "Verified" } else { "Untested" })
                Architecture     = $arch
                ArchRank         = $(if ($arch -eq "x64") { 1 } else { 0 })
                Profile          = $defaultProfile
                AdditionalFolder = $defaultAdditionalFolder
                InstallDir       = $installDir
                Executable       = $exePath
            }
        }
    }

    return $results
}

function Write-AvailableVersions {
    param([object[]]$Installs)
    $display = $Installs | Sort-Object -Property @{ Expression = { $_.ParsedVersion }; Descending = $true }, @{ Expression = { $_.ArchRank }; Descending = $true }
    $display | Select-Object Version, Support, @{ Name = "Arch"; Expression = { $_.Architecture } }, Profile, Executable | Format-Table -AutoSize | Out-String | Write-Host
    Write-Host "Officially adapted & tested versions: $VerifiedVersionLabel" -ForegroundColor Gray
    Write-Host "Other 3.5.x versions are auto-detected on a best-effort basis." -ForegroundColor Gray
}

function Select-CodesysInstallation {
    param(
        [object[]]$Installs,
        [string]$RequestedVersion
    )
    $orderedDefault = @($Installs | Sort-Object -Property @{ Expression = { if ($_.Verified) { 1 } else { 0 } }; Descending = $true }, @{ Expression = { $_.ParsedVersion }; Descending = $true }, @{ Expression = { $_.ArchRank }; Descending = $true })

    if ([string]::IsNullOrWhiteSpace($RequestedVersion)) {
        return $orderedDefault[0]
    }

    $q = $RequestedVersion.Trim()
    $pattern = $null
    if ($q -match '^(?i)SP(\d+)$') {
        $spNum = $Matches[1]
        $pattern = "^3\.5\.$([regex]::Escape($spNum))(\.|$)"
    } else {
        $escaped = [regex]::Escape($q)
        $pattern = "^$escaped(\.|$)"
    }

    $matches = @($Installs | Where-Object { $_.Version -eq $q -or $_.Version -match $pattern })
    if ($matches.Count -eq 0) {
        return $null
    }

    $sortedMatches = @($matches | Sort-Object -Property @{ Expression = { $_.ParsedVersion }; Descending = $true }, @{ Expression = { $_.ArchRank }; Descending = $true })
    return $sortedMatches[0]
}

$expandedRoots = @(Expand-SearchRoots -ExplicitRoots $SearchRoots)
$installs = @(Find-CodesysInstallations -Roots $expandedRoots)

if ($installs.Count -eq 0) {
    Write-Host "[ERROR] No CODESYS installation found." -ForegroundColor Red
    if ($expandedRoots.Count -gt 0) {
        Write-Host "Searched directories: $($expandedRoots -join ', ')" -ForegroundColor Yellow
    } else {
        Write-Host "No valid search directories were available." -ForegroundColor Yellow
    }
    Write-Host "Set CODESYS_INSTALL_DIR or pass -SearchRoots <dir> to point to a CODESYS installation root." -ForegroundColor Yellow
    exit 1
}

if ($ListVersions) {
    Write-Host "==========================================================" -ForegroundColor Cyan
    Write-Host " Detected CODESYS Installations" -ForegroundColor Cyan
    Write-Host "==========================================================" -ForegroundColor Cyan
    Write-AvailableVersions -Installs $installs
    exit 0
}

$selected = Select-CodesysInstallation -Installs $installs -RequestedVersion $Version
if ($null -eq $selected) {
    Write-Host "[ERROR] Requested CODESYS version '$Version' not found." -ForegroundColor Red
    Write-Host "Available installations:" -ForegroundColor Yellow
    Write-AvailableVersions -Installs $installs
    exit 1
}

$codesysExe = $selected.Executable
$effectiveAdditionalFolder = $selected.AdditionalFolder
if (-not [string]::IsNullOrWhiteSpace($AdditionalFolder)) {
    $rawAdditional = $AdditionalFolder.Trim()
    $candidateUnderInstall = Join-Path $selected.InstallDir (Join-Path "CODESYS\AdditionalFolders" $rawAdditional)
    if (Test-Path -LiteralPath $rawAdditional -PathType Container) {
        $effectiveAdditionalFolder = [System.IO.Path]::GetFullPath($rawAdditional)
    } elseif (Test-Path -LiteralPath $candidateUnderInstall -PathType Container) {
        $effectiveAdditionalFolder = [System.IO.Path]::GetFullPath($candidateUnderInstall)
    } else {
        Write-Host "[ERROR] AdditionalFolder '$AdditionalFolder' not found." -ForegroundColor Red
        Write-Host "Checked paths:" -ForegroundColor Yellow
        Write-Host "  - $rawAdditional" -ForegroundColor Yellow
        Write-Host "  - $candidateUnderInstall" -ForegroundColor Yellow
        exit 1
    }
}

$effectiveProfile = if (-not [string]::IsNullOrWhiteSpace($Profile)) {
    $Profile.Trim()
} elseif (-not [string]::IsNullOrWhiteSpace($AdditionalFolder)) {
    Get-DefaultProfileForInstall -InstallDir $selected.InstallDir -Ver $selected.Version -AdditionalFolder $effectiveAdditionalFolder
} else {
    $selected.Profile
}

if (-not $selected.Verified) {
    Write-Host "[WARN] CODESYS $($selected.Version) is untested (best-effort). Officially adapted & tested versions: $VerifiedVersionLabel." -ForegroundColor Yellow
}

$argsList = @(
    "--profile=`"$effectiveProfile`""
)
if (-not [string]::IsNullOrWhiteSpace($effectiveAdditionalFolder)) {
    $argsList += "--additionalfolder=`"$effectiveAdditionalFolder`""
}
$argsList += "--runscript=`"$scriptPath`""

if ($NoUI) {
    $argsList += "--noUI"
}

if ($ProjectPath -and (Test-Path $ProjectPath)) {
    $argsList += "`"$ProjectPath`""
}

if ($CreateDesktopShortcut) {
    $outPath = if (-not [string]::IsNullOrWhiteSpace($ShortcutPath)) {
        $ShortcutPath.Trim()
    } else {
        Join-Path ([Environment]::GetFolderPath("Desktop")) "Start_CODESYS_MCP_$($selected.Version).bat"
    }

    $outDir = Split-Path -Parent $outPath
    if (-not [string]::IsNullOrWhiteSpace($outDir) -and -not (Test-Path $outDir)) {
        New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    }

    $argLine = $argsList -join ' '
    $batContent = "@echo off`r`nstart `"`" `"$codesysExe`" $argLine %*`r`n"
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($outPath, $batContent, $utf8NoBom)

    Write-Host "Created launcher shortcut: $outPath" -ForegroundColor Green
    Write-Host "  Version : $($selected.Version) ($($selected.Support), $($selected.Architecture))"
    Write-Host "  Profile : $effectiveProfile"
    if (-not [string]::IsNullOrWhiteSpace($effectiveAdditionalFolder)) {
        Write-Host "  Additional : $effectiveAdditionalFolder"
    }
    exit 0
}

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host " Launching CODESYS with Native C# Stdio MCP Plugin" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "Executable : $codesysExe"
Write-Host "Version    : $($selected.Version) ($($selected.Support), $($selected.Architecture))"
Write-Host "Profile    : $effectiveProfile"
if (-not [string]::IsNullOrWhiteSpace($effectiveAdditionalFolder)) {
    Write-Host "Additional : $effectiveAdditionalFolder"
}
Write-Host "Bootstrap  : $scriptPath"
Write-Host "Mode       : $(if ($NoUI) { 'Headless (--noUI)' } else { 'Interactive CODESYS IDE (GUI)' })"
Write-Host "Named Pipe : \\.\pipe\codesys_mcp_pipe"
Write-Host "Stdio CLI  : $(Join-Path $Root 'bin\Release\CodesysMcpCli.exe')"

if ($DryRun) {
    $cmdLine = "`"$codesysExe`" $($argsList -join ' ')"
    Write-Host "DRY_RUN: $cmdLine" -ForegroundColor Yellow
    exit 0
}

Start-Process -FilePath $codesysExe -ArgumentList $argsList
Write-Host "`nCODESYS launched! Once initialized, AI clients can connect via CodesysMcpCli.exe (Stdio)." -ForegroundColor Green
