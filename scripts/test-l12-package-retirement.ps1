[CmdletBinding()]
param([string]$FixtureParent='D:\GPT\Legion12\cache\primary\retention-fixtures')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot\..\ops\windows\L12GeneratedStorage.ps1"
. "$PSScriptRoot\lib\l12-package-retirement.ps1"
$root=Assert-L12GeneratedPath (Join-Path $FixtureParent ([guid]::NewGuid().ToString('N')))
$deploy="$root\artifacts\deploy"
$cache="$root\cache\primary\release\pinned"
$null=New-Item -ItemType Directory -Path $deploy,$cache -Force
$log="$root\events.jsonl"
$null=New-Item -ItemType File -Path $log
function Assert-That($Test,[string]$Label) { if (!$Test) { throw "Failed: $Label" } }
function Must-Stop([scriptblock]$Action,[string]$Label) {
    try { $null=& $Action } catch {
        if ($_.Exception.Message -notmatch $Label) { throw }
        return
    }
    throw "Missing rejection: $Label"
}
$old=[datetime]::UtcNow.AddDays(-18)
$asset='e'*64
$master="$deploy\l12-card-assets-$asset.tar.gz"
[IO.File]::WriteAllBytes($master,[Convert]::FromHexString('1F8B080000000000000363600000FF12D94102000000'))
$ids=@(1..16 | ForEach-Object { $_.ToString('x40') })
$paths=@{}
function New-Pair([int]$N) {
    $id=$ids[$N]
    $base=if ($N -eq 16) { $legacy } elseif ($N -in 0,1) { $cache } else { $deploy }
    $dir="$base\$id"; $paths[$N]=$dir
    $proof="$base\verification-evidence\$id\20250101T000000Z-$('a'*32)"
    $null=New-Item -ItemType Directory -Path $dir,$proof -Force
    $app="$dir\l12-release-$id.tar.gz"
    $card=if ($N -eq 16) { "$base\l12-card-assets-$asset.tar.gz" } else { "$dir\l12-card-assets-$asset.tar.gz" }
    [IO.File]::WriteAllText($app,"fixture-$N")
    if ($N -eq 5) { $null=New-Item -ItemType HardLink -Path $card -Target $master }
    else { [IO.File]::Copy($master,$card) }
    $doc=@{schema=3;commit=$id;releaseArchive=$app;cardAssetsArchive=$card;cardAssetsHash=$asset
        runtimeDataCompatibility='l12-runtime-v1';requiresExternalStopPermit=$true;deploymentDrainProtocol=1
        runtimeSourceCompatibility='b'*64;generatedAt=$old.AddHours($N).ToString('o')
        releaseBaseCommit=$ids[3];releaseSha256=(Get-FileHash $app).Hash.ToLowerInvariant()
        cardAssetsSha256=(Get-FileHash $card).Hash.ToLowerInvariant()}
    $doc | ConvertTo-Json | Set-Content "$dir\l12-release-$id.json"
    'keep' | Set-Content "$dir\stage-cache.json"
    @{schema=1;commit=$id;status='success';stages=@(@{passed=($N -ne 6)})} |
        ConvertTo-Json -Depth 5 | Set-Content "$proof\timings.json"
    if ($N -eq 7) { 'keep' | Set-Content "$dir\PINNED" }
    if ($N -eq 8) { 'unknown' | Set-Content "$dir\business.db" }
    if ($N -eq 9) { 'broken' | Set-Content $app }
    if ($N -eq 10) { 'keep' | Set-Content "$proof\failure.log" }
}
0..15 | ForEach-Object { New-Pair $_ }
$null=New-Item -ItemType Directory -Path "$root\artifacts\release-sessions\$($ids[11])-$($ids[0])"
$closed="$root\artifacts\release-sessions\$($ids[0])-$($ids[4])"
$null=New-Item -ItemType Directory -Path $closed
@{base=$ids[0];commit=$ids[4];event='open';facts=@{commit=$ids[4];health='ok';immediate=$false;scheduled=$false;blocked=$false}} |
    ConvertTo-Json -Compress | Set-Content "$closed\events.jsonl"
Get-ChildItem -LiteralPath $root -Recurse -Force | Sort-Object FullName -Descending |
    ForEach-Object { $_.LastWriteTimeUtc=$old }
(Get-Item "$($paths[12])\stage-cache.json").LastWriteTimeUtc=[datetime]::UtcNow
$script:maintenance=$false
function Invoke-RestMethod($Uri,$Method,$TimeoutSec,$MaximumRedirection) {
    $index=if ($Uri -like '*/testrun/*') { 1 } else { 0 }
    @{status='ok';maintenance=$script:maintenance;serverVersion=$ids[$index]}
}
$auto=@(Get-L12AutomaticPins $root)
Assert-That ($auto.Count -eq 3 -and $auto[2] -ceq $ids[3]) 'automatic pins'
Assert-L12LivePins $auto
Must-Stop { Assert-L12LivePins $ids[1..3] } 'Live pin mismatch'
$script:maintenance=$true
Must-Stop { Get-L12AutomaticPins $root } 'Live state uncertain'
$script:maintenance=$false
$history="$root\artifacts\local-retirement"
$null=New-Item -ItemType Directory -Path $history
Assert-That (Test-L12RetentionDue $root 50GB) 'first run'
'{"state":"complete","applied":true,"scope":"All"}' | Set-Content "$history\fixture.jsonl"
Assert-That (!(Test-L12RetentionDue $root 50GB)) 'skip recent'
Assert-That (Test-L12RetentionDue $root 39GB) 'low free space'
(Get-Item "$history\fixture.jsonl").LastWriteTimeUtc=$old
Assert-That (Test-L12RetentionDue $root 50GB) 'weekly'
$script:busy=$false
function Test-L12RetentionIdle($Row) { !$script:busy }
$script:latePin=$null
$script:change=$false
function Assert-L12LivePins($Required) {
    if ($script:latePin) { $null=New-Item -ItemType Directory -Path $script:latePin }
    if ($script:change) { 'keep'|Set-Content "$($paths[4])\PINNED" }
}
$options=@{Root=$root;Required=$ids[0..2];Pending=@($ids[13]);Ancestors=[Collections.Generic.HashSet[string]]::new([string[]]$ids);Log=$log}
$planned=@(Invoke-L12PackageRetirement @options)
Assert-That ($planned.Count -eq 2 -and $ids[4] -in $planned.commit -and $ids[5] -in $planned.commit) 'only safe, old, complete, unprotected groups'
Assert-That ((Get-Item $log).Length -eq 0 -and (Get-ChildItem $paths[4]).Count -eq 4) 'preview read only'
$script:busy=$true
Assert-That (@(Invoke-L12PackageRetirement @options).Count -eq 0) 'busy'
$script:busy=$false
$bad=$options.Clone();$bad.Required=@($ids[0],$ids[1],$ids[9])
Must-Stop { Invoke-L12PackageRetirement @bad -Apply } 'Missing or corrupt'
$bad=$options.Clone();$bad.Ancestors=[Collections.Generic.HashSet[string]]::new()
Assert-That (@(Invoke-L12PackageRetirement @bad).Count -eq 0) 'unmerged history'
$script:change=$true
Must-Stop { Invoke-L12PackageRetirement @options -Apply } 'changed or busy'
Assert-That ((Get-Item $log).Length -eq 0) 'drift stopped before first removal'
$script:change=$false
$marker="$($paths[4])\PINNED"
Assert-L12RetentionPath $root $marker
Remove-Item -LiteralPath $marker
$applied=@(Invoke-L12PackageRetirement @options -Apply)
Assert-That ($applied.Count -eq 2 -and @(Get-Content $log).Count -eq 6) 'three files recorded'
Assert-That ((Get-ChildItem $paths[4]).Count -eq 2 -and (Get-ChildItem $paths[5]).Count -eq 3) 'sidecars and shared link preserved'
Assert-That ((Test-Path $master) -and (Test-Path "$($paths[8])\business.db")) 'shared object and data intact'
Assert-That (@(Invoke-L12PackageRetirement @options -Apply).Count -eq 0) 'repeat no-op'
# Legacy card assets belong to one precisely named batch, not to all
# manifests sharing a card version. A reference from another root vetoes it.
$legacy="$root\cache\primary\release\test-dddddddd"
$ids+=@(('d'*40))
New-Pair 16
$dir=$paths[16]
$manifest="$dir\l12-release-$($ids[16]).json"
$legacyCard="$legacy\l12-card-assets-$asset.tar.gz"
$doc=Read-L12RetentionJson $manifest
Get-ChildItem -LiteralPath $legacy -Recurse -Force|Sort-Object FullName -Descending|ForEach-Object{$_.LastWriteTimeUtc=$old}
[void]$options.Ancestors.Add($ids[16])
$testLegacy={ @(Invoke-L12PackageRetirement @options).Count }
Assert-That ((& $testLegacy) -eq 0) 'a new legacy directory cannot displace a recently protected version'
$doc.generatedAt=$old.AddDays(-1).ToString('o')
$doc|ConvertTo-Json|Set-Content $manifest
(Get-Item $manifest).LastWriteTimeUtc=$old
$preview=@(Invoke-L12PackageRetirement @options)
Assert-That ($preview.Count -eq 1 -and $preview[0].commit -ceq $ids[16]) 'single legacy batch'
$pin=$options.Clone();$pin.Pending+=$ids[16]
Assert-That (@(Invoke-L12PackageRetirement @pin).Count -eq 0) 'pending legacy'
(Get-Item $legacyCard).LastWriteTimeUtc=[datetime]::UtcNow
Assert-That ((& $testLegacy) -eq 0) 'recent batch card'
(Get-Item $legacyCard).LastWriteTimeUtc=$old
foreach ($name in @('PINNED','unexpected',('f'*40))) {
    $marker=Join-Path $legacy $name
    $null=New-Item -ItemType Directory -Path $marker
    Assert-That ((& $testLegacy) -eq 0) "batch blocker $name"
    Assert-L12RetentionPath $root $marker
    Remove-Item -LiteralPath $marker
}
$second="$legacy\verification-evidence\$($ids[7])"
$null=New-Item -ItemType Directory -Path $second
Assert-That ((& $testLegacy) -eq 0) 'conflicting evidence'
Assert-L12RetentionPath $root $second
Remove-Item -LiteralPath $second
$shared="$root\shared.tar.gz"
$null=New-Item -ItemType HardLink -Path $shared -Target $legacyCard
Assert-That ((& $testLegacy) -eq 0) 'shared legacy card preserves both files'
Assert-L12RetentionPath $root $shared
Remove-Item -LiteralPath $shared
$beforeMaster=[IO.File]::ReadAllBytes($master)
[IO.File]::WriteAllBytes($master,($beforeMaster+[byte]1))
Assert-That ((& $testLegacy) -eq 0) 'master body mismatch'
[IO.File]::WriteAllBytes($master,$beforeMaster)
$other="$($paths[7])\l12-release-$($ids[7]).json"
$saved=Read-L12RetentionJson $other
$alias=$saved.Clone()
$alias.cardAssetsArchive=$legacyCard.Replace('\','/')
$alias|ConvertTo-Json|Set-Content $other
Assert-That ((& $testLegacy) -eq 0) 'other manifest also references card'
$saved|ConvertTo-Json|Set-Content $other
$script:latePin="$root\artifacts\release-sessions\$($ids[0])-$($ids[16])"
Must-Stop { Invoke-L12PackageRetirement @options -Apply } 'changed or busy'
Assert-That ((Test-Path $legacyCard) -and (Test-Path $doc.releaseArchive)) 'late session protects entire batch'
Assert-L12RetentionPath $root $script:latePin
Remove-Item -LiteralPath $script:latePin
$script:latePin=$null
$batch=@(Invoke-L12PackageRetirement @options -Apply)
Assert-That ($batch.Count -eq 1 -and $batch[0].files.Count -eq 2 -and
    !(Test-Path -LiteralPath $legacyCard) -and !(Test-Path -LiteralPath $doc.releaseArchive) -and
    (Test-Path -LiteralPath $master) -and (Test-Path -LiteralPath $manifest)) 'legacy pair only'
$events=@(Get-Content $log -Tail 4|ForEach-Object {$_ | ConvertFrom-Json})
Assert-That ($events[0].state -eq 'intent' -and $events[0].target.path -eq $legacyCard -and
    $events[0].target.header.Length -eq 20 -and $events[1].state -eq 'removed' -and
    $events[3].target.path -eq $doc.releaseArchive) 'record the gzip header before removing either file'
Assert-That ((& $testLegacy) -eq 0) 'legacy repeat no-op'
'PASS legacy single batch, protections, reference veto, recovery master and repeat'
$foreign="$($paths[7])\l12-release-$($ids[7]).json"
$doc=Read-L12RetentionJson $foreign
$doc.releaseArchive="$($paths[0])\foreign.tar.gz"
$doc|ConvertTo-Json|Set-Content $foreign
Must-Stop { Invoke-L12PackageRetirement @options -Apply } 'Cross-reference'
"PASS 16 synthetic release groups, safeguards, three removals, repeat and reference veto"
