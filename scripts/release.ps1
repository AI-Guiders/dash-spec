<#
.SYNOPSIS
    Cuts a DashSpec release: tag, artifacts, GitHub release, NuGet package.

.DESCRIPTION
    The release contains the platform and nothing else (architecture/release-manifest.json).
    The source tree is materialized with `git archive` — only tracked content, exactly the
    tagged commit — so local-only files (catalogs, host overrides, runtime logs) cannot
    reach an artifact. The built artifacts are then checked against the boundary and
    scanned by the leak gate before anything is published.

    Default is PLAN ONLY: it prints what it would do and stops. -Execute cuts the tag,
    pushes it and creates a DRAFT GitHub release; -PublishRelease publishes that release;
    -PushPackages pushes the NuGet package (needs $env:NUGET_API_KEY).

.EXAMPLE
    pwsh -File scripts/release.ps1
    pwsh -File scripts/release.ps1 -Version 0.5.0 -Execute
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Configuration = 'Release',
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [string]$NuGetSource = 'nuget.org',

    [switch]$Execute,
    [switch]$PublishRelease,
    [switch]$PushPackages,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$plan = -not $Execute

function Step($msg) { Write-Host "`n==> $msg" -ForegroundColor Cyan }
function Ok($msg) { Write-Host "    $msg" -ForegroundColor Green }
function Warn($msg) { Write-Host "    $msg" -ForegroundColor Yellow }

function Invoke-Native([string]$exe, [string[]]$argv, [string]$cwd = $RepoRoot) {
    Push-Location $cwd
    try {
        & $exe @argv
        if ($LASTEXITCODE -ne 0) { throw "$exe $($argv -join ' ') failed with exit code $LASTEXITCODE" }
    }
    finally { Pop-Location }
}

# --- manifest + version ---------------------------------------------------------
$manifestPath = Join-Path $RepoRoot 'architecture/release-manifest.json'
if (-not (Test-Path $manifestPath)) { throw "Release manifest not found: $manifestPath" }
$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json

if ([string]::IsNullOrWhiteSpace($Version)) {
    $props = Get-Content (Join-Path $RepoRoot 'Directory.Build.props') -Raw
    $m = [regex]::Match($props, '<VersionPrefix>([^<]+)</VersionPrefix>')
    if (-not $m.Success) { throw 'VersionPrefix not found in Directory.Build.props — pass -Version explicitly.' }
    $Version = $m.Groups[1].Value.Trim()
}
$tag = "$($manifest.product.tagPrefix)$Version"

Step "Release $tag ($($manifest.product.versionSource))"
Ok "version      : $Version"
Ok "tag          : $tag"
Ok "mode         : $(if ($plan) { 'PLAN ONLY — nothing will be written' } else { 'EXECUTE' })"

# --- preconditions --------------------------------------------------------------
# In plan mode problems are reported and the plan continues — the plan describes what HEAD
# would produce, and the release tree comes from `git archive HEAD`, not from the working
# directory. In execute mode every problem is fatal: a cut must be exact.
Step 'Preconditions'

$blocking = @()

$dirty = git -C $RepoRoot status --porcelain
if ($dirty) {
    $msg = 'working tree is not clean'
    if ($plan) {
        Warn "$msg (does not affect the plan — the release tree comes from git archive HEAD):"
        $dirty | ForEach-Object { Warn "    $_" }
    }
    else {
        $blocking += "$msg :`n      " + ($dirty -join "`n      ")
    }
}
else { Ok 'working tree clean' }

$branch = (git -C $RepoRoot rev-parse --abbrev-ref HEAD).Trim()
if ($branch -ne 'develop') {
    if ($plan) { Warn "branch is '$branch', not develop — a cut is made from develop." }
    else { $blocking += "branch is '$branch', not develop" }
}
else { Ok 'branch develop' }

$head = (git -C $RepoRoot rev-parse HEAD).Trim()
$remote = (git -C $RepoRoot rev-parse 'origin/develop' 2>$null)
if ($LASTEXITCODE -eq 0 -and $remote.Trim() -ne $head) {
    $msg = "develop is ahead of origin/develop (head $($head.Substring(0,8)), remote $($remote.Trim().Substring(0,8))) — push first"
    if ($plan) { Warn $msg }
    else { $blocking += $msg }
}
else { Ok 'develop matches origin/develop' }

if (git -C $RepoRoot tag --list $tag) {
    $msg = "tag '$tag' already exists"
    if ($plan) { Warn $msg }
    else { $blocking += $msg }
}
else { Ok "tag '$tag' is free" }

$changelog = Get-Content (Join-Path $RepoRoot 'CHANGELOG.md') -Raw
if ($changelog -notmatch "(?m)^## \[$([regex]::Escape($Version))\]") {
    $msg = "CHANGELOG.md has no '## [$Version]' section — write the release notes first"
    if ($plan) { Warn $msg }
    else { $blocking += $msg }
}
else { Ok "CHANGELOG section [$Version] present" }

if ($blocking.Count -gt 0) {
    Write-Host "`nBLOCKING PROBLEMS:" -ForegroundColor Red
    $blocking | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    throw "Refusing to cut the release: $($blocking.Count) blocking problem(s)."
}

# --- sibling repositories ----------------------------------------------------------
# The F# side (AIGuiders.Platform.Modeling.*) and the platform side are referenced from the
# sibling checkouts, not from packages: the relative paths in the project files resolve next
# to the repository. The release tree lives in TEMP, so the roots are passed explicitly —
# otherwise the build silently falls back to the package path and fails to restore.
Step 'Sibling repositories'
$parent = Split-Path $RepoRoot -Parent
$platformRoot = Join-Path $parent 'guiders-platform'
$fsharpRoot = Join-Path $parent 'guiders-fsharp'

$msbuildArgs = @()
if (Test-Path (Join-Path $platformRoot 'AIGuiders.Platform.slnx')) {
    $msbuildArgs += "-p:GuidersPlatformRoot=$platformRoot"
    Ok "guiders-platform : $platformRoot"
}
else {
    Warn "guiders-platform not found next to the repo — the build will use published packages"
}

if (Test-Path $fsharpRoot) {
    $msbuildArgs += "-p:GuidersFSharpRoot=$fsharpRoot"
    Ok "guiders-fsharp   : $fsharpRoot"
}
else {
    Warn "guiders-fsharp not found next to the repo — the F# projects cannot be built"
}

# --- materialize the release tree ------------------------------------------------
Step 'Materialize release tree (git archive — tracked content only)'

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("dashspec-release-" + $Version)
if (Test-Path $work) { Remove-Item -Recurse -Force $work }
New-Item -ItemType Directory -Path $work | Out-Null

$zip = Join-Path $work 'tree.zip'
Invoke-Native 'git' @('-C', $RepoRoot, 'archive', '--format=zip', "-o$zip", 'HEAD')
Expand-Archive $zip -DestinationPath (Join-Path $work 'tree') -Force
Remove-Item $zip
$tree = Join-Path $work 'tree'
Ok "release tree: $tree (tracked files only — no local catalogs, no overrides, no logs)"

# --- build + test ----------------------------------------------------------------
# Everything below builds INSIDE the archive, never in the working tree: the artifact
# must come from the tagged commit, and the working tree may hold anything.
Step "Build ($Configuration) — from the release tree"
Invoke-Native 'dotnet' (@('build', 'DashSpec.slnx', '-c', $Configuration, '--nologo', '-v', 'q') + $msbuildArgs) $tree
Ok 'build succeeded'

if (-not $SkipTests) {
    Step 'Tests (self-contained projects; E2E needs a browser and a database)'
    $testProjects = Get-ChildItem (Join-Path $tree 'tests') -Directory |
        Where-Object { $_.Name -ne 'DashSpec.Host.E2E' } |
        ForEach-Object { Join-Path $_.FullName "$($_.Name).csproj" } |
        Where-Object { Test-Path $_ }
    foreach ($proj in $testProjects) {
        Invoke-Native 'dotnet' (@('test', $proj, '-c', $Configuration, '--nologo', '-v', 'q') + $msbuildArgs) $tree
    }
    Ok "$($testProjects.Count) test projects green"
}

# --- artifacts --------------------------------------------------------------------
Step 'Artifacts'
$out = Join-Path $work 'out'
New-Item -ItemType Directory -Path $out | Out-Null

foreach ($app in $manifest.apps) {
    $dir = Join-Path $out $app.id
    Invoke-Native 'dotnet' (@('publish', $app.project, '-c', $Configuration, '-o', $dir, '--nologo', '-v', 'q') + $msbuildArgs) $tree
    Ok "published $($app.id)"
}

$pkgDir = Join-Path $out 'packages'
New-Item -ItemType Directory -Path $pkgDir | Out-Null
foreach ($pkg in $manifest.packages) {
    Invoke-Native 'dotnet' (@('pack', $pkg.project, '-c', $Configuration, '-o', $pkgDir, '--nologo', '-v', 'q') + $msbuildArgs) $tree
    Ok "packed $($pkg.id)"
}

# --- boundary + leak gate ---------------------------------------------------------
Step 'Release content boundary'
$verify = Join-Path $RepoRoot 'scripts/verify-release-content.ps1'
foreach ($app in $manifest.apps) {
    Invoke-Native 'pwsh' @('-NoProfile', '-File', $verify, '-Path', (Join-Path $out $app.id), '-RepoRoot', $RepoRoot)
    Ok "$($app.id): boundary + leak gate passed"
}

# --- notes --------------------------------------------------------------------------
Step 'Release notes'
$notesPath = Join-Path $work 'notes.md'
$lines = Get-Content (Join-Path $RepoRoot 'CHANGELOG.md')
$start = ($lines | Select-String -Pattern "^## \[$([regex]::Escape($Version))\]" | Select-Object -First 1).LineNumber
$notes = [System.Collections.Generic.List[string]]::new()
for ($i = $start; $i -lt $lines.Count; $i++) {
    if ($i -gt $start -and $lines[$i] -match '^## ') { break }
    $notes.Add($lines[$i])
}
$notes | Set-Content $notesPath
Ok "notes from CHANGELOG: $($notes.Count) lines"

# --- cut ---------------------------------------------------------------------------
if ($plan) {
    Step 'PLAN COMPLETE — nothing was written'
    Ok "would tag      : $tag"
    Ok "would publish  : $(@($manifest.apps | ForEach-Object { $_.id }) -join ', ')"
    Ok "would package  : $(@($manifest.packages | ForEach-Object { $_.id }) -join ', ')"
    Ok "would release  : GitHub release '$tag' (draft)"
    if ($PushPackages) { Warn '-PushPackages was requested but plan mode never pushes.' }
    Ok "artifacts staged in: $out"
    exit 0
}

Step 'Cut'
Invoke-Native 'git' @('-C', $RepoRoot, 'tag', '-a', $tag, '-m', "DashSpec $Version")
Ok "tagged $tag"
Invoke-Native 'git' @('-C', $RepoRoot, 'push', 'origin', $tag)
Ok "pushed $tag"

$assets = Get-ChildItem $out -Recurse -File | Where-Object { $_.Extension -in '.zip', '.nupkg' }
$releaseArgs = @('release', 'create', $tag, '--repo', 'AI-Guiders/dash-spec', '--title', "DashSpec $Version", '--notes-file', $notesPath)
if (-not $PublishRelease) { $releaseArgs += '--draft' }
foreach ($asset in $assets) { $releaseArgs += $asset.FullName }
Invoke-Native 'gh' $releaseArgs
Ok $(if ($PublishRelease) { "GitHub release $tag published" } else { "GitHub release $tag created as DRAFT" })

if ($PushPackages) {
    if (-not $env:NUGET_API_KEY) { throw '-PushPackages needs $env:NUGET_API_KEY.' }
    Step "NuGet push ($NuGetSource)"
    foreach ($nupkg in Get-ChildItem (Join-Path $out 'packages') -Filter '*.nupkg') {
        Invoke-Native 'dotnet' @('nuget', 'push', $nupkg.FullName, '--source', $NuGetSource, '--api-key', $env:NUGET_API_KEY)
        Ok "pushed $($nupkg.Name)"
    }
}
else {
    Warn 'packages were built but NOT pushed (-PushPackages not given)'
}

Step 'Done'
Ok "release $tag"
if (-not $PublishRelease) { Warn 'the GitHub release is a DRAFT — review it, then publish (or re-run with -PublishRelease).' }
