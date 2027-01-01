[CmdletBinding()]
param(
    [string]$Server = "root@legion-12.com",
    [string]$KnownHostsFile = "",
    [string]$IdentityFile = "",
    [string]$ArtifactManifest = "",
    [string]$CacheRoot = "",
    # Optional per-batch cutoff. Applies again at each native operation,
    # including actual upload and cutover after lengthy local preflight.
    [Nullable[DateTimeOffset]]$DeploymentDeadline = $null,
    [Security.SecureString]$DeploymentControlSessionToken = $null,
    [switch]$AllowActivityDuringDrain,
    # 部署后按「保留最新两组」轮转 runtime 快照（会删除更旧的完整组）。
    # 明确授权后才可启用；默认只统计不删除。
    [switch]$PruneRuntimeBackups,
    # 仅配合 -DryRun：允许对已提交但尚未推送到 origin/main 的本地候选做干运行校验。
    # 正式切换仍强制 HEAD == origin/main。
    [switch]$LocalCandidate,
    [switch]$PreparedRelease,
    [ValidateSet('default','fast','parallel')][string]$SnapshotCodec = 'default',
    [ValidateSet("/opt", "/www/legion12")]
    [string]$ServerArtifactRoot = "/opt",
    [switch]$DryRun,
    [switch]$Rollback,
    # 兼容旧调用；隔离工作树现在会自动通过 HEAD == origin/main 的强校验，
    # 不再需要调用者手动追加此参数。
    [switch]$AllowVerifiedWorktree,
    [switch]$ForceVerification
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

if ($Rollback -and $PreparedRelease) { throw "回退不允许使用预热候选包" }
if ($LocalCandidate -and -not $DryRun) { throw "-LocalCandidate 仅用于本地预演（-DryRun）；正式切换仍要求候选已推送到 origin/main。" }
if ($DryRun -and $Rollback) { throw "DryRun 与 Rollback 不能同时启用。" }
if (-not $DryRun -and $null -eq $DeploymentControlSessionToken) {
    throw "正式 deploy/rollback 必须提供仅经标准输入传输的 DeploymentControlSessionToken。"
}
if ($null -eq $DeploymentDeadline) {
    $DeploymentDeadline = [DateTimeOffset]::UtcNow.AddMinutes(30)
}
elseif ($DeploymentDeadline -le [DateTimeOffset]::UtcNow) {
    throw "本批发布截止时间已到。"
}
$deploymentDeadlineUtc = [DateTimeOffset]$DeploymentDeadline

function Invoke-External {
    param(
        [Parameter(Mandatory = $true, Position = 0)][string]$Executable,
        [switch]$NoRetry,
        [Security.SecureString]$SecureStandardInput = $null,
        [Parameter(ValueFromRemainingArguments = $true)][string[]]$Arguments
    )
    if ($null -ne $SecureStandardInput -and -not $NoRetry) {
        throw "带安全标准输入的远端事务必须显式禁用自动重试。"
    }
    $maxAttempts = if ($Executable -in @("ssh", "scp")) { 3 } else { 1 }
    # A transport failure after cutover is ambiguous: the server may already
    # have switched and started the new service. Inspect its receipt and live
    # state instead of invoking the mutating transaction a second time.
    if ($NoRetry) { $maxAttempts = 1 }
    for ($attempt = 1; $attempt -le $maxAttempts; $attempt++) {
        if ($null -ne $DeploymentDeadline -and [DateTimeOffset]::UtcNow -ge $DeploymentDeadline) {
            throw "本批发布截止时间已到；停止执行后续命令，不开始上传或正式切换。"
        }
        if ($null -eq $SecureStandardInput) {
            & $Executable @Arguments
            $exitCode = $LASTEXITCODE
        }
        else {
            $bstr = [IntPtr]::Zero
            $plain = $null
            try {
                $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SecureStandardInput)
                $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
                if ($plain -notmatch '^[0-9a-f]{64}$') { throw "部署排空会话格式无效。" }
                ($plain + "`n") | & $Executable @Arguments
                $exitCode = $LASTEXITCODE
            }
            finally {
                $plain = $null
                if ($bstr -ne [IntPtr]::Zero) {
                    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
                }
            }
        }
        if ($exitCode -eq 0) { return }
        if ($exitCode -ne 255 -or $attempt -eq $maxAttempts) {
            throw "命令执行失败（退出码 $exitCode）：$Executable $($Arguments -join ' ')"
        }
        $delay = 5 * $attempt
        Write-Host "[L12 部署] SSH 连接暂时不可用，${delay} 秒后重试（$attempt/$maxAttempts）..."
        Start-Sleep -Seconds $delay
    }
}

function Require-Command {
    param([Parameter(Mandatory = $true)][string]$Name)
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) { throw "缺少命令：$Name" }
}

function Test-ExactJsonInteger {
    param(
        [AllowNull()][object]$Value,
        [Parameter(Mandatory = $true)][long]$Expected
    )
    return (($Value -is [int32] -or $Value -is [int64]) -and [long]$Value -eq $Expected)
}

function Test-DeploymentManifestContract {
    param([Parameter(Mandatory = $true)][object]$Manifest)
    return ((Test-ExactJsonInteger -Value $Manifest.schema -Expected 3) -and
        (Test-ExactJsonInteger -Value $Manifest.deploymentDrainProtocol -Expected 1) -and
        $Manifest.requiresExternalStopPermit -is [bool] -and $Manifest.requiresExternalStopPermit -and
        [string]$Manifest.runtimeDataCompatibility -ceq 'l12-runtime-v1' -and
        [string]$Manifest.runtimeSourceCompatibility -match '^[a-f0-9]{64}$')
}

function Read-RemoteActiveRuntimeSourceCompatibility {
    param(
        [Parameter(Mandatory = $true)][string[]]$SshOptions,
        [Parameter(Mandatory = $true)][string]$Destination,
        [Parameter(Mandatory = $true)][string]$ExpectedCommit
    )
    $probe = "marker='/opt/legion12-test/.deployment-drain-capability.json'; test -f `$marker && test ! -L `$marker && cat -- `$marker"
    $output = @()
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        if ([DateTimeOffset]::UtcNow -ge $deploymentDeadlineUtc) {
            throw "本批发布截止时间已到；拒绝读取当前活动包 runtime 兼容证明。"
        }
        $output = @(& ssh @SshOptions $Destination $probe 2>$null)
        $exitCode = $LASTEXITCODE
        if ($exitCode -eq 0) { break }
        if ($exitCode -ne 255 -or $attempt -eq 3) {
            throw "当前活动包缺少可验证的 runtime 兼容能力标记；拒绝 rollback。"
        }
        Start-Sleep -Seconds (5 * $attempt)
    }
    try { $capability = ($output -join "`n") | ConvertFrom-Json }
    catch { throw "当前活动包的 runtime 兼容能力标记不是有效 JSON；拒绝 rollback。" }
    $actualKeys = @($capability.PSObject.Properties.Name | Sort-Object)
    $expectedKeys = @('commit', 'protocolVersion', 'requiresExternalStopPermit', 'runtimeDataCompatibility',
        'runtimeSourceCompatibility', 'schema')
    if (@(Compare-Object $actualKeys $expectedKeys).Count -ne 0 -or
        -not (Test-ExactJsonInteger -Value $capability.schema -Expected 1) -or
        -not (Test-ExactJsonInteger -Value $capability.protocolVersion -Expected 1) -or
        $capability.requiresExternalStopPermit -isnot [bool] -or -not $capability.requiresExternalStopPermit -or
        [string]$capability.runtimeDataCompatibility -cne 'l12-runtime-v1' -or
        [string]$capability.commit -cne $ExpectedCommit -or
        [string]$capability.runtimeSourceCompatibility -notmatch '^[a-f0-9]{64}$') {
        throw "当前活动包的 runtime 兼容能力标记与正式提交不匹配；拒绝 rollback。"
    }
    return [string]$capability.runtimeSourceCompatibility
}

function Invoke-GitFetchWithRetry {
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        & git fetch --prune origin main
        if ($LASTEXITCODE -eq 0) { return }
        if ($attempt -eq 3) { throw "GitHub main 连续 3 次同步失败" }
        $delay = 3 * $attempt
        Write-Host "[L12 部署] GitHub 连接失败，${delay} 秒后重试（$attempt/3）..."
        Start-Sleep -Seconds $delay
    }
}

function Resolve-L12ProductionBaseCommit {
    $health = $null
    $lastError = $null
    for ($attempt = 1; $attempt -le 5; $attempt++) {
        try {
            $health = Invoke-RestMethod -Uri "https://legion-12.com/health" -Method Get -TimeoutSec 15
            break
        }
        catch {
            $lastError = $_.Exception.Message
            if ($attempt -lt 5) { Start-Sleep -Seconds (2 * $attempt) }
        }
    }
    if ($null -eq $health) {
        throw "无法读取当前正式服版本，不能确定玩家更新日志区间：$lastError"
    }
    $baseCommit = [string]$health.serverVersion
    if ($baseCommit -notmatch '^[0-9a-f]{40}$') {
        throw "正式服 /health 未返回完整 serverVersion，拒绝靠人工回忆生成更新日志。"
    }
    return $baseCommit.ToLowerInvariant()
}

function Test-L12AcceptedApplicationBinding {
    param(
        [Parameter(Mandatory)][string]$RepositoryRoot,
        [Parameter(Mandatory)][AllowEmptyString()][string]$ApplicationCommit,
        [Parameter(Mandatory)][AllowEmptyString()][string]$ToolCommit
    )
    if ($ApplicationCommit -cnotmatch '^[0-9a-f]{40}$' -or
        $ToolCommit -cnotmatch '^[0-9a-f]{40}$') { return $false }
    & git -C $RepositoryRoot merge-base --is-ancestor $ApplicationCommit $ToolCommit 2>$null
    if ($LASTEXITCODE -ne 0) { return $false }
    if ($ApplicationCommit -ceq $ToolCommit) { return $true }
    # The artifact keeps its original application identity and full Release proof.
    # Only these named records, QA sources and this locally tested wrapper may
    # differ. No application, server-side tool, schema, config, ledger or asset
    # can be silently deployed from an older tree. HEAD still equals origin/main.
    $nonPayloadPaths = @(
        'docs/HANDOFF.md', 'docs/TASK-LEDGER.md', 'docs/BUGFIX-REGISTRY.md',
        'docs/NEW-PLAYER-TUTORIAL-IMPLEMENTATION.md',
        'ops/windows/deploy-l12.ps1', 'ops/server/deploy-l12-release.sh', 'scripts/test-l12-deploy-behavior.ps1'
    )
    $namedQaPaths = @(
        'opcgpro-vue/scripts/qa-tutorial-candidate-images-20261023.mjs',
        'opcgpro-vue/scripts/test-testrun-pressure-current.mjs',
        'opcgpro-vue/scripts/test-tutorial-deployed.mjs',
        'opcgpro-vue/scripts/test-tutorial-ui.mjs',
        'opcgpro-vue/scripts/test-tutorial-wire-observer.mjs',
        'opcgpro-vue/scripts/testrun-pressure-finalizer.mjs',
        'opcgpro-vue/scripts/tutorial-wire-observer.mjs',
        'ops/qa/restore-startup-drill.mjs', 'ops/qa/restore-startup-drill.py',
        'ops/qa/revalidate-pressure-clock-origin-3a376f17.mjs',
        'ops/qa/test-restore-startup-drill.py', 'ops/qa/toolchain-sources.json'
    )
    $changes = @(& git -C $RepositoryRoot diff --name-status --no-renames --no-ext-diff `
        $ApplicationCommit $ToolCommit -- 2>$null)
    if ($LASTEXITCODE -ne 0) { return $false }
    foreach ($change in $changes) {
        $fields = $change -split "`t"
        if ($fields.Count -ne 2) { return $false }
        if ($fields[0] -ceq 'M' -and $fields[1] -cin $nonPayloadPaths) { continue }
        if ($fields[0] -cin @('A','M') -and $fields[1] -cin $namedQaPaths) { continue }
        if ($fields[0] -ceq 'M' -and $fields[1] -ceq 'opcgpro-vue/package.json') {
            # One exact extra regression in an existing QA chain only. Every
            # dependency, build command, other script and package field is equal.
            try {
                $acceptedPackage = ((& git -C $RepositoryRoot show "${ApplicationCommit}:opcgpro-vue/package.json") -join "`n") | ConvertFrom-Json
                if ($LASTEXITCODE -ne 0) { return $false }
                $toolPackage = ((& git -C $RepositoryRoot show "${ToolCommit}:opcgpro-vue/package.json") -join "`n") | ConvertFrom-Json
                if ($LASTEXITCODE -ne 0) { return $false }
                $oldChain = [string]$acceptedPackage.scripts.'check:performance-architecture'
                $anchor = ' && node scripts/test-testrun-observation-policy.mjs'
                if ($oldChain.Split([string]$anchor).Count -ne 2 -or
                    [string]$toolPackage.scripts.'check:performance-architecture' -cne
                    $oldChain.Replace($anchor, ' && node scripts/test-tutorial-wire-observer.mjs' + $anchor)) { return $false }
                $toolPackage.scripts.'check:performance-architecture' = $oldChain
                if (($acceptedPackage | ConvertTo-Json -Depth 40 -Compress) -cne
                    ($toolPackage | ConvertTo-Json -Depth 40 -Compress)) { return $false }
            }
            catch { return $false }
            continue
        }
        return $false
    }
    return $true
}

# One release-only compatibility binding for the already fully verified shared-
# gallery media throttle package. This record is private to this wrapper: there
# is no caller flag or external allow-list, and an unset manifest digest fails
# closed until the canonical Release manifest has completed successfully.
$script:L12PinnedSharedGalleryBinding = [ordered]@{
    ProductionBaseCommit = '3a376f17e5a6f9431303b35775977fabd2083b6a'
    ApplicationCommit = '8300c8d7e157bcb15b80d90eb0f34d312078df15'
    ApplicationTree = '15f4fd01c76ab8bbf02e05555b0c636d7a40a94e'
    ReferenceCommit = '351ca5fe780f5f5e83a3eb4c3f153417d76d04bc'
    ReferenceProductBlob = '8223ccec71cd10d05d18a28778593cd24ac79a6d'
    ReferenceQaBlob = '987ede5752b50590303472d4959dafd81342d959'
    ProductPath = '服务端WebSocket/TwelveLegions/L12HttpReliability.cs'
    QaPath = 'TwelveLegions.Platform.Tests/HttpTrafficReliabilityTests.cs'
    ManifestSha256 = 'b3327d79bf6c3372d867284604b25cd86f1474e0da02daffedc4588b86cbe522'
    ExpectedRawChanges = @(
        ':100644 100644 e3c85ca09a334438dc010f9e9d8ff6e6baa1aa6c 987ede5752b50590303472d4959dafd81342d959 M' + "`t" + 'TwelveLegions.Platform.Tests/HttpTrafficReliabilityTests.cs'
        ':100644 100644 814012c1bc28cedb9d98824a92362d84ced5d4f0 c3b5f8aae0f5c3392afb7404c8e43c8a9b4b5924 M' + "`t" + 'docs/BUGFIX-REGISTRY.md'
        ':100644 100644 e97e716124bcb97516e0d8a65173be8a217e71b9 0159fc27b771386b25ef1eb436625c7e53a0da21 M' + "`t" + 'docs/HANDOFF.md'
        ':100644 100644 6c8aed417b7e62aa2ffc38f79f5c4564c0be97b6 2e2e16c739ff17cf6bb1f1e5f4390a95547204a5 M' + "`t" + 'docs/TASK-LEDGER.md'
        ':000000 100644 0000000000000000000000000000000000000000 924e5a3716ac47ff09e1bbbee5cfb2a63bba2b15 A' + "`t" + 'release-ledger/entries/20261026-shared-gallery-media-hotfix.json'
        ':100644 100644 8afe76f08143a1ed99a1469fd43707cb4f1b4444 8223ccec71cd10d05d18a28778593cd24ac79a6d M' + "`t" + '服务端WebSocket/TwelveLegions/L12HttpReliability.cs'
    )
}

function Test-L12PinnedSharedGalleryBinding {
    param(
        [Parameter(Mandatory)][string]$RepositoryRoot,
        [Parameter(Mandatory)][AllowEmptyString()][string]$ApplicationCommit,
        [Parameter(Mandatory)][AllowEmptyString()][string]$ToolCommit,
        [Parameter(Mandatory)][AllowEmptyString()][string]$ProductionBaseCommit,
        [Parameter(Mandatory)][bool]$Rollback,
        [Parameter(Mandatory)][bool]$ExplicitArtifactManifest,
        [Parameter(Mandatory)][AllowEmptyString()][string]$ArtifactManifestPath,
        [Parameter(Mandatory)][object]$Manifest
    )
    try {
        $binding = $script:L12PinnedSharedGalleryBinding
        $pinnedManifestSha256 = [string]$binding.ManifestSha256
        if ($Rollback -or -not $ExplicitArtifactManifest -or
            $pinnedManifestSha256 -cnotmatch '^[0-9a-f]{64}$' -or
            $pinnedManifestSha256 -ceq ('0' * 64) -or
            $ApplicationCommit -cne [string]$binding.ApplicationCommit -or
            $ProductionBaseCommit -cne [string]$binding.ProductionBaseCommit -or
            $ToolCommit -cnotmatch '^[0-9a-f]{40}$' -or
            -not (($Manifest.schema -is [int32] -or $Manifest.schema -is [int64]) -and
                [long]$Manifest.schema -eq 3) -or
            [string]$Manifest.commit -cne [string]$binding.ApplicationCommit -or
            [string]$Manifest.releaseBaseCommit -cne [string]$binding.ProductionBaseCommit -or
            -not (Test-Path -LiteralPath $ArtifactManifestPath -PathType Leaf)) { return $false }

        $manifestItem = Get-Item -LiteralPath $ArtifactManifestPath -Force
        if (($manifestItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 -or
            (Get-FileHash -LiteralPath $ArtifactManifestPath -Algorithm SHA256).Hash.ToLowerInvariant() -cne
            $pinnedManifestSha256) { return $false }

        foreach ($commitToResolve in @($binding.ProductionBaseCommit, $binding.ApplicationCommit,
                $binding.ReferenceCommit, $ToolCommit)) {
            & git --no-lazy-fetch -C $RepositoryRoot cat-file -e "${commitToResolve}^{commit}" 2>$null
            if ($LASTEXITCODE -ne 0) { return $false }
        }

        $parents = ((& git --no-lazy-fetch -C $RepositoryRoot rev-list --parents -n 1 $ApplicationCommit 2>$null) -join '').Trim() -split '\s+'
        if ($LASTEXITCODE -ne 0 -or $parents.Count -ne 2 -or
            $parents[0] -cne $ApplicationCommit -or
            $parents[1] -cne [string]$binding.ProductionBaseCommit) { return $false }
        $applicationTree = ((& git --no-lazy-fetch -C $RepositoryRoot rev-parse "${ApplicationCommit}^{tree}" 2>$null) -join '').Trim()
        if ($LASTEXITCODE -ne 0 -or $applicationTree -cne [string]$binding.ApplicationTree) { return $false }

        $actualChanges = @(& git --no-lazy-fetch -C $RepositoryRoot -c core.quotepath=false diff-tree `
            --no-commit-id --raw -r --no-renames $ApplicationCommit -- 2>$null)
        if ($LASTEXITCODE -ne 0 -or $actualChanges.Count -ne $binding.ExpectedRawChanges.Count) { return $false }
        for ($index = 0; $index -lt $actualChanges.Count; $index++) {
            if ([string]$actualChanges[$index] -cne [string]$binding.ExpectedRawChanges[$index]) { return $false }
        }

        & git --no-lazy-fetch -C $RepositoryRoot merge-base --is-ancestor $binding.ReferenceCommit $ToolCommit 2>$null
        if ($LASTEXITCODE -ne 0) { return $false }
        $referenceProductBlob = ((& git --no-lazy-fetch -C $RepositoryRoot rev-parse `
            "$($binding.ReferenceCommit):$($binding.ProductPath)" 2>$null) -join '').Trim()
        if ($LASTEXITCODE -ne 0) { return $false }
        $referenceQaBlob = ((& git --no-lazy-fetch -C $RepositoryRoot rev-parse `
            "$($binding.ReferenceCommit):$($binding.QaPath)" 2>$null) -join '').Trim()
        if ($LASTEXITCODE -ne 0) { return $false }
        $applicationProductBlob = ((& git --no-lazy-fetch -C $RepositoryRoot rev-parse `
            "${ApplicationCommit}:$($binding.ProductPath)" 2>$null) -join '').Trim()
        if ($LASTEXITCODE -ne 0) { return $false }
        $applicationQaBlob = ((& git --no-lazy-fetch -C $RepositoryRoot rev-parse `
            "${ApplicationCommit}:$($binding.QaPath)" 2>$null) -join '').Trim()
        if ($LASTEXITCODE -ne 0) { return $false }
        return ($referenceProductBlob -ceq [string]$binding.ReferenceProductBlob -and
            $applicationProductBlob -ceq [string]$binding.ReferenceProductBlob -and
            $referenceQaBlob -ceq [string]$binding.ReferenceQaBlob -and
            $applicationQaBlob -ceq [string]$binding.ReferenceQaBlob)
    }
    catch { return $false }
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$targetHelper = Join-Path $PSScriptRoot "L12DeployTarget.ps1"
. $targetHelper
# 在初始化缓存、Git 同步或任何 SSH/SCP 写入之前拒绝旧机及任意目标。
$productionEndpoint = Resolve-L12ProductionEndpoint -RemoteServer $Server
$Server = $productionEndpoint.Destination
$cacheInitializer = Join-Path $PSScriptRoot "Initialize-L12BuildEnvironment.ps1"
$resolvedCacheRoot = & $cacheInitializer -CacheRoot $CacheRoot | Select-Object -Last 1
$serverScript = Join-Path $repoRoot "ops\server\deploy-l12-release.sh"
$serverHealthVerifier = Join-Path $repoRoot "ops\server\verify-l12-health.mjs"
$serverRuntimeVerifier = Join-Path $repoRoot "ops\server\verify-l12-runtime-backup.py"
$serverDrainConsumer = Join-Path $repoRoot "ops\server\l12-deployment-drain-consumer.py"
$sharePageActivator = Join-Path $repoRoot "ops\server\activate-l12-share-pages.sh"
$sharePageSnippet = Join-Path $repoRoot "ops\server\nginx-l12-share-pages.conf"
$webAssetsActivator = Join-Path $repoRoot "ops\server\activate-l12-web-assets.sh"
$webAssetsSnippet = Join-Path $repoRoot "ops\server\nginx-l12-web-assets.conf"
# 先 keepalive 再 gzip：keepalive 激活器会把站点里的裸 proxy_pass 换成 upstream l12_app_main，
# 顺序颠倒时 gzip 激活器的 nginx -t 会因 upstream 不存在而失败。
$upstreamKeepaliveActivator = Join-Path $repoRoot "ops\server\activate-l12-upstream-keepalive.sh"
$upstreamKeepaliveSnippet = Join-Path $repoRoot "ops\server\nginx-l12-upstream-keepalive.conf"
$gzipActivator = Join-Path $repoRoot "ops\server\activate-l12-gzip.sh"
$gzipSnippet = Join-Path $repoRoot "ops\server\nginx-l12-gzip.conf"
$verifyScript = Join-Path $repoRoot "ops\windows\verify-l12.ps1"
$originalLocation = Get-Location
$toolBundle = ""

try {
    Set-Location $repoRoot
    foreach ($commandName in @("git", "ssh", "scp", "ssh-keygen", "powershell", "tar")) { Require-Command $commandName }
    $sshOptions = @(Resolve-L12SshOptions -RepositoryRoot $repoRoot -RemoteServer $Server `
        -KnownHostsFile $KnownHostsFile -IdentityFile $IdentityFile)
    $remoteHost = $productionEndpoint.Host
    $trustedProductionAlias = $productionEndpoint.TrustedHostKeyAlias
    $knownHostsOption = $sshOptions | Where-Object { $_ -like "UserKnownHostsFile=*" } | Select-Object -First 1
    $knownHosts = if ($knownHostsOption) { $knownHostsOption.Substring("UserKnownHostsFile=".Length) } else { "" }
    $trustedAliasEntry = if ($knownHosts) { @(& ssh-keygen -F $trustedProductionAlias -f $knownHosts 2>$null) } else { @() }
    if ($sshOptions -notcontains "StrictHostKeyChecking=yes") {
        throw "生产连接没有启用严格主机密钥校验，拒绝部署。"
    }
    if ($sshOptions -notcontains "HostName=$trustedProductionAlias") {
        throw "生产连接没有固定到新服务器 IP，拒绝部署。"
    }
    if ($remoteHost -eq "legion-12.com" -and $trustedAliasEntry.Count -gt 0) {
        if ($sshOptions -notcontains "HostKeyAlias=$trustedProductionAlias") {
            throw "主域连接没有固定到新生产服务器主机指纹，拒绝部署。"
        }
    }
    elseif ($remoteHost -ne $trustedProductionAlias -or $trustedAliasEntry.Count -eq 0) {
        throw "生产目标或新服务器主机指纹在调用前发生变化，拒绝部署。"
    }

    $branch = (& git branch --show-current).Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($branch)) {
        throw "无法确定当前 Git 分支，拒绝部署。"
    }
    if ($branch -ne "main") {
        Write-Host "[L12 部署] 自动使用隔离验证工作区：$branch；将强制校验 HEAD 与 origin/main 完全一致。"
    }
    if (& git status --porcelain) { throw "工作区存在未提交修改，请先提交或妥善处理后再部署。" }

    if ($LocalCandidate) {
        $toolCommit = (& git rev-parse HEAD).Trim()
        Write-Host "[L12 部署] 本地候选预演：$toolCommit 尚未核对远端主线；只执行只读干运行，不改变远端或正式服。"
    }
    else {
        Write-Host "[L12 部署] 同步并核对 GitHub main..."
        Invoke-GitFetchWithRetry
        $toolCommit = (& git rev-parse HEAD).Trim()
        $remoteCommit = (& git rev-parse origin/main).Trim()
        if ($toolCommit -ne $remoteCommit) { throw "本地提交与 origin/main 不一致，拒绝部署。" }
    }
    $productionBaseCommit = Resolve-L12ProductionBaseCommit
    & git merge-base --is-ancestor $productionBaseCommit $toolCommit
    if ($LASTEXITCODE -ne 0) {
        throw "当前正式服提交 $productionBaseCommit 不是发布工具提交 $toolCommit 的祖先；拒绝使用过期或分叉工具。"
    }
    Write-Host "[L12 部署] 当前正式服与工具提交：$productionBaseCommit -> $toolCommit"

    $explicitArtifactManifest = -not [string]::IsNullOrWhiteSpace($ArtifactManifest)
    if (-not $explicitArtifactManifest) {
        if ($Rollback) { throw "rollback 必须显式提供已验证的兼容目标 ArtifactManifest。" }
        $arguments = @("-ExecutionPolicy", "Bypass", "-File", $verifyScript, "-CacheRoot", $resolvedCacheRoot,
            "-ProductionBaseCommit", $productionBaseCommit)
        if ($ForceVerification) { $arguments += "-Force" }
        $verificationHost = Get-Command "pwsh" -ErrorAction SilentlyContinue
        if (-not $verificationHost) { $verificationHost = Get-Command "powershell" -ErrorAction Stop }
        Write-Host "[L12 部署] 使用验证宿主：$($verificationHost.Source)"
        $verificationOutput = & $verificationHost.Source @arguments
        if ($LASTEXITCODE -ne 0) { throw "本地完整验证或发布包生成失败" }
        $ArtifactManifest = [string]($verificationOutput | Select-Object -Last 1)
    }
    $ArtifactManifest = (Resolve-Path -LiteralPath $ArtifactManifest).Path
    $manifestDirectory = Split-Path -Parent $ArtifactManifest
    $manifest = Get-Content -LiteralPath $ArtifactManifest -Raw | ConvertFrom-Json
    if (-not (Test-DeploymentManifestContract -Manifest $manifest)) {
        throw "发布包缺少精确 v1 外部停服许可与可验证 runtime 源兼容指纹。"
    }
    $commit = [string]$manifest.commit
    if ($commit -notmatch '^[0-9a-f]{40}$') { throw "发布包提交格式无效。" }
    if (-not $Rollback) {
        $applicationBindingMode = 'accepted-ancestor'
        $acceptedApplicationBinding = Test-L12AcceptedApplicationBinding -RepositoryRoot $repoRoot `
            -ApplicationCommit $commit -ToolCommit $toolCommit
        if (-not $acceptedApplicationBinding) {
            $acceptedApplicationBinding = Test-L12PinnedSharedGalleryBinding -RepositoryRoot $repoRoot `
                -ApplicationCommit $commit -ToolCommit $toolCommit -ProductionBaseCommit $productionBaseCommit `
                -Rollback $Rollback.IsPresent -ExplicitArtifactManifest $explicitArtifactManifest `
                -ArtifactManifestPath $ArtifactManifest -Manifest $manifest
            $applicationBindingMode = 'pinned-shared-gallery'
        }
        if (-not $acceptedApplicationBinding) {
            throw "deploy 发布包与当前 main 的应用源码不一致，或不是已知祖先；拒绝复用。"
        }
    }
    if (-not $Rollback -and $commit -cne $toolCommit) {
        if ($applicationBindingMode -ceq 'pinned-shared-gallery') {
            Write-Host "[L12 部署] 仅消费固定 8300 窄包：$commit；工具主线其余产品不部署，工具HEAD：$toolCommit"
        }
        else {
            Write-Host "[L12 部署] 复用完整验收的同一应用包：$commit；后续仅具名记录/Windows发布工具，工具HEAD：$toolCommit"
        }
    }
    if ($Rollback) {
        & git merge-base --is-ancestor $commit $productionBaseCommit
        if ($LASTEXITCODE -ne 0) {
            throw "rollback 目标不是当前正式提交的已知祖先，拒绝不兼容前滚或分叉。"
        }
        $activeRuntimeSourceCompatibility = Read-RemoteActiveRuntimeSourceCompatibility `
            -SshOptions $sshOptions -Destination $Server -ExpectedCommit $productionBaseCommit
        if ([string]$manifest.runtimeSourceCompatibility -cne $activeRuntimeSourceCompatibility) {
            throw "rollback 目标与当前活动包的 runtime 源兼容指纹不同；拒绝消费停服许可或读取最新 runtime。"
        }
        Write-Host "[L12 部署] 已证明 runtime 源兼容的 rollback 目标：$productionBaseCommit -> $commit"
    }
    else {
        Write-Host "[L12 部署] 玩家更新日志区间：$productionBaseCommit -> $commit"
    }
    $manifestReleaseBase = if ($manifest.PSObject.Properties['releaseBaseCommit']) { [string]$manifest.releaseBaseCommit } else { "" }
    $manifestNotesHash = if ($manifest.PSObject.Properties['playerReleaseNotesSha256']) { [string]$manifest.playerReleaseNotesSha256 } else { "" }
    if (-not $Rollback -and $manifestReleaseBase -ne $productionBaseCommit) {
        throw "发布包的更新日志基线不是当前正式服提交；请重新生成发布包。"
    }
    if ($manifestNotesHash -notmatch '^[0-9a-f]{64}$') {
        throw "发布包缺少经过门禁生成的玩家更新日志摘要。"
    }
    $releaseArchive = if ([IO.Path]::IsPathRooted([string]$manifest.releaseArchive)) {
        [string]$manifest.releaseArchive
    } else { Join-Path $manifestDirectory ([string]$manifest.releaseArchive) }
    if (-not (Test-Path -LiteralPath $releaseArchive)) { throw "运行包不存在：$releaseArchive" }
    if ((Get-FileHash -LiteralPath $releaseArchive -Algorithm SHA256).Hash.ToLowerInvariant() -ne $manifest.releaseSha256) {
        throw "运行包校验失败"
    }
    $releaseArchiveBytes = (Get-Item -LiteralPath $releaseArchive -Force).Length
    if ($releaseArchiveBytes -le 0) { throw "运行包大小无效" }
    # Must be reserved before the first scp; this closes the gap where the
    # server had just enough free space before upload but fell below its cutover
    # floor while the package was being staged.
    $systemUploadReserveBytes = 256L * 1024L * 1024L
    $cardAssetsHashValue = if ($manifest.PSObject.Properties['cardAssetsHash']) { [string]$manifest.cardAssetsHash } else { "" }
    $cardAssetsArchiveValue = if ($manifest.PSObject.Properties['cardAssetsArchive']) { [string]$manifest.cardAssetsArchive } else { "" }
    $cardAssetsSha256Value = if ($manifest.PSObject.Properties['cardAssetsSha256']) { [string]$manifest.cardAssetsSha256 } else { "" }
    $cardAssetsArchive = ""
    $hasCardAssets = -not [string]::IsNullOrWhiteSpace($cardAssetsHashValue) -and
        -not [string]::IsNullOrWhiteSpace($cardAssetsArchiveValue) -and
        -not [string]::IsNullOrWhiteSpace($cardAssetsSha256Value)
    if ($hasCardAssets) {
        if ($cardAssetsHashValue -notmatch '^[0-9a-f]{64}$') { throw "优化卡图版本格式错误" }
        $cardAssetsArchive = if ([IO.Path]::IsPathRooted($cardAssetsArchiveValue)) {
            $cardAssetsArchiveValue
        } else { Join-Path $manifestDirectory $cardAssetsArchiveValue }
        if (-not (Test-Path -LiteralPath $cardAssetsArchive -PathType Leaf)) { throw "优化卡图包不存在：$cardAssetsArchive" }
        if ((Get-FileHash -LiteralPath $cardAssetsArchive -Algorithm SHA256).Hash.ToLowerInvariant() -ne $cardAssetsSha256Value) {
            throw "优化卡图包校验失败"
        }
    }

    $incoming = if ($ServerArtifactRoot -eq "/www/legion12") {
        "/www/legion12/incoming"
    }
    else {
        "/opt/legion12-deployment/incoming"
    }
    $remoteToolDir = "/tmp/l12-deploy-tools-$toolCommit-$([Guid]::NewGuid().ToString('N'))"
    $remoteToolBundle = "$remoteToolDir.tar"
    $remoteBootstrap = "$remoteToolDir/ops/server/deploy-l12-release.sh"
    $remoteHealthVerifier = "$remoteToolDir/ops/server/verify-l12-health.mjs"
    $remoteRuntimeVerifier = "$remoteToolDir/ops/server/verify-l12-runtime-backup.py"
    $remoteDrainConsumer = "$remoteToolDir/ops/server/l12-deployment-drain-consumer.py"
    $remoteSharePageActivator = "$remoteToolDir/ops/server/activate-l12-share-pages.sh"
    $remoteSharePageSnippet = "$remoteToolDir/ops/server/nginx-l12-share-pages.conf"
    $remoteWebAssetsActivator = "$remoteToolDir/ops/server/activate-l12-web-assets.sh"
    $remoteWebAssetsSnippet = "$remoteToolDir/ops/server/nginx-l12-web-assets.conf"
    $remoteUpstreamKeepaliveActivator = "$remoteToolDir/ops/server/activate-l12-upstream-keepalive.sh"
    $remoteUpstreamKeepaliveSnippet = "$remoteToolDir/ops/server/nginx-l12-upstream-keepalive.conf"
    $remoteGzipActivator = "$remoteToolDir/ops/server/activate-l12-gzip.sh"
    $remoteGzipSnippet = "$remoteToolDir/ops/server/nginx-l12-gzip.conf"
    $remoteRelease = "$incoming/l12-release-$commit.tar.gz"
    $remoteCardAssets = if ($hasCardAssets) { "$incoming/l12-card-assets-$cardAssetsHashValue.tar.gz" } else { "-" }
    Write-Host "[L12 部署] 上传并安装经过本地验证的发布工具..."
    $toolBundle = Join-Path $resolvedCacheRoot "temp\l12-deploy-tools-$toolCommit-$([Guid]::NewGuid().ToString('N')).tar"
    Invoke-External tar -cf $toolBundle `
        "ops/server/deploy-l12-release.sh" `
        "ops/server/verify-l12-health.mjs" `
        "ops/server/verify-l12-runtime-backup.py" `
        "ops/server/l12-deployment-drain-consumer.py" `
        "ops/server/activate-l12-share-pages.sh" `
        "ops/server/nginx-l12-share-pages.conf" `
        "ops/server/activate-l12-web-assets.sh" `
        "ops/server/nginx-l12-web-assets.conf" `
        "ops/server/activate-l12-upstream-keepalive.sh" `
        "ops/server/nginx-l12-upstream-keepalive.conf" `
        "ops/server/activate-l12-gzip.sh" `
        "ops/server/nginx-l12-gzip.conf"
    Invoke-External scp @sshOptions $toolBundle "${Server}:$remoteToolBundle"
    Invoke-External ssh @sshOptions $Server "install -d -m 0700 '$remoteToolDir' && tar -xf '$remoteToolBundle' -C '$remoteToolDir' && rm -f '$remoteToolBundle' && sed -i 's/\r$//' '$remoteBootstrap' '$remoteDrainConsumer' '$remoteWebAssetsActivator' '$remoteUpstreamKeepaliveActivator' '$remoteGzipActivator' && install -m 0755 '$remoteBootstrap' /usr/local/sbin/deploy-legion12-release && install -d -m 0755 /usr/local/libexec && install -m 0755 '$remoteHealthVerifier' /usr/local/libexec/verify-legion12-health.mjs && install -m 0644 '$remoteRuntimeVerifier' /usr/local/libexec/verify-legion12-runtime-backup.py && install -m 0755 '$remoteDrainConsumer' /usr/local/libexec/l12-deployment-drain-consumer.py && chmod 0755 '$remoteWebAssetsActivator' && '$remoteWebAssetsActivator' '$remoteWebAssetsSnippet' && chmod 0755 '$remoteUpstreamKeepaliveActivator' && '$remoteUpstreamKeepaliveActivator' '$remoteUpstreamKeepaliveSnippet' && chmod 0755 '$remoteGzipActivator' && '$remoteGzipActivator' '$remoteGzipSnippet' && rm -f '$remoteBootstrap' '$remoteHealthVerifier' '$remoteRuntimeVerifier' '$remoteDrainConsumer' '$remoteWebAssetsActivator' '$remoteUpstreamKeepaliveActivator' '$remoteUpstreamKeepaliveSnippet' '$remoteGzipActivator' '$remoteGzipSnippet' && /usr/local/sbin/deploy-legion12-release prepare-storage '$ServerArtifactRoot' '$releaseArchiveBytes' '$systemUploadReserveBytes' '$($manifest.releaseSha256)'"

    if ($PreparedRelease -and !$DryRun) {
        # Reuse bytes only. The locked server consumer still verifies the manifest,
        # archive, engine compatibility, player activity, storage and stop permit.
        Invoke-External ssh @sshOptions $Server "test -f '$remoteRelease' && test ! -L '$remoteRelease' && echo '$($manifest.releaseSha256)  $remoteRelease' | sha256sum --check --status -"
        Write-Host "[L12 部署] 复用本次演练的同提交同摘要运行包"
    } else {
        Write-Host "[L12 部署] 上传预构建运行包..."
        Invoke-External scp @sshOptions $releaseArchive "${Server}:$remoteRelease"
    }

    $cardAssetsSha = "-"
    $cardAssetsPath = "-"
    $cardAssetsHash = "-"
    if ($hasCardAssets) {
        $cardAssetsHash = $cardAssetsHashValue
        $cardAssetsProbe = if ($ServerArtifactRoot -eq "/www/legion12") {
            "if test -d '/www/legion12/card-assets/$cardAssetsHash' && test ! -L '/www/legion12/card-assets/$cardAssetsHash'; then exit 0; fi; test -d '/opt/legion12-static/card-assets/$cardAssetsHash' && test ! -L '/opt/legion12-static/card-assets/$cardAssetsHash'"
        }
        else {
            "test -d '/opt/legion12-static/card-assets/$cardAssetsHash' && test ! -L '/opt/legion12-static/card-assets/$cardAssetsHash'"
        }
        $cardAssetsProbeExitCode = 255
        for ($attempt = 1; $attempt -le 3; $attempt++) {
            & ssh @sshOptions $Server $cardAssetsProbe
            $cardAssetsProbeExitCode = $LASTEXITCODE
            if ($cardAssetsProbeExitCode -ne 255) { break }
            if ($attempt -lt 3) {
                $delay = 5 * $attempt
                Write-Host "[L12 部署] 卡图缓存探测连接暂时不可用，${delay} 秒后重试（$attempt/3）..."
                Start-Sleep -Seconds $delay
            }
        }
        if ($cardAssetsProbeExitCode -ne 0 -and $cardAssetsProbeExitCode -ne 1) {
            throw "卡图缓存探测连接失败（退出码 $cardAssetsProbeExitCode），拒绝把连接故障误判为缓存缺失并重复上传卡图。"
        }
        $cardAssetsCached = $cardAssetsProbeExitCode -eq 0
        if ($cardAssetsCached) {
            Write-Host "[L12 部署] 服务器复用优化卡图缓存：$cardAssetsHash"
        }
        else {
            Write-Host "[L12 部署] 上传内容寻址优化卡图包（二进制完整后才切换 release manifest）..."
            $cardAssetsArchiveBytes = (Get-Item -LiteralPath $cardAssetsArchive -Force).Length
            if ($cardAssetsArchiveBytes -le 0) { throw "优化卡图包大小无效" }
            # The release package is already staged at this point.  Recheck the
            # remaining headroom before the second large upload so card assets
            # cannot consume the cutover floor halfway through deployment.
            Invoke-External ssh @sshOptions $Server "/usr/local/sbin/deploy-legion12-release prepare-storage '$ServerArtifactRoot' '$cardAssetsArchiveBytes' '$systemUploadReserveBytes' '$($manifest.releaseSha256)'"
            $cardAssetsSha = $cardAssetsSha256Value
            Invoke-External scp @sshOptions $cardAssetsArchive "${Server}:$remoteCardAssets"
            $cardAssetsPath = $remoteCardAssets
        }
    }
    else { throw "发布清单缺少完整优化卡图包，拒绝退回旧卡图链路。" }

    $mode = if ($DryRun) { "dry-run" } elseif ($Rollback) { "rollback" } else { "deploy" }
    $deploymentDeadlineEpoch = $deploymentDeadlineUtc.ToUnixTimeSeconds()
    if (-not $DryRun -and [DateTimeOffset]::UtcNow.AddSeconds(901) -ge $deploymentDeadlineUtc) {
        throw "距部署截止时间不足 901 秒，无法保留最长 900 秒数据库证明及有界取消/恢复预算。"
    }
    Write-Host "[L12 部署] 服务器执行快速 $mode（不重复构建和全量测试）..."
    if ($DryRun) {
        $stagePrefix = if ($PreparedRelease) { 'L12_STAGE_RELEASE=1 ' } else { '' }
        if ($SnapshotCodec -ne 'default') { $stagePrefix += "L12_SNAPSHOT_CODEC=$SnapshotCodec " }
        Invoke-External ssh @sshOptions $Server "${stagePrefix}/usr/local/sbin/deploy-legion12-release $mode $commit $($manifest.releaseSha256) $remoteRelease - - - $cardAssetsHash $cardAssetsSha $cardAssetsPath '$ServerArtifactRoot' $deploymentDeadlineEpoch && rm -f '$remoteSharePageActivator' '$remoteSharePageSnippet' '$remoteWebAssetsActivator' '$remoteWebAssetsSnippet' && rmdir '$remoteToolDir/ops/server' '$remoteToolDir/ops' '$remoteToolDir'"
        Write-Host "[L12 部署] 干运行成功，线上版本未改变。"
    }
    else {
        Write-Host "[L12 部署] 启用主页与资讯分享信息路由..."
        $forcePrefix = if (-not $Rollback -or $AllowActivityDuringDrain) { 'L12_DEPLOY_ALLOW_ACTIVITY=1 ' } else { '' }
        # Production may need over 90s to read the live snapshot and reconcile ranked history.
        if (-not $Rollback) { $forcePrefix += 'L12_DEPLOY_HEALTH_ATTEMPTS=240 ' }
        if ($SnapshotCodec -ne 'default') { $forcePrefix += "L12_SNAPSHOT_CODEC=$SnapshotCodec " }
        if ($PruneRuntimeBackups -and -not $Rollback) { $forcePrefix = 'L12_PRUNE_RUNTIME_BACKUPS=1 ' + $forcePrefix }
        if (-not $Rollback -and -not $AllowActivityDuringDrain) {
            Write-Host "[L12 部署] 使用长期授权：WebSocket 活动连接不阻塞；真实对局、准入、持久化和未知围栏仍阻塞。"
        }
        Invoke-External -NoRetry -SecureStandardInput $DeploymentControlSessionToken ssh @sshOptions $Server `
            "${forcePrefix}/usr/local/sbin/deploy-legion12-release $mode $commit $($manifest.releaseSha256) $remoteRelease - - - $cardAssetsHash $cardAssetsSha $cardAssetsPath '$ServerArtifactRoot' $deploymentDeadlineEpoch && sed -i 's/\r$//' '$remoteSharePageActivator' && chmod 0755 '$remoteSharePageActivator' && '$remoteSharePageActivator' '$remoteSharePageSnippet' && rm -f '$remoteSharePageActivator' && rmdir '$remoteToolDir/ops/server' '$remoteToolDir/ops' '$remoteToolDir' && curl -fsS --connect-timeout 5 --max-time 10 https://legion-12.com/ | grep -Fq 'og:title'"
        Write-Host "[L12 部署] $mode 成功：https://legion-12.com/"
    }
}
finally {
    if (-not [string]::IsNullOrWhiteSpace($toolBundle) -and (Test-Path -LiteralPath $toolBundle -PathType Leaf)) {
        Remove-Item -LiteralPath $toolBundle -Force
    }
    Set-Location $originalLocation
}
