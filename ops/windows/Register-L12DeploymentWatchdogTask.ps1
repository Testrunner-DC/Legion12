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

$document = Get-Content -LiteralPath $plan -Raw -Encoding utf8 | ConvertFrom-Json
if ($document.schema -ne 1 -or [string]$document.base -cnotmatch '^[a-f0-9]{40}$' -or [string]$document.target -cnotmatch '^[a-f0-9]{40}$' -or
    [string]::IsNullOrWhiteSpace([string]$document.plannedDeployUtc) -or
    $null -eq $document.PSObject.Properties['maintenanceVersion'] -or [long]$document.maintenanceVersion -lt 0) {
    throw 'L12_WATCHDOG_PLAN_INVALID'
}
$planned = [DateTimeOffset]$document.plannedDeployUtc
if ($null -ne $document.PSObject.Properties['graceMinutes'] -and $null -ne $document.graceMinutes) {
    $grace = [int]$document.graceMinutes
    if ($grace -lt 1 -or $grace -gt 120) { throw 'L12_WATCHDOG_PLAN_GRACE' }
}
if ($null -eq $document.PSObject.Properties['expiresUtc'] -or [string]::IsNullOrWhiteSpace([string]$document.expiresUtc)) {
    throw 'L12_WATCHDOG_PLAN_EXPIRY_REQUIRED'
}
$expires = [DateTimeOffset]$document.expiresUtc
if ($expires -le $planned) { throw 'L12_WATCHDOG_PLAN_EXPIRY_ORDER' }
$remaining = $expires.ToUniversalTime() - [DateTimeOffset]::UtcNow
if ($remaining -le [TimeSpan]::Zero) { throw 'L12_WATCHDOG_PLAN_EXPIRED' }

$authorizationRef = if ($null -ne $document.PSObject.Properties['authorizationRef']) { [string]$document.authorizationRef } else { '' }
if ($Recover -and ($document.recoverAuthorized -ne $true -or [string]::IsNullOrWhiteSpace($authorizationRef))) {
    throw 'L12_WATCHDOG_RECOVERY_NOT_AUTHORIZED'
}

$mode = if ($Apply) { 'Apply' } else { 'Plan' }
if ($PSCmdlet.ShouldProcess($TaskName, "register deployment watchdog $mode task every $IntervalMinutes minute(s) until $($expires.ToString('o'))")) {
    $arguments = @('-NoLogo','-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',('"' + $script + '"'),'-PlanPath',('"' + $plan + '"'))
    if ($Recover) { $arguments += '-Recover' }
    $action = New-ScheduledTaskAction -Execute $pwsh -Argument ($arguments -join ' ')
    $duration = $remaining + [TimeSpan]::FromMinutes(1)
    $trigger = New-ScheduledTaskTrigger -Once -At ([DateTime]::Now.AddMinutes(1)) -RepetitionInterval (New-TimeSpan -Minutes $IntervalMinutes) -RepetitionDuration $duration
    $principal = New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description 'L12 定时部署看门狗：维护开启但部署未在宽限期启动/切换后未开放/服务不可达时告警，并在 plan 授权与 -Recover 均满足时按计划维护版本恢复开放；到期自动停止。' -Force | Out-Null
}
[pscustomobject]@{ taskName = $TaskName; mode = $mode; intervalMinutes = $IntervalMinutes; recover = [bool]$Recover; plan = $plan;
    expiresUtc = $expires.ToString('o'); status = if ($WhatIfPreference) { 'what-if' } else { 'registered' } }
