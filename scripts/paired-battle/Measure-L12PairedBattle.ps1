# Run in a separate pwsh process. Requires the frontend dependencies, Playwright and Edge.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CacheRoot,
    [Parameter(Mandatory)][string]$WorkRoot,
    [Parameter(Mandatory)][string]$EvidenceRoot,
    [switch]$IncludeLongFrames,
    [switch]$IncludeAppendPhases,
    [switch]$IncludeRevealTimings,
    [switch]$IncludePlay,
    [switch]$SeekEntryDecision,
    [ValidateSet(1, 4)][int]$CpuRate = 1,
    [ValidateSet('standard','fast','off')][string]$Motion = 'standard',
    [ValidateSet('live','replay')][string]$FrameMode = 'replay',
    [string]$OpeningDist,
    [string]$OpeningCardRoot,
    [ValidateSet('thumb','board')][string]$OpeningHandArt = 'thumb',
    [ValidateSet(60, 180)][int]$OpeningAssetMs = 60
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot/../..").Path
. "$repo/ops/windows/L12GeneratedStorage.ps1"
$cache = Assert-L12GeneratedPath $CacheRoot
$work = Assert-L12GeneratedPath $WorkRoot
$out = Assert-L12GeneratedPath $EvidenceRoot
. "$repo/ops/windows/Initialize-L12BuildEnvironment.ps1" -CacheRoot $cache -DependencyCacheRoot $cache
. "$repo/scripts/lib/l12-test-storage.ps1"

$env:L12_LISTEN_HOST = '127.0.0.1'
# Separate mode for two cold sandbox entries, using built test assets.
$env:L12_OPENING_DIST = $null
$env:L12_OPENING_CARD_ROOT = $null
$env:L12_OPENING_HAND_ART = $OpeningHandArt
if ($OpeningCardRoot) {
    if (!$OpeningDist) { throw 'OpeningCardRoot requires OpeningDist.' }
    $env:L12_OPENING_CARD_ROOT = (Resolve-Path -LiteralPath $OpeningCardRoot).ProviderPath
}
$env:L12_OPENING_ASSET_MS = [string]$OpeningAssetMs
if ($OpeningDist) {
    if ($IncludeLongFrames -or $IncludeAppendPhases -or $IncludeRevealTimings -or $IncludePlay -or $SeekEntryDecision) {
        throw 'OpeningDist runs only the two-room opening and log scenario.'
    }
    $env:L12_OPENING_DIST = Assert-L12GeneratedPath $OpeningDist
}
$env:L12_PAIRED_REVEAL = if ($IncludeRevealTimings) { '1' } else { '0' }
$env:L12_PAIRED_PHASES = if ($IncludeAppendPhases) { '1' } else { '0' }
$env:L12_PAIRED_SCENARIOS = if ($IncludeLongFrames -or $IncludeAppendPhases) { '1' } else { '0' }
# Prefer an optional public entry when legally drawn. The ordinary random
# fallback remains a separate sample, never counted as a decision.
$env:L12_PAIRED_SEEK_DECISION = if ($SeekEntryDecision) { '1' } else { '0' }
$env:L12_PAIRED_PLAY = if ($IncludePlay -or $SeekEntryDecision) { '1' } else { '0' }
$env:L12_PAIRED_CPU = [string]$CpuRate
$env:L12_PAIRED_MOTION = $Motion
$env:L12_PAIRED_FRAME_MODE = $FrameMode
$env:L12_PAIRED_FRONT = Join-Path $repo 'opcgpro-vue'
$env:L12_WORK_CACHE = $work
$env:L12_ARTIFACT_ROOT = $out
$env:L12_PAIRED_OUT = $out
$env:L12_VITE_CACHE_DIR = Assert-L12GeneratedPath "$work/pair-vite"
$env:L12_BROWSER_PROFILE = Assert-L12GeneratedPath "$work/pair-profile"
$env:L12_PWSH = (Get-Process -Id $PID).Path
$env:L12_PLAYWRIGHT = (Resolve-Path "$env:L12_PAIRED_FRONT/node_modules/playwright").Path
$artifacts = Assert-L12GeneratedPath "$work/probepair"
$temporary = Assert-L12GeneratedPath "$work/pair-temp"
$receipts = Assert-L12GeneratedPath "$out/tests"
$result = Assert-L12GeneratedPath "$out/paired-battle.json"
if ($OpeningDist) { $result = Assert-L12GeneratedPath "$out/opening-rooms.json" }
if (Test-Path -LiteralPath $result) { throw 'Choose a new evidence directory to avoid reusing a previous measurement.' }
$null = New-Item -ItemType Directory -Force -Path $temporary,$receipts
$env:TEMP = $env:TMP = $env:TMPDIR = $temporary
$arguments = @(
    'test', "$repo/TwelveLegions.Tests/TwelveLegions.Tests.csproj", '-c', 'Release',
    '--artifacts-path', $artifacts, '--filter', 'FullyQualifiedName~PairedBattleMeasurement',
    "-p:CustomAfterMicrosoftCommonTargets=$PSScriptRoot/PairedBattle.targets",
    '-p:NuGetAudit=false', '--verbosity', 'quiet', '--', 'xUnit.ParallelizeTestCollections=false'
)
Push-Location $repo
try {
    Invoke-L12TestRun -Executable (Get-Command dotnet).Source -Arguments $arguments `
        -TemporaryBase $temporary -EvidenceBase $receipts -Label 'paired-battle'
    Get-Content -LiteralPath $result -Raw
} finally {
    Pop-Location
}
