[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$PlanPath,
    [string]$TaskName = 'L12-Deployment-Watchdog',
    [ValidateRange(1, 60)][int]$IntervalMinutes = 5,
    [switch]$Apply,
    [switch]$Recover,
    [switch]$Remove,
    [string]$WatchdogScript = (Join-Path $PSScriptRoot 'Invoke-L12DeploymentWatchdog.ps1')
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'L12GeneratedStorage.ps1')

if ($Remove) {
    if ($PSCmdlet.ShouldProcess($TaskName, 'remove deployment watchdog task')) {
        Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
    }
    [pscustomobject]@{ taskName = $TaskName; mode = 'Remove'; status = if ($WhatIfPreference) { 'what-if' } else { 'removed' } }
    return
}

$plan = Assert-L12GeneratedPath -Path $PlanPath -Purpose 'deployment watchdog plan'
$script = Assert-L12GeneratedPath -Path $WatchdogScript -Purpose 'deployment watchdog script'
$pwsh = (Get-Command pwsh.exe -ErrorAction Stop).Source
if (-not (Test-Path -LiteralPath $plan -PathType Leaf)) { throw 'L12_WATCHDOG_PLAN_MISSING' }
if (-not (Test-Path -LiteralPath $script -PathType Leaf)) { throw 'L12_WATCHDOG_SCRIPT_MISSING' }

$mode = if ($Apply) { 'Apply' } else { 'Plan' }
if ($PSCmdlet.ShouldProcess($TaskName, "register deployment watchdog $mode task every $IntervalMinutes minute(s)")) {
    $arguments = @('-NoLogo','-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',('"' + $script + '"'),'-PlanPath',('"' + $plan + '"'))
    if ($Recover) { $arguments += '-Recover' }
    $action = New-ScheduledTaskAction -Execute $pwsh -Argument ($arguments -join ' ')
    $trigger = New-ScheduledTaskTrigger -Once -At ([DateTime]::Now.AddMinutes(1)) -RepetitionInterval (New-TimeSpan -Minutes $IntervalMinutes) -RepetitionDuration (New-TimeSpan -Days 3650)
    $principal = New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description 'L12 定时部署看门狗：维护开启但部署未在宽限期启动/切换后未开放/服务不可达时告警，并在 plan.recoverAuthorized=true 且 -Recover 时按授权恢复开放。' -Force | Out-Null
}
[pscustomobject]@{ taskName = $TaskName; mode = $mode; intervalMinutes = $IntervalMinutes; recover = [bool]$Recover; plan = $plan;
    status = if ($WhatIfPreference) { 'what-if' } else { 'registered' } }
