#requires -Version 7.4
<#
.SYNOPSIS
  定时部署看门狗：维护已开启但部署未在宽限期内启动（或切换后未开放、服务不可达）时告警，
  并在整批授权（plan.recoverAuthorized=true）且现场可证时执行已授权的恢复方案。
.DESCRIPTION
  计划文件（每批一份 JSON）：
    {"schema":1,"base":"<40hex>","target":"<40hex>","maintenanceVersion":202,
     "plannedDeployUtc":"2026-12-18T05:30:00+08:00","graceMinutes":20,"recoverAuthorized":false}
  安全边界：不切换版本、不删除数据、不改计划维护。部署锁被占用时不做任何处置；
  存在 deployment-blocked.txt 或无法确认部署锁时只告警、不自动处置。
  -Recover 仅在计划 recoverAuthorized=true 时生效：
    - 旧版本健康且即时维护仍开着（部署从未启动）→ Finish（结束本次维护，恢复原版本开放）；
    - 已经切到目标版本且维护仍开着（切换后未开放）→ Finish（结束本次维护并复核开放）；
    - 服务不可达 → systemctl start 后反复核 /health（绝不切换版本）。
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
    [string]::IsNullOrWhiteSpace([string]$plan.plannedDeployUtc)) { throw '看门狗计划文件格式错误' }
$planned = [DateTimeOffset]$plan.plannedDeployUtc
$grace = if ($null -ne $plan.graceMinutes) { [int]$plan.graceMinutes } else { 20 }
$dueUtc = $planned.ToUniversalTime().AddMinutes($grace)
if ([DateTimeOffset]::UtcNow -lt $dueUtc) {
    Write-Host "[L12 看门狗] 未到宽限期（$($dueUtc.ToString('o')) 之后才检查）。"
    return
}

$out = Assert-L12GeneratedPath -Path $OutputDirectory -Purpose '部署看门狗回执'
$null = [IO.Directory]::CreateDirectory($out)
$stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssZ')
$receipt = [ordered]@{ schema = 1; atUtc = [DateTimeOffset]::UtcNow.ToString('o'); plan = $plan;
    decisions = @(); recovered = $false; recoverRequested = [bool]$Recover }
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
$receipt | Add-Member -NotePropertyName health -NotePropertyValue ([ordered]@{
    reachable = ($null -ne $health); serverVersion = $(if ($health) { [string]$health.serverVersion } else { '' });
    status = $(if ($health) { [string]$health.status } else { '' }); maintenance = $(if ($health) { $health.maintenance } else { $null }) }) -Force

$state = $null
try {
    $state = & (Join-Path $PSScriptRoot 'End-L12ImmediateMaintenance.ps1') -ReleaseAction Read -ExpectedCommit ([string]$plan.base) -LoginBaseUrl $BaseUrl -CredentialFile $CredentialFile
    if ($LASTEXITCODE -ne 0 -or $null -eq $state) { $state = $null }
} catch { $state = $null }
if ($null -eq $state) {
    $null = Save-WatchdogReceipt 'state-unavailable' @{ note = '无法读取维护配置（凭据或网络）；只告警，不处置' }
    exit 2
}
$receipt | Add-Member -NotePropertyName state -NotePropertyValue $state -Force
if (-not $state.immediate) { Write-Host '[L12 看门狗] 即时维护未开启，无需处置。'; return }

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

$serviceVersion = if ($health) { [string]$health.serverVersion } else { '' }
$decision = ''
if ($null -eq $health -or $serviceVersion -notin @([string]$plan.base, [string]$plan.target)) { $decision = 'service-unreachable' }
elseif ($serviceVersion -ceq [string]$plan.target) { $decision = 'switched-not-opened' }
else { $decision = 'deploy-not-started' }

$authorized = ($Recover -and $plan.recoverAuthorized -eq $true)
if ($decision -eq 'deploy-not-started' -or $decision -eq 'switched-not-opened') {
    Write-Host "[L12 看门狗] 告警：$decision（服务版本 $serviceVersion，维护仍开启，部署锁空闲）。"
    if ($authorized) {
        $commit = if ($decision -eq 'switched-not-opened') { [string]$plan.target } else { [string]$plan.base }
        $reason = if ($decision -eq 'switched-not-opened') { '定时部署已切换但未开放，按整批授权恢复开放' } else { '定时部署未在宽限期启动，按整批授权恢复原版本开放' }
        $opened = & (Join-Path $PSScriptRoot 'End-L12ImmediateMaintenance.ps1') -ReleaseAction Finish -ExpectedCommit $commit -ExpectedConfigVersion ([long]$state.version) -Reason $reason -LoginBaseUrl $BaseUrl -CredentialFile $CredentialFile
        if ($LASTEXITCODE -ne 0 -or $null -eq $opened -or $opened.immediate -or $opened.scheduled -or $opened.blocked -or $opened.health -cne 'ok') {
            $null = Save-WatchdogReceipt "$decision-recovery-failed" @{ note = 'Finish 未取得开放回执，须按 Resume 流程核对现场' }
            exit 2
        }
        $receipt.recovered = $true
        $receipt | Add-Member -NotePropertyName reopened -NotePropertyValue $opened -Force
        $null = Save-WatchdogReceipt "$decision-recovered" @{ note = '已按整批授权结束本次维护并读回开放' }
        return
    }
    $null = Save-WatchdogReceipt $decision @{ note = '未获 recoverAuthorized 授权或未传 -Recover；只告警' }
    exit 2
}

if ($decision -eq 'service-unreachable') {
    Write-Host "[L12 看门狗] 告警：正式服 /health 不可达或版本不在本批范围内。"
    if ($authorized) {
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
