[CmdletBinding()]
param([Parameter(Mandatory)][string]$TestRoot)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$ops=Join-Path $PSScriptRoot '../ops/windows'
. (Join-Path $ops 'L12GeneratedStorage.ps1')
$work=Assert-L12GeneratedPath (Join-Path $TestRoot ('nas-retention-'+[guid]::NewGuid().ToString('N')))
$nas=Assert-L12GeneratedPath (Join-Path $work 'fixture')
$receipts=Assert-L12GeneratedPath (Join-Path $work 'receipts')
$null=New-Item -Path "$nas/groups" -ItemType Directory -Force
$policy=Join-Path $work 'policy.json'
@{schema=1;status='active';destinationRoot='synthetic';keepLatestGroups=2;unpinnedMaxAgeDays=90
  protectedPrefixes=@('hold')}|ConvertTo-Json|Set-Content -LiteralPath $policy
# Substitute the UNC-only boundary in a disposable copy. The production script has
# no local test switch and cannot accept this dummy policy.
$original=Get-Content -Raw -LiteralPath (Join-Path $ops 'Invoke-L12NasRetention.ps1')
$needle='$root=Assert-NasRoot $policy.destinationRoot'
if(!$original.Contains($needle)){throw 'fixture boundary changed'}
$scriptPath=Join-Path $work 'retention.ps1'
$original.Replace($needle,'$root=Assert-L12GeneratedPath (Join-Path $PSScriptRoot ''fixture'')') |
    Set-Content -LiteralPath $scriptPath -Encoding utf8NoBOM
Copy-Item -LiteralPath (Join-Path $ops 'L12GeneratedStorage.ps1') -Destination $work

function New-FixtureGroup([string]$Name,[int]$Age,[bool]$Pinned=$false,[string]$Body=$Name) {
    $dir=Join-Path $nas "groups/$Name"
    $null=New-Item -ItemType Directory -Path "$dir/data" -Force
    [IO.File]::WriteAllText("$dir/data/file.gz",$Body)
    (Get-FileHash -LiteralPath "$dir/data/file.gz").Hash|Set-Content -LiteralPath "$dir/data/file.gz.sha256"
    $files=@(foreach($item in Get-ChildItem -LiteralPath "$dir/data" -File){
        @{path="data/$($item.Name)";bytes=$item.Length;sha256=(Get-FileHash -LiteralPath $item.FullName).Hash.ToLowerInvariant()}
    })
    @{schema=1;status='verified';layout='grouped';cleanupEligible=$true;group=$Name;pinned=$Pinned
      completedUtc=[DateTimeOffset]::UtcNow.AddDays(-$Age).ToString('o');files=$files;fileCount=$files.Count}|
        ConvertTo-Json -Depth 6|Set-Content -LiteralPath "$dir/nas-group.json" -Encoding utf8NoBOM
}
function Invoke-FixtureRun([string]$Expected,[string]$Mode='Plan'){
    $run=& $scriptPath -PolicyPath $policy -ReceiptDirectory $receipts -Mode $Mode
    $record=Get-Content -Raw -LiteralPath $run.receiptPath|ConvertFrom-Json
    if($record.status -ne $Expected){throw "expected $Expected received $($record.status) $($record.blocked)"}
    return $record
}
$null=Invoke-FixtureRun 'nothing-eligible'
foreach($type in 'production','test','evidence'){
    New-FixtureGroup "$type-a" 125
    New-FixtureGroup "$type-b" 120
}
New-FixtureGroup 'production-duplicate' 115 $false 'production-b'
New-FixtureGroup 'test-pinned' 260 $true
New-FixtureGroup 'production-PrivateCopy' 290
New-FixtureGroup 'evidence-holdcopy' 280
New-FixtureGroup 'unknown' 300
New-FixtureGroup 'test-new' 89
New-FixtureGroup 'test-extra' 2
New-FixtureGroup 'test-broken' 270
'{'|Set-Content -LiteralPath "$nas/groups/test-broken/nas-group.json"
New-FixtureGroup 'evidence-marker' 270
'keep'|Set-Content -LiteralPath "$nas/groups/evidence-marker/PINNED"
$plan=Invoke-FixtureRun 'candidate-found'
if($plan.candidate -ne 'groups\test-a' -or ($plan.candidates -join ',') -ne 'groups\test-a,groups\test-b' -or $plan.pendingReview -ne 2 -or
   $plan.excluded -notcontains 'groups\test-broken' -or $plan.latestByClass.production -notcontains 'groups\production-a'){
    throw 'isolation or duplicate guard'
}
# Corrupt the second candidate. A preflight failure must preserve the first too.
[IO.File]::WriteAllText("$nas/groups/test-b/data/file.gz",'TEST-B')
$blockedPlan=Invoke-FixtureRun 'blocked-preserved'
if($blockedPlan.candidates.Count){throw 'blocked plan exposed a deletion list'}
$failed=$false
try{$null=& $scriptPath -PolicyPath $policy -ReceiptDirectory $receipts -Mode Apply}
catch{$failed=$_.Exception.Message -match 'PROOF_BLOCKED'}
if(!$failed -or !(Test-Path -LiteralPath "$nas/groups/test-a")){throw 'preflight must fence entire run'}
New-FixtureGroup 'test-b' 120
$applied=Invoke-FixtureRun 'deleted-verified-groups' Apply
if(!$applied.deleted -or $applied.deletedBytes -le 0 -or (Test-Path -LiteralPath "$nas/groups/test-a") -or
    (Test-Path -LiteralPath "$nas/groups/test-b") -or $applied.deletedCount -ne 2){throw 'drain due groups'}
$proofs=@(Get-ChildItem -LiteralPath $receipts -Filter '*.deleted.json'|Sort-Object Name)
if($proofs.Count -ne 2 -or (Get-Content $proofs[0].FullName -Raw|ConvertFrom-Json).name -ne 'groups\test-a'){throw 'per-group proof order'}
$null=Invoke-FixtureRun 'nothing-eligible' Apply
New-FixtureGroup 'test-b' 120
$target="$nas/groups/test-b"
$meta="$target/nas-group.json"
$raw=Get-Content -LiteralPath $meta -Raw
foreach($path in '../escape.gz','C:\drive.gz','/absolute.gz','data/PINNED.gz'){
    $m=$raw|ConvertFrom-Json
    ($m.files|Where-Object path -eq 'data/file.gz').path=$path
    $m|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $meta
    $null=Invoke-FixtureRun 'blocked-preserved'
}
$m=$raw|ConvertFrom-Json
($m.files|Where-Object path -eq 'data/file.gz').path='data/file.gz.sha256'
$m|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $meta
$incomplete=Invoke-FixtureRun 'nothing-eligible'
if(($incomplete.inventory|Where-Object name -eq 'groups\test-b').reason -ne 'incomplete-or-mixed'){throw 'receipt-only bundle'}
$raw|Set-Content -LiteralPath $meta
[IO.File]::WriteAllText("$target/data/file.gz",'TEST-B')
$null=Invoke-FixtureRun 'blocked-preserved'
New-FixtureGroup 'test-b' 120
[IO.File]::WriteAllText("$nas/groups/test-extra/data/file.gz",'other')
$null=Invoke-FixtureRun 'blocked-preserved'
New-FixtureGroup 'test-extra' 2
$null=Invoke-FixtureRun 'candidate-found'
'keep'|Set-Content -LiteralPath "$target/data/not-listed"
$null=Invoke-FixtureRun 'blocked-preserved'
$rejected=$false
try{ $null=& $scriptPath -PolicyPath $policy -ReceiptDirectory $receipts -Mode Apply }
catch{ $rejected=$_.Exception.Message -match 'PROOF_BLOCKED' }
if(!$rejected -or !(Test-Path -LiteralPath "$target/data/not-listed") -or !(Test-Path -LiteralPath $meta)){throw 'unexpected deletion'}
"NAS retention passed. Synthetic test-a and test-b retired in order. Evidence $work"

# Synthetic production snapshots are older than the normal 90-day floor.
# Their creation times, not the copy dates, drive the seven-day keep set.
foreach ($i in 1..7) {
    $d=[DateTimeOffset]::UtcNow.AddDays(-130-$i)
    $name='formal-'+$i
    $folder=Join-Path $nas "formal-server-backups/$name"
    $null=New-Item -ItemType Directory -Path $folder -Force
    $pack='runtime-before-abcdef123456-'+$d.ToString('yyyyMMddTHHmmssZ')+'.tar.gz'
    Set-Content -LiteralPath "$folder/$pack" -Value "formal-$i"
    Set-Content -LiteralPath "$folder/$pack.sha256" -Value (Get-FileHash "$folder/$pack").Hash
    $files=@(foreach($file in Get-ChildItem -LiteralPath $folder -File){
        @{path=$file.Name;bytes=$file.Length;sha256=(Get-FileHash -LiteralPath $file.FullName).Hash}
    })
    @{schema=1;status='verified';cleanupEligible=$true;pinned=$false;group=$name;layout='grouped';
      completedUtc=$d.ToString('o');files=$files;fileCount=2}|ConvertTo-Json -Depth 4|Set-Content -LiteralPath "$folder/nas-group.json"
}
$run=& $scriptPath -PolicyPath $policy -ReceiptDirectory $receipts -Mode Plan
$tiers=Get-Content -LiteralPath $run.receiptPath -Raw|ConvertFrom-Json
if (@($tiers.inventory | Where-Object { $_.name -like '*formal-server-backups*' -and $_.reason -in 'calendar','recent' }).Count -ne 7) {
    throw 'production snapshot calendar retention failed'
}
