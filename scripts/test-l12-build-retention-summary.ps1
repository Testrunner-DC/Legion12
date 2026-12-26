[CmdletBinding()]
param([string]$FixtureParent='D:\GPT\Legion12\cache\primary\x119')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/../ops/windows/L12GeneratedStorage.ps1"
. "$PSScriptRoot/lib/l12-build-retirement.ps1"
$scriptFile = Join-Path $PSScriptRoot 'Get-L12BuildRetentionSummary.ps1'
$fixture = Join-Path ([IO.Path]::GetFullPath($FixtureParent)) ('build-fixture-'+[guid]::NewGuid().ToString('N'))
$index = Get-L12BuildIndex $fixture
$cache = Join-Path $fixture 'cache/primary'
foreach ($path in $fixture,$index,$cache) { $null=Assert-L12GeneratedPath $path }
function Assert-Case([bool]$ok,[string]$name) { if (!$ok) { throw $name } }
function Add-Entry([string]$name,[switch]$Reused,[switch]$Retired,[switch]$Broken) {
    $id = 'test-'+[guid]::NewGuid().ToString('N')
    $build = [IO.Path]::Combine($cache,'sample',$name)
    $dir = Join-Path $fixture "artifacts/runs/$id"
    $null = New-Item -ItemType Directory -Path $dir
    $receipt = Join-Path $dir 'receipt.json'
    $when = [datetimeoffset]::UtcNow.AddDays(-8).ToString('O')
    @{ schema=1;runId=$id;independentBuild=$build;startedAtUtc=$when;completedAtUtc=$when
        status='success';exitCode=0;counters=@{total=1;passed=1;executed=1;failed=0;skipped=0}
    } | ConvertTo-Json | Set-Content -LiteralPath $receipt
    $file = Join-Path $index "$id.json"
    @{ schema=1;build=$build;receipt=$receipt;hash=(Get-FileHash -LiteralPath $receipt).Hash;digest=('A'*64);bytes=1 } |
        ConvertTo-Json | Set-Content -LiteralPath $file
    if ($Reused) { $null=New-Item -ItemType File -Path "$file.reused" }
    if ($Retired) { $null=New-Item -ItemType File -Path "$file.retired" }
    if ($Broken) { Add-Content -LiteralPath $receipt -Value ' ' }
    return $file
}
$empty = & $scriptFile -Root $fixture
Assert-Case ($empty.drive -ceq 'D' -and $null -eq $empty.change) 'implicit comparison'
$sample = $empty | ConvertTo-Json -Depth 5 | ConvertFrom-Json
$sample.capturedUtc = [datetimeoffset]::UtcNow.AddMinutes(-5).ToString('O')
$next = & $scriptFile -Root $fixture -Previous $sample
Assert-Case ($next.change.freeBytesDelta -eq $next.freeBytes-$sample.freeBytes) 'D drive change'
foreach ($bad in 'foreign','future','negative') {
    $trial = $sample.PSObject.Copy()
    switch ($bad) {
        'foreign' { $trial.drive = 'C' }
        'future' { $trial.capturedUtc = [datetimeoffset]::UtcNow.AddMinutes(5).ToString('O') }
        'negative' { $trial.freeBytes = -1 }
    }
    $blocked = $false
    try { $null = & $scriptFile -Root $fixture -Previous $trial } catch { $blocked = $true }
    Assert-Case $blocked "invalid comparison accepted ($bad)"
}
Assert-Case ($empty.records.total -eq 0 -and $empty.distinctPaths.total -eq 0 -and !(Test-Path $fixture)) 'empty or wrote files'
$null = New-Item -ItemType Directory -Path $index,"$cache/sample/existing/bin","$cache/sample/link","$cache/sample/conflict","$cache/sample/pin"
$null = New-Item -ItemType File -Path "$cache/sample/conflict/bin","$cache/sample/pin/PINNED"
$sentinel = "$cache/sample/existing/bin/keep.db"
Set-Content -LiteralPath $sentinel -Value 'must remain unopened'
$lock = [IO.File]::Open($sentinel,'Open','Read','None')
try {
    $junction = New-Item -ItemType Junction -Path "$cache/sample/link/bin" -Target "$cache/sample/existing/bin"
    $null = Add-Entry 'existing' -Reused
    $null = Add-Entry 'EXISTING'
    $null = Add-Entry 'gone' -Reused
    $null = Add-Entry 'gone' -Reused
    $null = Add-Entry 'absent'
    $null = Add-Entry 'old' -Retired
    $null = Add-Entry 'bad' -Broken -Reused
    $null = Add-Entry 'link'
    $null = Add-Entry 'pin'
    $null = Add-Entry 'conflict'
    $escape = Add-Entry 'unsafe'
    $obj = Get-Content -LiteralPath $escape -Raw | ConvertFrom-Json
    $obj.receipt = "$fixture\artifacts\..\escape.json"
    $obj | ConvertTo-Json | Set-Content -LiteralPath $escape
    Set-Content -LiteralPath "$index/test-bad.json" -Value '{'
    $before = @(Get-ChildItem -LiteralPath $index -Force)
    $result = & $scriptFile -Root $fixture
    $r=$result.records
    $p=$result.distinctPaths
    Assert-Case ($r.total -eq 12 -and $r.retired -eq 1 -and $r.unknown -eq 6) 'invalid evidence must stay unknown'
    Assert-Case ($r.present -eq 2 -and $r.missing -eq 3 -and $r.reusedPresent -eq 1 -and $r.reusedMissing -eq 2) 'marker counts'
    Assert-Case ($p.total -eq 3 -and $p.duplicates -eq 2 -and $p.present -eq 1 -and $p.missing -eq 2) 'distinct bin paths'
    Assert-Case ($p.reusedPresent -eq 1 -and $p.reusedMissing -eq 1) 'duplicate path with mixed marks'
    Assert-Case ($result.gapTo40GiB -eq [math]::Max(0L,40GB-$result.freeBytes)) 'capacity accounting'
    Assert-Case (!(($result | ConvertTo-Json -Depth 4).Contains($fixture))) 'no private paths'
    Assert-Case (!(Compare-Object $before @(Get-ChildItem -LiteralPath $index -Force) -Property FullName,LastWriteTimeUtc,Length)) 'modified index'
} finally {
    $lock.Dispose()
    if ((Test-Path variable:junction) -and $junction.LinkType -eq 'Junction' -and $junction.FullName -eq (Join-Path $cache 'sample/link/bin')) {
        $junction.Delete()
    }
}
Assert-Case ((Get-Content -LiteralPath $sentinel) -ceq 'must remain unopened') 'bin sentinel changed'
$null = @(Get-L12PlainTestTree $fixture)
Assert-Case ((Resolve-Path -LiteralPath $fixture).Path -eq $fixture -and (Split-Path $fixture -Leaf) -match '^build-fixture-[0-9a-f]{32}$') 'fixture root'
Remove-Item -LiteralPath $fixture -Recurse -Force
Write-Host '[STORE-02] Build summary passed. Distinct paths, missing bin, reused, protected, unknown, empty and locked content.'
