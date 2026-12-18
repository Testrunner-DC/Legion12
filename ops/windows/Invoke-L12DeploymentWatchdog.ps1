#requires -Version 7.4
<#
.SYNOPSIS
  定时部署看门狗：维护已开启但部署未在宽限期内启动（或切换后未开放、服务不可达）时告警，
  并在整批授权（plan.recoverAuthorized=true 且 authorizationRef 非空）且现场可证时执行已授权的恢复方案。
.DESCRIPTION
  计划文件（每批一份 JSON）：
    {"schema":1,"base":"<40hex>","target":"<40hex>","maintenanceVersion":202,
     "plannedDeployUtc":"2026-12-18T05:30:00+08:00","graceMinutes":20,
     "expiresUtc":"2026-12-18T12:00:00+08:00","recoverAuthorized":false,
     "authorizationRef":"<用户整批授权/台账的引用，可空>"}
  安全边界：
    - 只处置本批维护：当前配置版本必须等于 plan.maintenanceVersion；不一致只告警（非本批维护）。
    - 超过 expiresUtc 的计划窗口后不再处置。
    - -Recover 只有在 plan.recoverAuthorized=true 且 authorizationRef 非空时才生效。
    - 部署锁被占用时不做任何处置；存在 deployment-blocked.txt 或无法确认部署锁时只告警、不自动处置。
    - 不切换版本、不删除数据、不改计划维护。
    - 服务不可达时，只有 systemd 单元确认为 inactive/failed 才 systemctl start，随后反复核 /health。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PlanPath,
    [string]$BaseUrl = 'https://legion-12.com',
    [string]$Server = 'root@legion-12.com',
    [string]$CredentialFile = 'D:\GPT\Legion12\artifacts\deploy-credentials.json',
    [string]$OutputDirectory = 'D:/GPT/Legion12/artifacts/deploy-watchdog',
    [switch]$Recover
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $PSScriptRoot 'L12GeneratedStorage.ps1')
. (Join-Path $PSScriptRoot 'L12DeployTarget.ps1')

$plan = Get-Content -LiteralPath $PlanPath -Raw -Encoding utf8 | ConvertFrom-Json
if ($plan.schema -ne 1 -or [string]$plan.base -cnotmatch '^[a-f0-9]{40}$' -or [string]$plan.target -cnotmatch '^[a-f0-9]{40}$' -or
    [string]::IsNullOrWhiteSpace([string]$plan.plannedDeployUtc) -or
    $null -eq $plan.PSObject.Properties['maintenanceVersion']) { throw '看门狗计划文件格式错误' }
$maintenanceVersion = [long]$plan.maintenanceVersion
if ($maintenanceVersion -lt 0) { throw '看门狗计划维护版本错误' }
$planned = [DateTimeOffset]$plan.plannedDeployUtc
$grace = if ($null -ne $plan.PSObject.Properties['graceMinutes'] -and $null -ne $plan.graceMinutes) { [int]$plan.graceMinutes } else { 20 }
if ($grace -lt 1 -or $grace -gt 120) { throw '看门狗计划宽限期只允许 1—120 分钟' }
$expires = $null
if ($null -ne $plan.PSObject.Properties['expiresUtc'] -and -not [string]::IsNullOrWhiteSpace([string]$plan.expiresUtc)) {
    $expires = [DateTimeOffset]$plan.expiresUtc
    if ($expires -le $planned) { throw '看门狗计划过期时间必须晚于计划部署时间' }
}
$authRef = if ($null -ne $plan.PSObject.Properties['authorizationRef']) { [string]$plan.authorizationRef } else { '' }
$authorized = ($Recover -and $plan.recoverAuthorized -eq $true -and -not [string]::IsNullOrWhiteSpace($authRef))

$now = [DateTimeOffset]::UtcNow
$dueUtc = $planned.ToUniversalTime().AddMinutes($grace)
if ($now -lt $dueUtc) {
    Write-Host "[L12 看门狗] 未到宽限期（$($dueUtc.ToString('o')) 之后才检查）。"
    return
}
if ($null -ne $expires -and $now -gt $expires.ToUniversalTime()) {
    Write-Host '[L12 看门狗] 计划窗口已结束（expiresUtc 已过），不再处置。'
    return
}

$out = Assert-L12GeneratedPath -Path $OutputDirectory -Purpose '部署看门狗回执'
$null = [IO.Directory]::CreateDirectory($out)
$stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssZ')
$receipt = [ordered]@{ schema = 1; atUtc = [DateTimeOffset]::UtcNow.ToString('o'); plan = $plan;
    recovered = $false; recoverRequested = [bool]$Recover; recoverAuthorized = $authorized }
function Save-WatchdogReceipt([string]$decision, $extra) {
    $receipt.decision = $decision
    if ($null -ne $extra) { $receipt | Add-Member -NotePropertyName detail -NotePropertyValue $extra -Force }
    $p = Join-Path $out "watchdog-$stamp.json"
    $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $p -Encoding utf8
    Write-Host "[L12 看门狗] $decision -> $p"
    return $p
}

$health = $null
try { $health = Invoke-RestMethod -Uri "$BaseUrl/health" -TimeoutSec 15 } catch { $health = $null }
$serviceVersion = if ($health) { [string]$health.serverVersion } else { '' }
$healthHasFlag = ($null -ne $health -and $null -ne $health.PSObject.Properties['maintenance'])
$healthMaintenance = ($healthHasFlag -and $health.maintenance -eq $true)
$receipt | Add-Member -NotePropertyName health -NotePropertyValue ([ordered]@{
    reachable = ($null -ne $health); serverVersion = $serviceVersion;
    status = $(if ($health) { [string]$health.status } else { '' }); maintenance = $(if ($health) { $health.maintenance } else { $null }) }) -Force

if ($null -ne $health -and $healthHasFlag -and -not $healthMaintenance) {
    Write-Host '[L12 看门狗] /health 显示未在维护，无需处置。'
    return
}
if ($null -ne $health -and $serviceVersion -notin @([string]$plan.base, [string]$plan.target)) {
    $null = Save-WatchdogReceipt 'unexpected-version' @{ note = '正式服版本不在本批 base/target 范围；只告警，不处置'; serverVersion = $serviceVersion }
    exit 2
}

$sshOptions = @(Resolve-L12SshOptions -RepositoryRoot $repo -RemoteServer $Server)
$lockText = @(& ssh @sshOptions $Server 'flock -n /run/lock/legion12-deploy.lock true; echo lock=$?; if [ -e /opt/legion12-deployment/deployment-blocked.txt ]; then echo blocked=1; else echo blocked=0; fi')
if ($LASTEXITCODE -ne 0 -or @($lockText | Where-Object { $_ -match '^lock=' }).Count -ne 1) {
    $null = Save-WatchdogReceipt 'ssh-unavailable' @{ note = '无法确认部署锁；只告警，不处置' }
    exit 2
}
$lockFree = ($lockText -contains 'lock=0')
$blocked = ($lockText -contains 'blocked=1')
$receipt | Add-Member -NotePropertyName lockFree -NotePropertyValue $lockFree -Force
$receipt | Add-Member -NotePropertyName blocked -NotePropertyValue $blocked -Force
if (-not $lockFree) { Write-Host '[L12 看门狗] 部署锁被占用（部署进行中），不处置。'; return }
if ($blocked) {
    $null = Save-WatchdogReceipt 'deployment-blocked' @{ note = '存在 deployment-blocked.txt；需人工对账，不自动处置' }
    exit 2
}

if ($null -eq $health) {
    # 服务不可达时不依赖管理员 API（/health 已不可用），只做「确认已停止后拉起」这一种恢复。
    Write-Host '[L12 看门狗] 告警：正式服 /health 不可达。'
    if ($authorized) {
        $unitState = @(& ssh @sshOptions $Server 'systemctl show --property ActiveState --value legion12-test.service')
        if ($LASTEXITCODE -ne 0 -or $unitState.Count -lt 1) {
            $null = Save-WatchdogReceipt 'service-state-unavailable' @{ note = '无法确认 systemd 单元状态；不处置' }
            exit 2
        }
        $activeState = ([string]$unitState[0]).Trim()
        $receipt | Add-Member -NotePropertyName activeState -NotePropertyValue $activeState -Force
        if ($activeState -notin @('inactive', 'failed')) {
            $null = Save-WatchdogReceipt 'service-not-stopped' @{ note = "systemd 单元状态为 $activeState，不是已停止；不自动拉起，须人工核对" }
            exit 2
        }
        $null = & ssh @sshOptions $Server 'systemctl start legion12-test.service'
        $ok = $false
        for ($i = 0; $i -lt 30; $i++) {
            try {
                $h = Invoke-RestMethod -Uri "$BaseUrl/health" -TimeoutSec 10
                if ($h.status -eq 'ok' -and [string]$h.serverVersion -in @([string]$plan.base, [string]$plan.target)) { $ok = $true; break }
            } catch { }
            Start-Sleep -Seconds 2
        }
        if ($ok) {
            $receipt.recovered = $true
            $null = Save-WatchdogReceipt 'service-restarted' @{ note = '已 systemctl start 并读回健康；未切换版本' }
            return
        }
        $null = Save-WatchdogReceipt 'service-restart-unconfirmed' @{ note = '已尝试 systemctl start，未读到健康；立即人工核对' }
        exit 2
    }
    $null = Save-WatchdogReceipt 'service-unreachable' @{ note = '只告警（未授权恢复）' }
    exit 2
}

# /health 可达：以当前服务版本作 ExpectedCommit 读维护状态（切换后也能读）。
$state = $null
try {
    $state = & (Join-Path $PSScriptRoot 'End-L12ImmediateMaintenance.ps1') -ReleaseAction Read -ExpectedCommit $serviceVersion -LoginBaseUrl $BaseUrl -CredentialFile $CredentialFile
    if ($LASTEXITCODE -ne 0 -or $null -eq $state) { $state = $null }
} catch { $state = $null }
if ($null -eq $state) {
    $null = Save-WatchdogReceipt 'state-unavailable' @{ note = '无法读取维护配置（凭据或网络）；只告警，不处置' }
    exit 2
}
$receipt | Add-Member -NotePropertyName state -NotePropertyValue $state -Force
if (-not $state.immediate) { Write-Host '[L12 看门狗] 即时维护未开启，无需处置。'; return }

# 只处置本批维护：配置版本必须与计划绑定的版本完全一致。
if ([long]$state.version -ne $maintenanceVersion) {
    $null = Save-WatchdogReceipt 'maintenance-owner-mismatch' @{ note = '当前配置版本与计划维护版本不一致，非本批维护；只告警，不处置';
        expectedVersion = $maintenanceVersion; actualVersion = [long]$state.version }
    exit 2
}

$decision = if ($serviceVersion -ceq [string]$plan.target) { 'switched-not-opened' } else { 'deploy-not-started' }
Write-Host "[L12 看门狗] 告警：$decision（服务版本 $serviceVersion，维护版本 $maintenanceVersion，部署锁空闲）。"
if ($authorized) {
    $commit = if ($decision -eq 'switched-not-opened') { [string]$plan.target } else { [string]$plan.base }
    $reason = if ($decision -eq 'switched-not-opened') { '定时部署已切换但未开放，按整批授权恢复开放' } else { '定时部署未在宽限期启动，按整批授权恢复原版本开放' }
    $opened = & (Join-Path $PSScriptRoot 'End-L12ImmediateMaintenance.ps1') -ReleaseAction Finish -ExpectedCommit $commit -ExpectedConfigVersion $maintenanceVersion -Reason $reason -LoginBaseUrl $BaseUrl -CredentialFile $CredentialFile
    if ($LASTEXITCODE -ne 0 -or $null -eq $opened -or $opened.immediate -or $opened.scheduled -or $opened.blocked -or $opened.health -cne 'ok') {
        $null = Save-WatchdogReceipt "$decision-recovery-failed" @{ note = 'Finish 未取得开放回执，须按 Resume 流程核对现场' }
        exit 2
    }
    $receipt.recovered = $true
    $receipt | Add-Member -NotePropertyName reopened -NotePropertyValue $opened -Force
    $null = Save-WatchdogReceipt "$decision-recovered" @{ note = '已按整批授权结束本次维护并读回开放' }
    return
}
$null = Save-WatchdogReceipt $decision @{ note = '未获 recoverAuthorized+authorizationRef 授权或未传 -Recover；只告警' }
exit 2
