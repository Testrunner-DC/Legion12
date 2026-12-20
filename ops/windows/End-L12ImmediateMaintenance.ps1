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

先读取两项独立维护开关，按版本依次解除已启用的即时和计划维护。
即使无需变更，也回读运营配置、健康状态与公开准入策略。

.NOTES
-DryRun 只读：登录、读版本、报告当前是否在维护，不发写请求。
#>
[CmdletBinding()]
param(
    [string]$LoginBaseUrl = "https://legion-12.com",
    [string]$CredentialFile = "D:\GPT\Legion12\artifacts\deploy-credentials.json",
    [string]$Reason = "解除维护",
    [ValidateSet('Manual','Read','Begin','Finish')][string]$ReleaseAction = 'Manual',
    [string]$ExpectedCommit = '',
    [long]$ExpectedConfigVersion = -1,
    [scriptblock]$BeforeWatchdogFinish,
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

if ($ReleaseAction -ne 'Manual' -and ($DryRun -or $LoginBaseUrl -cne 'https://legion-12.com' -or $ExpectedCommit -cnotmatch '^[a-f0-9]{40}$')) {
    Fail 'L12_RELEASE_TARGET' '发布维护要求正式服目标与完整提交' 2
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
try {
    $config = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/api/admin/operations/config" -Headers $headers -TimeoutSec 30
}
catch {
    Fail "L12_OPERATIONS_READ_FAILED" "读取运营配置失败：$($_.Exception.Message)" 4
}

$version = [long]$config.version
# L12OperationsConfigView 把即时维护放在顶层；计划维护属于 Config。
function Get-L12MaintenanceFlags($View) {
    if (-not $View.PSObject.Properties['immediateMaintenance'] -or
        -not $View.PSObject.Properties['config'] -or $null -eq $View.config -or
        -not $View.config.PSObject.Properties['maintenance']) {
        Fail "L12_MAINTENANCE_SHAPE_INVALID" "缺少维护配置" 4
    }
    $immediate = $View.immediateMaintenance
    $scheduled = $View.config.maintenance
    if ($null -eq $immediate -or -not $immediate.PSObject.Properties['enabled'] -or $immediate.enabled -isnot [bool] -or
        $null -eq $scheduled -or -not $scheduled.PSObject.Properties['enabled'] -or $scheduled.enabled -isnot [bool]) {
        Fail "L12_MAINTENANCE_SHAPE_INVALID" "运营配置缺少有效的即时或计划维护开关" 4
    }
    [pscustomobject]@{ Immediate = $immediate.enabled; Scheduled = $scheduled.enabled }
}

function Assert-L12ServerOpen {
    $latest = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/api/admin/operations/config" -Headers $headers -TimeoutSec 30
    $flags = Get-L12MaintenanceFlags $latest
    $health = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/health" -TimeoutSec 20
    $effective = (Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/api/operations/effective-policy" -TimeoutSec 20).maintenance
    foreach ($value in @($flags.Immediate, $flags.Scheduled, $health.maintenance,
            $effective.enabled, $effective.active, $effective.immediateActive, $effective.entryBlocked)) {
        if ($value -isnot [bool] -or $value) {
            Fail "L12_MAINTENANCE_STILL_ON" "后台配置、健康接口或公开准入策略尚未确认开放" 6
        }
    }
    if ($health.status -ne 'ok') { Fail "L12_HEALTH_NOT_READY" "健康接口尚未就绪" 6 }
    Write-Host "[L12 maintenance] version=$($latest.version) immediate=$($flags.Immediate) scheduled=$($flags.Scheduled) status=$($health.status) maintenance=$($health.maintenance) entryBlocked=$($effective.entryBlocked) serverVersion=$($health.serverVersion)"
}

$flags = Get-L12MaintenanceFlags $config
$enabled = $flags.Immediate
$scheduledEnabled = $flags.Scheduled
Write-Host "[L12 maintenance] version=$version immediate=$enabled scheduled=$scheduledEnabled"
if ($DryRun -and ($enabled -or $scheduledEnabled)) {
    Write-Host "[L12 maintenance] DryRun：将解除上述已启用的维护开关。"
    exit 0
}

function Invoke-L12MaintenanceChange([string]$Route, [long]$ExpectedVersion) {
    $key = [guid]::NewGuid().ToString("N")
    $request = @{ reason = $Reason; idempotencyKey = $key; expectedVersion = $ExpectedVersion }
    if ($Route -eq 'maintenance') { $request.expectedDurationHours = 1 }
    $payload = $request | ConvertTo-Json -Compress
    $writeHeaders = @{ Authorization = "Bearer $token"; "Idempotency-Key" = $key }
    try {
        $response = Invoke-RestMethod -Method Post -Uri "$LoginBaseUrl/api/admin/operations/server/$Route" -Headers $writeHeaders -ContentType "application/json" -Body $payload -TimeoutSec 30
    }
    catch {
        Fail "L12_MAINTENANCE_CHANGE_FAILED" "维护变更失败，需复核运营配置后再试" 5
    }
    if ($response.applied -isnot [bool] -or -not $response.applied -or
        [long]$response.current.version -ne ($ExpectedVersion + 1)) {
        Fail "L12_MAINTENANCE_CHANGE_REJECTED" "变更未应用或返回版本异常" 5
    }
    Write-Host "[L12 maintenance] $Route $ExpectedVersion -> $($response.current.version)"
    return $response.current
}

# The release path does not own scheduled maintenance. Never change it.
function Get-L12ReleaseState($View) {
    $switches = Get-L12MaintenanceFlags $View
    $enabled = $switches.Immediate
    $scheduledEnabled = $switches.Scheduled
    $health = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/health" -TimeoutSec 20
    $drain = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/api/admin/deployment-drain/status" -Headers $headers -TimeoutSec 20
    $activity = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/api/admin/runtime/status" -Headers $headers -TimeoutSec 20
    $policy = (Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/api/operations/effective-policy" -TimeoutSec 20).maintenance
    $status = if ($enabled) { 'maintenance' } else { 'ok' }
    if ($scheduledEnabled -or $health.status -cne $status -or $health.serverVersion -cne $ExpectedCommit -or
        $drain.activeCommit -cne $ExpectedCommit -or $drain.phase -cne 'open' -or $null -ne $drain.owner -or
        $drain.fenceUnknown -isnot [bool] -or $drain.fenceUnknown -or $drain.stopConsumed -isnot [bool] -or $drain.stopConsumed -or
        $null -eq $activity.activeGameCount -or $null -eq $activity.roomCount) {
        Fail 'L12_RELEASE_STATE' '当前版本、维护、活动或排空状态不符，拒绝变更' 6
    }
    foreach ($flag in @($health.maintenance,$policy.active,$policy.entryBlocked,$policy.immediateActive,$policy.enabled)) {
        if ($flag -isnot [bool] -or $flag -ne $enabled) { Fail 'L12_RELEASE_POLICY' '维护与准入状态不一致' 6 }
    }
    $started = $null
    if ($enabled -and $View.immediateMaintenance.PSObject.Properties['startedAt'] -and $View.immediateMaintenance.startedAt) {
        # Telemetry only. An estimated duration is never proof of ownership.
        try { $started = ([DateTimeOffset]$View.immediateMaintenance.startedAt).ToUniversalTime().ToString('o') }
        catch { Write-Warning '无法解析维护开始时间，统计仅记录观察时间' }
    }
    [pscustomobject]@{version=[long]$View.version;immediate=$enabled;scheduled=$scheduledEnabled;health=$health.status;
        blocked=$policy.entryBlocked;commit=$ExpectedCommit;rooms=$activity.roomCount;games=$activity.activeGameCount;
        maintenanceStartedAt=$started}
}

if ($ReleaseAction -ne 'Manual') {
    $observed = Get-L12ReleaseState $config
    if ($ReleaseAction -eq 'Read') {
        $observed
        exit 0
    }
    if ($version -ne $ExpectedConfigVersion -or $enabled -ne ($ReleaseAction -eq 'Finish')) {
        Fail 'L12_RELEASE_CHANGED' '配置已变更或本次操作不拥有该维护' 6
    }
    if ($ReleaseAction -eq 'Begin') {
        if ($observed.games -ne 0) { Fail 'L12_RELEASE_BUSY' '仍有已开局对战，请等待空闲窗口' 6 }
        $state = Invoke-L12MaintenanceChange 'maintenance' $version
        $newFlags = Get-L12MaintenanceFlags $state
        if (!$newFlags.Immediate -or $newFlags.Scheduled) { Fail 'L12_RELEASE_HOLD' '维护变更回执异常' 6 }
        exit 0
    }
}

if ($enabled) {
    if ($BeforeWatchdogFinish) {
        if ($ReleaseAction -ne 'Finish') {throw 'Watchdog requires Finish'}
        & $BeforeWatchdogFinish $observed
    }
    $current = Invoke-L12MaintenanceChange 'maintenance/end' $version
    $after = Get-L12MaintenanceFlags $current
    if ($after.Immediate -or $after.Scheduled -ne $scheduledEnabled) {
        Fail "L12_MAINTENANCE_CHANGED" "即时维护解除后的状态与原计划不一致" 6
    }
    $version = [long]$current.version
}
if ($ReleaseAction -eq 'Finish') {
    # Independent GETs after the write. Never use the POST response as evidence of admission.
    $latest = Invoke-RestMethod -Method Get -Uri "$LoginBaseUrl/api/admin/operations/config" -Headers $headers -TimeoutSec 30
    $opened = Get-L12ReleaseState $latest
    if ($opened.version -ne $version -or $opened.immediate -or $opened.scheduled -or $opened.blocked -or $opened.health -cne 'ok') {
        Fail 'L12_RELEASE_NOT_OPEN' '解除后的配置版本或准入核验异常' 6
    }
    $opened
    exit 0
}
if ($scheduledEnabled) {
    $null = Invoke-L12MaintenanceChange 'start' $version
}
Assert-L12ServerOpen
exit 0

} finally {
    if ($ReleaseAction -ne 'Manual' -and [string]::IsNullOrWhiteSpace($credentials.Token)) {
        try { $null=Invoke-RestMethod -Method Delete -Uri "$LoginBaseUrl/api/auth/sessions/current" -Headers $headers -TimeoutSec 15 }
        catch { Write-Warning '本次运维登录退出未确认，请核对会话' }
    }
}
