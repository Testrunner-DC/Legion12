#requires -Version 7.4
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$PlanPath,
    [ValidatePattern('^L12-Deployment-Watchdog(?:-[a-zA-Z0-9_-]+)?$')][string]$TaskName='L12-Deployment-Watchdog',
    [ValidateRange(1,60)][int]$IntervalMinutes=5,
    [switch]$Apply,
    [switch]$Recover,
    [switch]$Remove,
    [switch]$InteractiveOnly
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/L12GeneratedStorage.ps1"
. "$PSScriptRoot/L12WatchdogPlan.ps1"
if ($Remove -and $Recover) {throw 'L12_WATCHDOG_REMOVE_CONFLICT'}
$path=Assert-L12GeneratedPath -Path $PlanPath -Purpose 'deployment watchdog plan'
$watch=Assert-L12GeneratedPath -Path "$PSScriptRoot/Invoke-L12DeploymentWatchdog.ps1" -Purpose 'deployment watchdog script'
$plan=Read-L12WatchdogPlan $path '' $Recover.IsPresent
$now=[DateTimeOffset]::UtcNow
if (!$Remove -and $plan.expires -le $now){throw 'L12_WATCHDOG_PLAN_EXPIRED'}
$logon=if($InteractiveOnly){'Interactive'}else{'S4U'}
$mode=if($Remove){'Remove'}elseif($Apply){'Apply'}else{'Plan'}
$info=[ordered]@{taskName=$TaskName;mode=$mode;status='preview';recover=[bool]$Recover;logonType=$logon
    intervalMinutes=$IntervalMinutes;planHash=$plan.hash;due=$plan.due;expires=$plan.expires}
if (!$Apply -or !$PSCmdlet.ShouldProcess($TaskName,"$mode watchdog for $($plan.hash)")) {
    [pscustomobject]$info
    return
}
$marker="L12 deployment watchdog $($plan.hash)"
if ($Remove) {
    $task=Get-ScheduledTask -TaskName $TaskName -TaskPath '\' -ErrorAction Stop
    if ($task.Description -cne $marker) {throw 'L12_WATCHDOG_FOREIGN_TASK'}
    Unregister-ScheduledTask -TaskName $TaskName -TaskPath '\' -Confirm:$false -ErrorAction Stop
    $info.status='removed'
} else {
    $pwsh=Join-Path $PSHOME 'pwsh.exe'
    if (!(Test-Path -LiteralPath $pwsh -PathType Leaf) -or !(Test-Path -LiteralPath $watch -PathType Leaf)) {
        throw 'L12_WATCHDOG_SCRIPT_MISSING'
    }
    $arguments=@('-NoLogo','-NoProfile','-NonInteractive','-File',('"'+$watch+'"'),'-PlanPath',('"'+$path+'"'),'-ExpectedPlanHash',$plan.hash)
    if ($Recover){$arguments+='-Recover'}
    $action=New-ScheduledTaskAction -Execute $pwsh -Argument ($arguments -join ' ')
    $start=if ($plan.due -gt $now.AddSeconds(10)) {$plan.due} else {$now.AddSeconds(10)}
    if ($plan.expires -lt $start.AddMinutes(1)){throw 'L12_WATCHDOG_WINDOW_TOO_SHORT'}
    $trigger=New-ScheduledTaskTrigger -Once -At $start.LocalDateTime -RepetitionInterval (New-TimeSpan -Minutes $IntervalMinutes) -RepetitionDuration ($plan.expires-$start)
    $principal=New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType $logon -RunLevel Limited
    $settings=New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew
    # Do not overwrite a prior batch or prompt an unattended caller to replace it.
    if (Get-ScheduledTask -TaskPath '\' | Where-Object TaskName -eq $TaskName) {throw 'L12_WATCHDOG_TASK_EXISTS'}
    Register-ScheduledTask -TaskName $TaskName -TaskPath '\' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description $marker -ErrorAction Stop | Out-Null
    $info.status='registered'
}
[pscustomobject]$info
