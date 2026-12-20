#requires -Version 7.4
# The watchdog never deploys, starts a service, or changes scheduled maintenance.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PlanPath,
    [ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedPlanHash,
    [string]$OutputDirectory='D:/GPT/Legion12/artifacts/deploy-watchdog',
    [switch]$Recover
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/L12GeneratedStorage.ps1"
. "$PSScriptRoot/L12DeployTarget.ps1"
. "$PSScriptRoot/L12WatchdogPlan.ps1"
$watchPath=Assert-L12GeneratedPath -Path $PlanPath -Purpose 'deployment watchdog plan'
$watchPlan=Read-L12WatchdogPlan $watchPath $ExpectedPlanHash $Recover.IsPresent
$now=[DateTimeOffset]::UtcNow
if ($now -lt $watchPlan.due -or $now -ge $watchPlan.expires) {Write-Host 'Outside watchdog window';return}
$out=Assert-L12GeneratedPath -Path $OutputDirectory -Purpose '部署看门狗回执'
$null=[IO.Directory]::CreateDirectory($out)
$receiptPath=Join-Path $out "watchdog-$($now.ToString('yyyyMMddTHHmmssZ'))-$([guid]::NewGuid().ToString('N')).json"
$watchReceipt=[ordered]@{schema=1;atUtc=$now.ToString('o');planHash=$watchPlan.hash
    maintenanceVersion=$watchPlan.maintenanceVersion;recoverRequested=[bool]$Recover;recovered=$false}
function Save-WatchdogReceipt([string]$Decision){
    $watchReceipt.decision=$Decision
    $watchReceipt | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $receiptPath -Encoding utf8
    Write-Host "[L12 看门狗] $Decision -> $receiptPath"
}
function Assert-WatchdogServer {
    $options=@(Resolve-L12SshOptions -RepositoryRoot $watchRepo -RemoteServer 'root@legion-12.com')
    $probe='flock -n /run/lock/legion12-deploy.lock sh -c ''set -eu; cd /opt/legion12-deployment; test ! -e deployment-blocked.txt; test ! -L deployment-blocked.txt; echo ready'''
    $answer=@(& ssh @options -T 'root@legion-12.com' $probe)
    if ($LASTEXITCODE -ne 0 -or $answer.Count -ne 1 -or $answer[0] -cne 'ready'){throw 'L12_WATCHDOG_SERVER_BUSY_OR_UNKNOWN'}
}
function Assert-WatchdogHold($State) {
    if ($null -eq $State -or $State.commit -cne $watchVersion -or $State.version -ne $watchPlan.maintenanceVersion -or
        $State.immediate -isnot [bool] -or !$State.immediate -or $State.scheduled -isnot [bool] -or $State.scheduled -or
        $State.blocked -isnot [bool] -or !$State.blocked -or $State.health -cne 'maintenance' -or
        ($State.games -isnot [long] -and $State.games -isnot [int]) -or $State.games -ne 0) {throw 'L12_WATCHDOG_NOT_OWNED'}
}
$watchRepo=(Resolve-Path "$PSScriptRoot/../..").Path
$maintenanceScript="$PSScriptRoot/End-L12ImmediateMaintenance.ps1"
$guard={
    param($Observed)
    Assert-WatchdogHold $Observed
    Assert-WatchdogServer
    $fresh=Read-L12WatchdogPlan $watchPath $watchPlan.hash $true
    $at=[DateTimeOffset]::UtcNow
    if ($at -lt $fresh.due -or $at -ge $fresh.expires){throw 'L12_WATCHDOG_WINDOW_CLOSED'}
}
$watchLock=$null
$decision='service-unreachable'
try {
    $health=Invoke-RestMethod -Uri 'https://legion-12.com/health' -MaximumRedirection 0 -TimeoutSec 15
    $decision='unexpected-health'
    $watchVersion=$health.serverVersion
    if ($watchVersion -isnot [string] -or $watchVersion -cnotin @($watchPlan.base,$watchPlan.target) -or
        $health.maintenance -isnot [bool]) {throw 'unexpected version or health'}
    $watchReceipt.commit=$watchVersion
    if (!$health.maintenance -and $health.status -ceq 'ok'){Save-WatchdogReceipt 'healthy';return}
    if (!$health.maintenance -or $health.status -cne 'maintenance'){throw 'maintenance mismatch'}
    $decision='deployment-busy-or-unknown'
    Assert-WatchdogServer
    $decision='state-unavailable'
    $state=& $maintenanceScript -ReleaseAction Read -ExpectedCommit $watchVersion
    if ($LASTEXITCODE -ne 0 -or !$state){throw 'no state'}
    $decision='maintenance-owner-or-activity-mismatch'
    $watchReceipt.observedVersion=$state.version
    Assert-WatchdogHold $state
    $switched=$watchVersion -ceq $watchPlan.target
    $decision=if($switched){'switched-not-opened'}else{'deploy-not-started'}
    if (!$Recover){throw 'alert only'}
    $decision='recovery-not-confirmed'
    $session=Assert-L12GeneratedPath -Path "D:/GPT/Legion12/artifacts/release-sessions/$($watchPlan.base)-$($watchPlan.target)" -Purpose '发布会话'
    if ($switched) {
        # Only the existing Resume path may verify the index and WebSocket and open a switched release.
        $owned=Get-Content "$session/owned.json" -Raw | ConvertFrom-Json
        if ($owned.version -ne $watchPlan.maintenanceVersion){throw 'owner changed'}
        Push-Location $watchRepo
        try {
            $head=git rev-parse HEAD
            if ($LASTEXITCODE -or $head -cne $watchPlan.target){throw 'checkout changed'}
            & "$PSScriptRoot/Invoke-L12ReleaseSession.ps1" -Phase Resume -Base $watchPlan.base -ProductionAuthorized -RequireFull -BeforeWatchdogFinish $guard
            if (!$? -or $LASTEXITCODE) {throw 'resume failed'}
        } finally {Pop-Location}
        $opened=& $maintenanceScript -ReleaseAction Read -ExpectedCommit $watchVersion
    } else {
        $null=[IO.Directory]::CreateDirectory($session)
        $watchLock=[IO.File]::Open("$session/session.lock",'OpenOrCreate','ReadWrite','None')
        if (Test-Path -LiteralPath "$session/owned.json"){throw 'cutover may have begun'}
        $opened=& $maintenanceScript -ReleaseAction Finish -ExpectedCommit $watchVersion -ExpectedConfigVersion $watchPlan.maintenanceVersion -Reason '定时部署未启动，按本批授权恢复原版本开放' -BeforeWatchdogFinish $guard
    }
    if ($LASTEXITCODE -or !$opened -or $opened.commit -cne $watchVersion -or
        $opened.version -ne ($watchPlan.maintenanceVersion+1) -or $opened.immediate -or
        $opened.scheduled -or $opened.blocked -or $opened.health -cne 'ok'){throw 'no open receipt'}
    $watchReceipt.recovered=$true
    $watchReceipt.openVersion=$opened.version
    Save-WatchdogReceipt 'recovered'
} catch {
    Save-WatchdogReceipt $decision
    exit 2
} finally {
    if ($watchLock){$watchLock.Dispose()}
}
