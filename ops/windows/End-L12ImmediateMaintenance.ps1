<#
.SYNOPSIS
解除正式服即时维护（end immediate maintenance），复用与正式部署相同的管理员会话令牌来源。

.DESCRIPTION
正式部署的凭据与“解除维护”是同一把钥匙：一个普通管理员会话令牌（64 位小写十六进制，
role=admin 即具备 AdminOperationsWrite）。本脚本把它固定成一条可复用命令，避免每次部署后
再人工拼登录与 API 调用。

凭据来源顺序（与 deploy-l12-production.ps1 一致）：
  env L12_DEPLOY_ADMIN_USERNAME / L12_DEPLOY_ADMIN_PASSWORD
  -> -CredentialFile（JSON：含 username+password 或已铸造的 token）
仓库内不得出现任何凭据；令牌从不回显。

行为：登录 -> 读运营配置版本 -> 已开放则直接返回 -> 否则 POST /api/admin/operations/server/maintenance/end
（带 Idempotency-Key 与 expectedVersion）-> 复核 /health 的 maintenance=false。

.NOTES
-DryRun 只读：登录、读版本、报告当前是否在维护，不发写请求。
#>
[CmdletBinding()]
param(
    [string]$LoginBaseUrl = "https://legion-12.com",
    [string]$CredentialFile = "D:\GPT\Legion12\artifacts\deploy-credentials.json",
    [string]$Reason = "解除维护",
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Fail {
    param([string]$Code, [string]$Message, [int]$ExitCode = 1)
    [Console]::Error.WriteLine("" + $Code + ": " + $Message)
    exit $ExitCode
}

function Get-CredentialRecord {
    $username = $env:L12_DEPLOY_ADMIN_USERNAME
    $password = $env:L12_DEPLOY_ADMIN_PASSWORD
    if (-not [string]::IsNullOrWhiteSpace($username) -and -not [string]::IsNullOrWhiteSpace($password)) {
        return [pscustomobject]@{ Username = $username.Trim(); Password = $password; Token = "" }
    }
    if (-not (Test-Path -LiteralPath $CredentialFile -PathType Leaf)) { return $null }
    $raw = Get-Content -LiteralPath $CredentialFile -Raw
    $record = $raw | ConvertFrom-Json
    $token = if ($record.PSObject.Properties['token']) { [string]$record.token } else { "" }
    if ($token -match '^[0-9a-f]{64}$') { return [pscustomobject]@{ Username = ""; Password = ""; Token = $token } }
    $user = if ($record.PSObject.Properties['username']) { [string]$record.username } else { "" }
    $pass = if ($record.PSObject.Properties['password']) { [string]$record.password } else { "" }
    if ([string]::IsNullOrWhiteSpace($user) -or [string]::IsNullOrWhiteSpace($pass)) { return $null }
    return [pscustomobject]@{ Username = $user; Password = $pass; Token = "" }
}

$credentials = Get-CredentialRecord
if ($null -eq $credentials) {
    Fail "L12_NO_DEPLOY_CREDENTIALS" "缺少管理员凭据：设置 L12_DEPLOY_ADMIN_USERNAME/L12_DEPLOY_ADMIN_PASSWORD，或提供 -CredentialFile（含 username+password 或 64 位 token）" 2
}

$token = $credentials.Token
if ([string]::IsNullOrWhiteSpace($token)) {
    $body = @{ username = $credentials.Username; password = $credentials.Password } | ConvertTo-Json -Compress
    try {
        $login = Invoke-RestMethod -Method Post -Uri "$LoginBaseUrl/api/auth/login" -ContentType "application/json" -Body $body -TimeoutSec 30
    }
    catch {
        Fail "L12_ADMIN_LOGIN_FAILED" "管理员登录失败：$($_.Exception.Message)" 3
    }
    $token = [string]$login.token
    if ($token -notmatch '^[0-9a-f]{64}$') { Fail "L12_ADMIN_TOKEN_INVALID" "登录未返回 64 位十六进制会话令牌" 3 }
}

$headers = @{ Authorization = "Bearer $token" }
try {
    $config = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/api/admin/operations/config" -Headers $headers -TimeoutSec 30
}
catch {
    Fail "L12_OPERATIONS_READ_FAILED" "读取运营配置失败：$($_.Exception.Message)" 4
}

$version = [long]$config.version
$enabled = $false
if ($config.config.PSObject.Properties['immediateMaintenance']) {
    $maintenance = $config.config.immediateMaintenance
    if ($null -ne $maintenance -and $maintenance.PSObject.Properties['enabled'] -and $null -ne $maintenance.enabled) {
        $enabled = [bool]$maintenance.enabled
    }
}
Write-Host "[L12 maintenance] 当前运营配置版本=$version，即时维护=$enabled"

# 两条维护开关互相独立：immediateMaintenance（即时维护）与 maintenance.enabled（计划维护窗口）。
# /health 的 maintenance 由 "Maintenance.Enabled || immediateActive" 决定，计划窗口过期不会自动关闭，
# 所以只看即时维护会误判"已开放"，正式服可能一直停在维护态（2026-12-11 真实发生过）。
$scheduledEnabled = $false
if ($config.config.PSObject.Properties['maintenance']) {
    $scheduled = $config.config.maintenance
    if ($null -ne $scheduled -and $scheduled.PSObject.Properties['enabled'] -and $null -ne $scheduled.enabled) {
        $scheduledEnabled = [bool]$scheduled.enabled
    }
}
Write-Host "[L12 maintenance] 即时维护=$enabled，计划维护 maintenance.enabled=$scheduledEnabled"

if (-not $enabled -and -not $scheduledEnabled) {
    Write-Host "[L12 maintenance] 服务已处于开放状态，无需解除。"
    exit 0
}

if (-not $enabled -and $scheduledEnabled) {
    Write-Host "[L12 maintenance] 仅计划维护处于开启状态：开发放（operations/server/start），不改窗口配置本身。"
    if ($DryRun) { Write-Host "[L12 maintenance] DryRun：不会发送写请求。"; exit 0 }
    $startKey = [guid]::NewGuid().ToString("N")
    $startBody = @{ expectedVersion = [long]$version; idempotencyKey = $startKey; reason = $Reason } | ConvertTo-Json -Compress
    $startHeaders = @{ Authorization = "Bearer $token"; "Idempotency-Key" = $startKey }
    try {
        $startResult = Invoke-RestMethod -Method Post -Uri "$LoginBaseUrl/api/admin/operations/server/start" -Headers $startHeaders -ContentType "application/json" -Body $startBody -TimeoutSec 30
    }
    catch {
        Fail "L12_SERVER_START_FAILED" "开发放请求失败：$($_.Exception.Message)" 5
    }
    if ($null -eq $startResult.applied -or -not $startResult.applied) {
        if ($null -eq $startResult.alreadyStarted -or -not $startResult.alreadyStarted) {
            Fail "L12_SERVER_START_REJECTED" "服务端未应用开发放（applied=false）" 5
        }
    }
    try {
        $health = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/health" -TimeoutSec 20
    }
    catch {
        Fail "L12_HEALTH_READ_FAILED" "健康接口读取失败：$($_.Exception.Message)" 6
    }
    if ([bool]$health.maintenance) { Fail "L12_MAINTENANCE_STILL_ON" "健康接口仍报告 maintenance=true" 6 }
    Write-Host "[L12 maintenance] 健康接口确认：status=$($health.status) maintenance=$($health.maintenance) serverVersion=$($health.serverVersion)"
    exit 0
}

if ($DryRun) {
    Write-Host "[L12 maintenance] DryRun：将解除维护（不会发送写请求）。"
    exit 0
}

$idempotencyKey = [guid]::NewGuid().ToString("N")
$endBody = @{ reason = $Reason; idempotencyKey = $idempotencyKey; expectedVersion = $version } | ConvertTo-Json -Compress
$writeHeaders = @{ Authorization = "Bearer $token"; "Idempotency-Key" = $idempotencyKey }
$endUri = "$LoginBaseUrl/api/admin/operations/server/maintenance/end"
try {
    $result = Invoke-RestMethod -Method Post -Uri $endUri -Headers $writeHeaders -ContentType "application/json" -Body $endBody -TimeoutSec 30
}
catch {
    Fail "L12_MAINTENANCE_END_FAILED" "解除维护请求失败：$($_.Exception.Message)" 5
}

if ($null -eq $result.applied -or -not $result.applied) {
    Fail "L12_MAINTENANCE_END_REJECTED" "服务端未应用解除维护（applied=false）" 5
}
$newVersion = $version + 1
if ($null -ne $result.current) { $newVersion = [long]$result.current.version }
Write-Host "[L12 maintenance] 已解除维护，运营配置版本 $version -> $newVersion"

try {
    $health = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/health" -TimeoutSec 20
}
catch {
    Fail "L12_HEALTH_READ_FAILED" "健康接口读取失败：$($_.Exception.Message)" 6
}
if ([bool]$health.maintenance) { Fail "L12_MAINTENANCE_STILL_ON" "健康接口仍报告 maintenance=true" 6 }
Write-Host "[L12 maintenance] 健康接口确认：status=$($health.status) maintenance=$($health.maintenance) serverVersion=$($health.serverVersion)"
exit 0
