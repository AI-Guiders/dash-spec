<#
.SYNOPSIS
    Checks a directory against the release content boundary (architecture/release-manifest.json).

.DESCRIPTION
    The boundary is positive: a release contains the platform and nothing else.
    This script is the gate — it is usable on its own (CI, a manual check of a
    published folder) and is called by scripts/release.ps1 before anything is cut.

    Two kinds of check:
      * forbiddenInArtifacts — paths that must not be present at all;
      * leakGate            — gitleaks scan (skipped with -SkipLeakScan).

.EXAMPLE
    pwsh -File scripts/verify-release-content.ps1 -Path publish/host
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Path,

    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,

    [switch]$SkipLeakScan
)

$ErrorActionPreference = 'Stop'

$manifestPath = Join-Path $RepoRoot 'architecture/release-manifest.json'
if (-not (Test-Path $manifestPath)) {
    throw "Release manifest not found: $manifestPath"
}

$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
$target = (Resolve-Path $Path).Path
$violations = [System.Collections.Generic.List[string]]::new()

function Get-Relative([string]$full) {
    return [System.IO.Path]::GetRelativePath($target, $full).Replace('\', '/')
}

# --- forbidden paths ------------------------------------------------------------
foreach ($rule in $manifest.forbiddenInArtifacts) {
    $pattern = $rule.pattern
    $hits = Get-ChildItem -Path $target -Recurse -Force -ErrorAction SilentlyContinue |
        Where-Object {
            $rel = Get-Relative $_.FullName
            $leaf = Split-Path $rel -Leaf
            $rel -like $pattern -or $rel -like ('*/' + $pattern) -or $leaf -like $pattern
        } |
        ForEach-Object { Get-Relative $_.FullName } |
        Select-Object -Unique

    foreach ($hit in $hits) {
        $violations.Add("forbidden path '$hit' ($($rule.why))")
    }
}

# --- leak gate ------------------------------------------------------------------
if (-not $SkipLeakScan) {
    $gitleaks = $null
    $cmd = Get-Command gitleaks -ErrorAction SilentlyContinue
    if ($cmd) { $gitleaks = $cmd.Source }
    else {
        $found = Get-ChildItem $env:LOCALAPPDATA -Recurse -Filter 'gitleaks.exe' -ErrorAction SilentlyContinue |
            Select-Object -First 1
        if ($found) { $gitleaks = $found.FullName }
    }

    if (-not $gitleaks) {
        Write-Warning "gitleaks not found — leak scan skipped. Do not publish with this warning."
    }
    else {
        # `gitleaks detect --source <dir>` expects a git repository: given a plain folder it
        # scans 0 bytes and reports "no leaks found" — a vacuous pass. `gitleaks dir` scans the
        # folder itself. The byte count is checked afterwards so an empty scan can never pass.
        $output = & $gitleaks dir $target --config (Join-Path $RepoRoot $manifest.leakGate.config) --no-banner --redact 2>&1
        $scanExit = $LASTEXITCODE
        $output | ForEach-Object { Write-Host "    $_" }

        if ($scanExit -ne 0) {
            $violations.Add("leak gate failed (gitleaks exit $scanExit) over $target")
        }

        $scanned = $output | Select-String -Pattern 'scanned ~(\d+) bytes' | Select-Object -First 1
        if (-not $scanned) {
            $violations.Add("leak gate reported no scan result over $target — a vacuous pass")
        }
        elseif ([int64]$scanned.Matches[0].Groups[1].Value -eq 0) {
            $violations.Add("leak gate scanned 0 bytes over $target — a vacuous pass")
        }
    }
}

if ($violations.Count -gt 0) {
    Write-Host "`nRELEASE CONTENT VIOLATIONS:" -ForegroundColor Red
    $violations | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}

Write-Host "Release content OK: $target" -ForegroundColor Green
exit 0
