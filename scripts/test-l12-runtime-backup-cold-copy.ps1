#requires -Version 7.4
# Run the real helper and its Python payload against a disposable filesystem.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputRoot)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$win=Join-Path $PSScriptRoot '../ops/windows'
. "$win/L12GeneratedStorage.ps1"
$fixture=Assert-L12GeneratedPath (Join-Path $OutputRoot ([guid]::NewGuid().ToString('N')))
$null=[IO.Directory]::CreateDirectory("$fixture/ops/windows")
Copy-Item "$win/L12GeneratedStorage.ps1" "$fixture/ops/windows/"
$program="$fixture/ops/windows/Invoke-L12RuntimeBackupColdCopy.ps1"
$script=Get-Content "$win/Invoke-L12RuntimeBackupColdCopy.ps1" -Raw
$script=$script.Replace("'D:/GPT/Legion12/artifacts/nas-storage/active-policy.json'",'$fixturePolicy')
$script=$script.Replace('$approved = Join-Path $policy.destinationRoot', '$policy.destinationRoot = $fakeNas; $approved = Join-Path $policy.destinationRoot')
if ($script.Contains('active-policy.json') -or !$script.Contains('$policy.destinationRoot = $fakeNas;')) {throw 'fixture binding drift'}
Set-Content $program $script -Encoding utf8
Set-Content "$fixture/ops/windows/L12DeployTarget.ps1" 'function Resolve-L12SshOptions { "-offline" }' -Encoding utf8
$fixturePolicy="$fixture/policy.json"
@{status='active';destinationRoot='\\offline\fixture'}|ConvertTo-Json|Set-Content $fixturePolicy
$python=if ($IsWindows){'python.exe'}else{'python3'}
$names=@('999999999999-20260101T120000Z','888888888888-20260102T120000Z','aaaaaaaaaaaa-20260103T120000Z',
    'cccccccccccc-20260104T120000Z','444444444444-20260105T120000Z','bbbbbbbbbbbb-20260106T120000Z') |
    ForEach-Object {"runtime-before-$_.tar.gz"}
Set-Content "$fixture/data.txt" 'simulated snapshot'
& tar -czf "$fixture/template.tar.gz" -C $fixture data.txt
if ($LASTEXITCODE){throw 'template'}
$digest=(Get-FileHash "$fixture/template.tar.gz").Hash.ToLowerInvariant()
function Assert-Case($Ok,$Reason) { if (!$Ok) {throw "$scenario failed $Reason"} }
function ssh {
    $command=$args[-1]
    if ($args -notcontains '-offline' -or $args -notcontains '-T') { throw 'non fixture call' }
    $source=($input -join [Environment]::NewLine).Replace("Path('/opt/legion12-deployment/runtime-backups')","Path(sys.argv.pop())")
    if ($source.Contains('/opt/') -or !$source.Contains('Path(sys.argv.pop())')){throw 'remote path not isolated'}
    $global:LASTEXITCODE=0
    $tokens=@()
    if ($command -cne 'timeout 60 python3 -I -B -') {
        if ($command -cnotmatch '^flock -n /run/lock/legion12-deploy.lock timeout 300 python3 -I -B - ([A-Za-z0-9+/=]+)$'){throw 'lock missing'}
        $tokens+=@($Matches[1])
        $calls.lock++
        switch ($scenario) {
            'lock-busy' { $global:LASTEXITCODE=1;return }
            'all-late' { if ($calls.lock -eq 2) {Set-Content "$backupRoot/$($names[1]).PINNED" 'keep'} }
            'late-pin' { Set-Content "$backupRoot/$($names[0]).PINNED" 'keep' }
            'late-ref' { Set-Content "$caseRoot/failures/f.txt" "runtimeBackup=$backupRoot/$($names[0])" }
            'late-block' { Set-Content "$caseRoot/deployment-blocked.txt" 'hold' }
            'keep-corruption' { Add-Content "$backupRoot/$($names[4])" 'changed' }
        }
    }
    $source | & $python -I -B - @tokens $backupRoot 2> "$caseRoot/python.log"
    $global:LASTEXITCODE=$LASTEXITCODE
}
function scp {
    if ($args -notcontains '-offline' -or $args[-2] -cnotmatch ':/opt/legion12-deployment/runtime-backups/([^/]+)$') {throw 'unexpected copy'}
    $calls.copy++
    Copy-Item -LiteralPath "$backupRoot/$($Matches[1])" -Destination $args[-1]
    if ($scenario -eq 'copy-corruption' -and $calls.copy -eq 3){Add-Content $args[-1] 'bad'}
    $global:LASTEXITCODE=0
}
$cases=@('inventory','plan','reclaim','multi','all-plan','all','all-ref','all-late','conflict','empty','protected','late-pin','late-ref','late-block','lock-busy','keep-corruption','copy-corruption','cold-conflict','invalid-proof','ref-only','schema-bool','missing-refs','empty-ref','inventory-no-refs')
foreach($scenario in $cases) {
    $caseRoot="$fixture/$scenario"
    $fakeNas="$caseRoot/cold"
    $backupRoot="$caseRoot/runtime-backups"
    $calls=@{copy=0;lock=0}
    foreach ($folder in @($backupRoot, "$caseRoot/failures", "$caseRoot/reconciled-failures")) {
        $null=[IO.Directory]::CreateDirectory($folder)
    }
    $pool=@($names)
    if ($scenario -in 'all-plan','all') {
        $pool+=@('runtime-before-777777777777-20260107T120000Z.tar.gz','runtime-before-666666666666-20260108T120000Z.tar.gz')
    }
    foreach($name in $pool){
        Copy-Item "$fixture/template.tar.gz" "$backupRoot/$name"
        [IO.File]::WriteAllText("$backupRoot/$name.sha256",$digest+'  '+$name+[char]10)
        @{schema=1;verified=$true;backupSha256=$digest;sqliteQuickCheck='ok';schemaAnchorsVerified=$true;latestDatabaseAndWalEqualBackup=$true} |
            ConvertTo-Json | Set-Content "$backupRoot/$name.proof.json"
    }
    $opts=@{Mode='Reclaim';StagingRoot="$caseRoot/stage";OutputDirectory="$caseRoot/results";Apply=$true}
    switch ($scenario) {
        'inventory' {$opts.Mode='Inventory';$opts.Apply=$false}
        'plan' {$opts.Apply=$false}
        'multi' {$opts.MaxGroups=2}
        'all-plan' {$opts.AllEligible=$true;$opts.Apply=$false}
        'all' {$opts.AllEligible=$true}
        'all-ref' {
            $opts.AllEligible=$true
            Set-Content "$caseRoot/failures/prior" "runtimeBackup=$backupRoot/$($names[1])"
            Set-Content "$backupRoot/$($names[2]).pinned" 'keep'
        }
        'all-late' {$opts.AllEligible=$true}
        'conflict' {$opts.AllEligible=$true;$opts.MaxGroups=1}
        'empty' {Set-Content "$backupRoot/PINNED" 'pin'}
        'protected' {
            Set-Content "$backupRoot/$($names[0]).pinned" 'pin'
            Set-Content "$caseRoot/reconciled-failures/test.json" ('{"archive":"'+$names[1]+'"}')
            Set-Content "$backupRoot/$($names[2]).retired.json" 'pending'
            Set-Content "$backupRoot/$($names[3]).PINNED" 'pin'
        }
        'ref-only' {Set-Content "$caseRoot/failures/prior" "runtimeBackup=$backupRoot/$($names[0])"}
        'schema-bool' {
            $proofPath="$backupRoot/$($names[0]).proof.json"
            $bad=Get-Content $proofPath -Raw|ConvertFrom-Json
            $bad.schema=$true
            $bad|ConvertTo-Json|Set-Content $proofPath
        }
        'empty-ref' {Set-Content "$caseRoot/failures/empty.txt" ' '}
        'missing-refs' {Rename-Item "$caseRoot/failures" 'missing'}
        'inventory-no-refs' {Rename-Item "$caseRoot/reconciled-failures" 'missing';$opts.Mode='Inventory';$opts.Apply=$false}
        'invalid-proof' {Set-Content "$backupRoot/$($names[5]).proof.json" '{}'}
        'cold-conflict' {
            $conflict="$fakeNas/formal-server-backups/$([datetime]::UtcNow.ToString('yyyyMMdd'))-999999999999"
            $null=[IO.Directory]::CreateDirectory($conflict)
            Set-Content "$conflict/$($names[0])" 'preserve'
        }
    }
    $expectedFailure=$scenario -in @('all-late','conflict','late-pin','late-ref','late-block','lock-busy','keep-corruption','copy-corruption','cold-conflict','invalid-proof','schema-bool','missing-refs','empty-ref')
    $failed=$false
    try {$result=(& $program @opts | Out-String) | ConvertFrom-Json} catch {
        $failed=$true
        if (!$expectedFailure){throw}
    }
    Assert-Case ($failed -eq $expectedFailure) 'failure disposition'
    $removed=@()
    if ($scenario -eq 'plan'){Assert-Case ($result.candidates[0] -ceq $names[0]) 'chronology'}
    if ($scenario -eq 'all-plan'){Assert-Case (($result.candidates -join ',') -ceq ($names -join ',')) 'full chronology'}
    if ($scenario -eq 'all-late'){
        $removed=@($names[0])
        $progress=Get-Content "$caseRoot/results/*.json" -Raw|ConvertFrom-Json
        Assert-Case ($calls.lock -eq 2 -and $progress.retired.Count -eq 1 -and $progress.retired[0].archive -ceq $names[0]) 'partial receipt'
    }
    if ($scenario -in 'reclaim','multi','ref-only','all','all-ref'){
        $removed=if ($scenario -eq 'multi') {$names[0..1]} elseif ($scenario -eq 'ref-only') {$names[1]} else {$names[0]}
        if ($scenario -eq 'all') {$removed=$names}
        if ($scenario -eq 'all-ref') {$removed=$names[0,3]}
        Assert-Case ($result.retired.Count -eq @($removed).Count) 'all receipts'
        Assert-Case ($calls.lock -eq @($removed).Count) 'locked commits'
        foreach($name in $removed){
            $retired=Get-Content "$backupRoot/$name.retired.json" -Raw|ConvertFrom-Json
            Assert-Case ($retired.status -ceq 'removed' -and $retired.keptSidecars) 'receipt'
            $marker=Get-Content "$backupRoot/$name.cold-verified.json" -Raw|ConvertFrom-Json
            Assert-Case ((Get-FileHash (Join-Path $marker.coldPath $name)).Hash -ieq $digest) 'cold readback'
            $registered = Get-Content -LiteralPath (Join-Path $marker.coldPath 'nas-group.json') -Raw | ConvertFrom-Json
            Assert-Case ($registered.pinned -and !$registered.cleanupEligible -and $registered.files.Count -eq 3) 'protected group'
        }
    }
    if ($scenario -eq 'inventory-no-refs'){Assert-Case ($result.missingReferenceDirs -contains 'reconciled-failures') 'missing refs not reported'}
    if ($scenario -in 'inventory','plan','all-plan','conflict','empty','protected','inventory-no-refs','schema-bool','missing-refs','empty-ref') {
        Assert-Case (!$calls.copy -and !$calls.lock -and !(Test-Path $fakeNas) -and !(Test-Path $opts.OutputDirectory)) 'unexpected side effects'
    }
    if ($scenario -in 'late-pin','late-ref','late-block','lock-busy','keep-corruption'){Assert-Case ($calls.lock -eq 1) 'unreached lock'}
    if ($scenario -eq 'cold-conflict'){Assert-Case ((Get-Content "$conflict/$($names[0])") -ceq 'preserve') 'NAS overwrite'}
    foreach ($name in $pool) {
        Assert-Case ((Test-Path "$backupRoot/$name") -eq ($name -notin $removed)) 'archive selection'
        Assert-Case ((Test-Path "$backupRoot/$name.sha256") -and (Test-Path "$backupRoot/$name.proof.json")) 'lost sidecar'
    }
    Write-Host "PASS $scenario"
}
Write-Host "PASS $($cases.Count) synthetic cold copy scenarios"
