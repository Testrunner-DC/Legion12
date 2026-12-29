#Requires -Version 7.4
# Synthetic, single-build rehearsal. Run in a fresh pwsh process from the repository root.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if ((Get-Location).Path -ne $repo) { throw 'Run the rehearsal from the repository root.' }
. ./ops/windows/L12GeneratedStorage.ps1
. ./scripts/lib/l12-test-storage.ps1
$id = 'layout-' + [guid]::NewGuid().ToString('N').Substring(0,12)
$shared = Assert-L12GeneratedPath 'D:/GPT/Legion12/cache/primary'
$c = Assert-L12GeneratedPath "$shared/$id"
$ev = Assert-L12GeneratedPath "D:/GPT/Legion12/artifacts/$id"
if ([IO.Path]::GetPathRoot($c) -ne 'D:\' -or [IO.Path]::GetPathRoot($ev) -ne 'D:\') { throw 'D drive required' }
New-Item -ItemType Directory -Path $c,$ev | Out-Null
Write-Host "Synthetic work directory $c. Evidence $ev."
& ./ops/windows/Initialize-L12BuildEnvironment.ps1 -CacheRoot $c -DependencyCacheRoot $shared | Out-Null
$tt = Assert-L12GeneratedPath "$c/test-temp"
$te = Assert-L12GeneratedPath "$ev/tests"
New-Item -ItemType Directory -Path $tt,$te | Out-Null
$targets = (Resolve-Path ops/qa/SnapshotRehearsal.targets).Path
$build = Assert-L12GeneratedPath "$c/matrix"

function Invoke-L12TestLayout([string]$phase, [int]$version, [bool]$compiled) {
    $env:L12_PLATFORM_STORAGE_SCHEMA = if ($version -eq 16) { '16' } else { $null }
    $env:L12_LAYOUT_PHASE = $phase
    $arguments = @('test','TwelveLegions.Platform.Tests/TwelveLegions.Platform.Tests.csproj',
        '-c','Release','--artifacts-path',$build,'--filter','FullyQualifiedName~SnapshotRehearsal.ExerciseLayout',
        "-p:CustomAfterMicrosoftCommonTargets=$targets",'-p:NuGetAudit=false','--verbosity','minimal')
    if ($compiled) { $arguments += @('--no-build','--no-restore') }
    $arguments += @('--','xUnit.ParallelizeTestCollections=false')
    $log = Assert-L12GeneratedPath "$ev/$phase.log"
    try {
        Invoke-L12TestRun -Executable dotnet -Arguments $arguments -TemporaryBase $tt -EvidenceBase $te -Label "Layout $phase" *> $log
    } finally {
        Get-Content $log -Tail 4
    }
}

function Copy-L12OfflineFixture([string]$src, [string]$target, [int]$version) {
    $out = Assert-L12GeneratedPath "$env:L12_LAYOUT_FIXTURE/$target"
    $db = Assert-L12GeneratedPath "$env:L12_LAYOUT_FIXTURE/$src.db"
    if ((Test-Path $out) -or !(Test-Path $db)) { throw 'Invalid fixture paths' }
    $conversion = @'
import json, sys, time
from pathlib import Path
sys.path.insert(0, str(Path("ops/qa").resolve()))
from platform_restore_copy import prepare_copy

source, output, version = Path(sys.argv[1]), Path(sys.argv[2]), int(sys.argv[3])
if (source.parent / "pending.db").exists() and version == 16:
    rejected = source.parent / "pending-copy"
    try:
        prepare_copy(source.parent / "pending.db", rejected, target=16, deadline=time.monotonic()+60)
    except ValueError as exc:
        if str(exc) != "PLATFORM_AUDIO_PENDING" or (rejected / "platform.db").exists():
            raise
    else:
        raise RuntimeError("Unfolded audio unexpectedly accepted")
receipt = prepare_copy(source, output, target=version, deadline=time.monotonic()+60)
if (receipt["from"], version) not in ((15, 16), (16, 15)) or receipt["to"] != version or not receipt["verified"]:
    raise RuntimeError("Wrong layout")
print(json.dumps(receipt))
'@
    $receipt = Assert-L12GeneratedPath "$ev/$src-$version-$env:L12_LAYOUT_PHASE.json"
    python -B -I -c $conversion $db $out $version | Tee-Object $receipt
    if ($LASTEXITCODE) { throw 'Offline copy failed' }
}

$previous = $env:L12_PLATFORM_STORAGE_SCHEMA,$env:L12_LAYOUT_PHASE,$env:L12_LAYOUT_FIXTURE
try {
    foreach ($tag in 'audio','width','width-32768') {
        $env:L12_LAYOUT_FIXTURE = Assert-L12GeneratedPath "$c/lab-$tag"
        New-Item -ItemType Directory -Path $env:L12_LAYOUT_FIXTURE | Out-Null
        $suffix = if ($tag -eq 'audio') { '' } else { "-$tag" }
        Invoke-L12TestLayout "seed-$tag" 15 ($tag -ne 'audio')
        Copy-L12OfflineFixture seed split 16
        Invoke-L12TestLayout "split$suffix" 16 $true
        Copy-L12OfflineFixture after back 15
        Invoke-L12TestLayout "back$suffix" 15 $true
    }
} finally {
    $env:L12_PLATFORM_STORAGE_SCHEMA,$env:L12_LAYOUT_PHASE,$env:L12_LAYOUT_FIXTURE = $previous
}
