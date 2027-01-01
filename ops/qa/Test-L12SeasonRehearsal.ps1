#requires -Version 7.4
# Run in a fresh pwsh process. Only synthetic data and an isolated test build are used.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$repo=(Resolve-Path "$PSScriptRoot/../..").Path
Push-Location $repo
$priorSchema=$env:L12_PLATFORM_STORAGE_SCHEMA
$priorReport=$env:L12_SCALE_REPORT
try {
    . ./ops/windows/L12GeneratedStorage.ps1
    . ./scripts/lib/l12-test-storage.ps1
    $id='season-'+[guid]::NewGuid().ToString('N').Substring(0,12)
    $shared=Assert-L12GeneratedPath 'D:/GPT/Legion12/cache/primary'
    $cache=Assert-L12GeneratedPath "$shared/$id"
    $evidence=Assert-L12GeneratedPath "D:/GPT/Legion12/artifacts/$id"
    New-Item -ItemType Directory -Path $cache,$evidence|Out-Null
    & ./ops/windows/Initialize-L12BuildEnvironment.ps1 -CacheRoot $cache -DependencyCacheRoot $shared|Out-Null
    $tmp=Assert-L12GeneratedPath "$cache/test-temp"
    $receipts=Assert-L12GeneratedPath "$evidence/tests"
    $build=Assert-L12GeneratedPath "$cache/b"
    New-Item -ItemType Directory -Path $tmp,$receipts|Out-Null
    $env:L12_SCALE_REPORT=Assert-L12GeneratedPath "$evidence/rehearsal.json"
    $env:L12_PLATFORM_STORAGE_SCHEMA='15'
    $targets=(Resolve-Path "$PSScriptRoot/SeasonRehearsal.targets").Path
    $arguments=@('test','TwelveLegions.Platform.Tests/TwelveLegions.Platform.Tests.csproj',
        '--configuration','Release','--artifacts-path',$build,
        "-p:CustomAfterMicrosoftCommonTargets=$targets",'-p:NuGetAudit=false',
        '--filter','FullyQualifiedName~LargeLedgerRejectsExpiredOwnersAndCompletesBothStagesOnce',
        '--','xUnit.ParallelizeTestCollections=false')
    Invoke-L12TestRun -Executable dotnet -Arguments $arguments -TemporaryBase $tmp -EvidenceBase $receipts -Label 'season-large'
    # Compare the synthetic catalog at its simulated clock, never at the wall clock of this test host.
    $observer = @'
import json, sys
sys.path.insert(0, 'scripts')
from l12_season_review import instant, review
with open(sys.argv[1], encoding='utf-8') as stream:
    plan = json.load(stream)['transition']
sample = plan['sample']
result = review(sample, plan['previous'], plan['target'], plan['scheduled'], plan['generation'],
                instant(sample['observedAt']), 60)
print(json.dumps(result))
if not result['passed']:
    raise SystemExit(1)
'@
    python -I -B -c $observer $env:L12_SCALE_REPORT
    if ($LASTEXITCODE) {throw '大库切季结果独立核对失败'}
    Get-Content -LiteralPath $env:L12_SCALE_REPORT -Raw
} finally {
    $env:L12_PLATFORM_STORAGE_SCHEMA=$priorSchema
    $env:L12_SCALE_REPORT=$priorReport
    Pop-Location
}
