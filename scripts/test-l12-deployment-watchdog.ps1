#requires -Version 7.4
# Fake the OS, SSH, admin API and release files. No real credentials or task operations.
param([Parameter(Mandatory)][string]$OutputRoot)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/../ops/windows/L12GeneratedStorage.ps1"
$root=Assert-L12GeneratedPath -Path "$OutputRoot/$([guid]::NewGuid().ToString('N'))" -Purpose 'watchdog fixture'
$tools="$root/ops/windows"
$null=[IO.Directory]::CreateDirectory($tools)
foreach($file in 'Invoke-L12DeploymentWatchdog','Register-L12DeploymentWatchdogTask','L12WatchdogPlan'){
    Copy-Item "$PSScriptRoot/../ops/windows/$file.ps1" "$tools/$file.ps1"
}
$runner="$tools/Invoke-L12DeploymentWatchdog.ps1"
$register="$tools/Register-L12DeploymentWatchdogTask.ps1"
$src="$root/plan.json"
$dir="$root/receipts"
$fixture=@{calls=0; writes=0; resumes=0; server='ready'; lastProbe='ready'; probes=0; registration=0; removes=0
    version=42; games=0; scheduled=$false; down=$false; immediate=$true; failVerify=$false; head='b'*40; change=$false}
$doc=@{schema=1;base='a'*40;target='b'*40;plannedDeployUtc=[DateTimeOffset]::UtcNow.AddMinutes(-30).ToString('o')
    expiresUtc=[DateTimeOffset]::UtcNow.AddHours(1).ToString('o');maintenanceVersion=42;recoverAuthorized=$true;authorizationRef='synthetic'}
$fixture.commit=$doc.base
$watchOpts=@{PlanPath=$src;OutputDirectory=$dir}
function Write-Plan($data){$data|ConvertTo-Json|Set-Content $src -Encoding utf8}
function Reject([scriptblock]$Test){$failed=$false;try{& $Test|Out-Null}catch{$failed=$true};if(!$failed){throw "unexpected acceptance $Test"}}
function Invoke-RestMethod {
    $fixture.calls++
    if ($fixture.down){throw 'simulated network outage'}
    @{maintenance=$fixture.immediate;serverVersion=$fixture.commit;status=if($fixture.immediate){'maintenance'}else{'ok'}}
}
function git {if (($args -join ' ') -cne 'rev-parse HEAD'){throw 'git not stubbed'};$global:LASTEXITCODE=0;$fixture.head}
function ssh {
    $global:LASTEXITCODE=0
    if ($args[-1] -notmatch 'flock -n .+deployment-blocked' -or $args[-1] -match 'systemctl'){throw 'unexpected probe'}
    $fixture.probes++
    if($fixture.probes -eq 1){$fixture.server}else{$fixture.lastProbe}
}
function Get-ScheduledTask {}
function New-ScheduledTaskAction {param($Execute,$Argument);$fixture.action=$Argument;1}
function New-ScheduledTaskPrincipal {param($UserId,$LogonType,$RunLevel);$fixture.logon=$LogonType;1}
function New-ScheduledTaskSettingsSet {1}
function New-ScheduledTaskTrigger {1}
function Register-ScheduledTask {$fixture.registration++}
function Unregister-ScheduledTask {$fixture.removes++}
@'
function Assert-L12GeneratedPath($Path,$Purpose){
    if ($Path -like 'D:/GPT/Legion12/artifacts/release-sessions/*'){return "$root/session"}
    if (!$Path.StartsWith($root)){throw "outside fixture $Path"}
    return $Path
}
'@|Set-Content "$tools/L12GeneratedStorage.ps1"
'function Resolve-L12SshOptions { "-offline" }' |Set-Content "$tools/L12DeployTarget.ps1"
@'
param($ReleaseAction,$ExpectedCommit,$ExpectedConfigVersion,$Reason,$BeforeWatchdogFinish)
if ($ExpectedCommit -ne $fixture.commit){throw 'wrong commit'}
$answer=[pscustomobject]@{commit=$fixture.commit;immediate=$fixture.immediate;scheduled=$fixture.scheduled
    blocked=$fixture.immediate;games=$fixture.games;version=$fixture.version;health=if($fixture.immediate){'maintenance'}else{'ok'}}
if ($ReleaseAction -eq 'Finish'){
    if ($fixture.change){Add-Content $src ' '}
    if ($ExpectedConfigVersion -ne 42){throw 'wrong version'}
    & $BeforeWatchdogFinish $answer
    $fixture.writes++
    $fixture.immediate=$false
    $fixture.version++
    $answer.version++
    $answer.immediate=$false
    $answer.blocked=$false
    $answer.health='ok'
} elseif ($ReleaseAction -ne 'Read'){throw 'unexpected action'}
$answer
exit 0
'@|Set-Content "$tools/End-L12ImmediateMaintenance.ps1"
@'
param($Phase,$Base,[switch]$ProductionAuthorized,[switch]$RequireFull,$BeforeWatchdogFinish)
if ($Phase -ne 'Resume' -or $Base -ne $doc.base -or !$ProductionAuthorized){throw 'unapproved release'}
$fixture.resumes++
if ($fixture.failVerify){throw 'public check failed'}
& "$PSScriptRoot/End-L12ImmediateMaintenance.ps1" -ReleaseAction Finish -ExpectedCommit $fixture.commit -ExpectedConfigVersion 42 -BeforeWatchdogFinish $BeforeWatchdogFinish|Out-Null
exit 0
'@|Set-Content "$tools/Invoke-L12ReleaseSession.ps1"
function Check([string]$decision,[bool]$recovery=$true){
    $fixture.probes=0
    $before=$fixture.writes
    $existing=@(Get-ChildItem $dir -File -ErrorAction SilentlyContinue|ForEach-Object Name)
    $global:LASTEXITCODE=0
    & $runner @watchOpts -Recover:$recovery
    $code=$LASTEXITCODE
    $new=@(Get-ChildItem $dir -File|Where-Object Name -notin $existing)
    if ($new.Count -ne 1){throw 'expected single receipt'}
    $rec=Get-Content $new[0].FullName -Raw|ConvertFrom-Json
    if ($rec.decision -ne $decision -or $rec.recovered -ne ($decision -eq 'recovered') -or
        $fixture.writes -ne ($before+[int]$rec.recovered) -or (($decision -notin 'healthy','recovered') -and $code -ne 2)){
        throw "expected $decision, got $($rec.decision) code $code"
    }
    "PASS $decision"
}
foreach($case in @(@('recoverAuthorized','false'),@('recoverAuthorized','true'),@('recoverAuthorized',1),
    @('maintenanceVersion','42'),@('maintenanceVersion',0),@('authorizationRef',''),@('recoverAuthorized',$false),
    @('expiresUtc',$null),@('plannedDeployUtc','2026-12-18T05:30:00'),@('graceMinutes',0),@('target',$doc.base))){
    $bad=$doc.Clone();$bad[$case[0]]=$case[1];Write-Plan $bad
    Reject {& $runner @watchOpts -Recover}
    Reject {& $register -PlanPath $src -Recover}
}
Write-Plan $doc
$hash=(Get-FileHash $src).Hash
& $register -PlanPath $src
& $register -PlanPath $src -Remove
& $register -PlanPath $src -Apply -WhatIf
if ($fixture.registration -or $fixture.removes){throw 'preview mutated scheduled tasks'}
& $register -PlanPath $src -Apply -Recover
if ($fixture.registration -ne 1 -or $fixture.logon -ne 'S4U' -or !$fixture.action.Contains($hash)){throw 'unbound task'}
$other=$doc.Clone();$other.plannedDeployUtc=[DateTimeOffset]::UtcNow.AddMinutes(3).ToString('o');Write-Plan $other
Reject {& $runner @watchOpts -ExpectedPlanHash $hash}
& $runner @watchOpts -Recover
$other=$doc.Clone();$other.expiresUtc=[DateTimeOffset]::UtcNow.AddMinutes(-1).ToString('o');Write-Plan $other
& $runner @watchOpts -Recover
if ($fixture.calls){throw 'invalid or inactive plan made a request'}
'PASS strict plans, preview, hash, noninteractive registration, due and expiry'
Write-Plan $doc
$fixture.down=$true;Check service-unreachable;$fixture.down=$false
$fixture.commit='c'*40;Check unexpected-health;$fixture.commit=$doc.base
$fixture.server='busy';Check deployment-busy-or-unknown
$fixture.server=@('ready','unknown');Check deployment-busy-or-unknown
$fixture.server='ready'
$fixture.version=43;Check maintenance-owner-or-activity-mismatch;$fixture.version=42
$fixture.scheduled=$true;Check maintenance-owner-or-activity-mismatch;$fixture.scheduled=$false
$fixture.games=1;Check maintenance-owner-or-activity-mismatch;$fixture.games=0
Check deploy-not-started $false
$fixture.lastProbe='blocked';Check recovery-not-confirmed;$fixture.lastProbe='ready'
$fixture.change=$true;Check recovery-not-confirmed;$fixture.change=$false;Write-Plan $doc
$lock=[IO.File]::Open("$root/session/session.lock",'OpenOrCreate','ReadWrite','None')
try {Check recovery-not-confirmed} finally {$lock.Dispose()}
Check recovered
Check healthy
$fixture.commit=$doc.target;$fixture.immediate=$true;$fixture.version=42
Check switched-not-opened $false
Check recovery-not-confirmed
'{"version":42}'|Set-Content "$root/session/owned.json"
$fixture.failVerify=$true;Check recovery-not-confirmed;$fixture.failVerify=$false
Check recovered
if ($fixture.resumes -ne 2 -or $fixture.writes -ne 2){throw 'resume did not verify candidate or repeated write'}
'PASS watchdog synthetic checks'
