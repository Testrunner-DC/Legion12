[CmdletBinding()]
param([string]$FixtureParent='D:\GPT\Legion12\cache\primary\st04-fixtures')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/../ops/windows/L12GeneratedStorage.ps1"
. "$PSScriptRoot/lib/l12-test-storage.ps1"
$fixture = Assert-L12GeneratedPath (Join-Path $FixtureParent ('build-fixture-'+[guid]::NewGuid().ToString('N')))
$base=Join-Path $fixture 'artifacts\evidence-retention'
$script=Join-Path $PSScriptRoot 'Invoke-L12EvidenceRetention.ps1'
$null=New-Item -ItemType Directory -Path "$base/manifests","$base/groups","$base/preserved"
function Get-CimInstance { [pscustomobject]@{ProcessId=-1;Name='fixture.exe';CommandLine='fixture'} }
function Assert-Rejected([scriptblock]$Block) {
    $blocked=$false
    try { $null=& $Block } catch { $blocked=$true }
    if (!$blocked) { throw 'unsafe evidence accepted' }
}
foreach ($case in @('capture','browser','acceptance','reproduction','summary','synthetic')) {
    $id='group-'+[guid]::NewGuid().ToString('N')
    $manifestPath=Join-Path $base "manifests\$id.json"
    $folder=Join-Path $base "groups\$id"
    $days=@{capture=7;browser=1;acceptance=30;reproduction=30;summary=90;synthetic=7}[$case]
    $name=@{capture='pic.png';browser='cache.bin';acceptance='test.webm';reproduction='example.txt';summary='summary.log';synthetic='data.db'}[$case]
    $date=[DateTime]::UtcNow.AddDays(-($days+1))
    $group=@{schema=1;group=$id;owner='fixture';kind=$case;status='closed';disposable=$true;protected=$false;closedUtc=$date}
    if ($case -eq 'synthetic') {
        $run='test-'+[guid]::NewGuid().ToString('N')
        $folder=Join-Path $fixture "cache\primary\test-temp\$run"
        $receiptFolder=Join-Path $fixture "cache\primary\test-evidence\$run"
        $null=New-Item -ItemType Directory -Path $receiptFolder
        $receipt=Join-Path $receiptFolder 'receipt.json'
        @{schema=1;status='retained';temporaryPath=$folder;completedAtUtc=$date;runId=$run}|ConvertTo-Json|Set-Content $receipt
        $proofPath=Join-Path $base "preserved\$id.json"
        @{runId=$run;commit=('a'*40);issue='closed';reproduction='minimal'}|ConvertTo-Json|Set-Content $proofPath
        $group.testRun=$run
        $group.syntheticOnly=$true
        $group.reproduced=$true
        $group.receiptSha256=(Get-FileHash $receipt).Hash
        $group.proofSha256=(Get-FileHash $proofPath).Hash
    }
    $null=New-Item -ItemType Directory -Path $folder
    $payload=Join-Path $folder $name
    Set-Content $payload 'fixture'
    $group.files=@(@{path=$name;sha256=(Get-FileHash $payload).Hash})
    $group|ConvertTo-Json -Depth 5|Set-Content $manifestPath
    $recent=& $script -Manifest $manifestPath
    if ($recent.state -ne 'retain' -or $recent.days -ne $days) {throw 'age'}
    Assert-Rejected {& $script -Manifest $manifestPath -Apply -ExpectedDigest $recent.digest}
    [IO.File]::SetLastWriteTimeUtc($payload,$date)
    [IO.Directory]::SetLastWriteTimeUtc($folder,$date)
    $old=& $script -Manifest $manifestPath
    if ($old.state -ne 'review' -or !(Test-Path $payload)) {throw 'preview'}
    Assert-Rejected {& $script -Manifest $manifestPath -Apply -ExpectedDigest ('A'*64)}
    Set-Content "$folder/PINNED" 'hold'
    Assert-Rejected {& $script -Manifest $manifestPath}
    Remove-Item -LiteralPath "$folder/PINNED"
    [IO.Directory]::SetLastWriteTimeUtc($folder,$date)
    if ($case -eq 'synthetic') {
        $group.reproduced=$false
        $group|ConvertTo-Json -Depth 5|Set-Content $manifestPath
        Assert-Rejected {& $script -Manifest $manifestPath}
        $group.reproduced=$true
        $group|ConvertTo-Json -Depth 5|Set-Content $manifestPath
    }
    $retired=& $script -Manifest $manifestPath -Apply -ExpectedDigest $old.digest
    if ($retired.state -ne 'retired' -or (Test-Path $payload) -or !(Test-Path $manifestPath)) {throw 'apply'}
    Assert-Rejected {& $script -Manifest $manifestPath -Apply -ExpectedDigest $old.digest}
}
if ((Resolve-Path -LiteralPath $fixture).Path -ne $fixture -or (Split-Path $fixture -Parent) -ne $FixtureParent -or
    (Split-Path $fixture -Leaf) -notmatch '^build-fixture-[0-9a-f]{32}$') {throw 'fixture'}
$null=@(Get-L12PlainTestTree $fixture)
Remove-Item -LiteralPath $fixture -Recurse -Force
Write-Host '[ST-04/09] 6 lifetime classes, recent, hold, wrong digest, unreproduced, apply, repeat passed.'
