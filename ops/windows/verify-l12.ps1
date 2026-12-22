[CmdletBinding()]
param(
    [string]$OutputDirectory = $(if ($env:L12_DEPLOY_CACHE) { $env:L12_DEPLOY_CACHE } elseif (Test-Path "D:\GPT\Legion12") { "D:\GPT\Legion12\artifacts\deploy" } else { Join-Path ([IO.Path]::GetTempPath()) "l12-deploy-artifacts" }),
    [string]$CacheRoot = "",
    [string]$CardAssetDirectory = $(if ($env:L12_CARD_ASSET_ROOT) { $env:L12_CARD_ASSET_ROOT } else { "D:\L12-assets\published\current" }),
    [string]$ProductionBaseCommit = "",
    [ValidateRange(1L, 1099511627776L)][long]$EvidenceBudgetBytes = 480MB,
    [switch]$Force,
    [switch]$NoReuseSuccessfulStages,
    [switch]$ParallelQualification,
    [switch]$IndependentCardArchive
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot '../../scripts/lib/l12-test-storage.ps1')
. (Join-Path $PSScriptRoot 'L12PlainDirectoryCopy.ps1')
Set-StrictMode -Version Latest

function Invoke-External {
    param(
        [Parameter(Mandatory = $true, Position = 0)][string]$Executable,
        [Parameter(ValueFromRemainingArguments = $true)][string[]]$Arguments
    )
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "命令执行失败（退出码 $LASTEXITCODE）：$Executable $($Arguments -join ' ')"
    }
}

function Invoke-TimedExternal {
    param(
        [Parameter(Mandatory = $true, Position = 0)][string]$Stage,
        [Parameter(Mandatory = $true, Position = 1)][string]$Executable,
        [Parameter(ValueFromRemainingArguments = $true)][string[]]$Arguments
    )
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $passed = $false
    try {
        if ($Executable -eq 'dotnet' -and $Arguments[0] -eq 'test') {
            Invoke-L12TestRun -Executable $Executable -Arguments $Arguments -Label $Stage `
                -TemporaryBase (Join-Path $env:L12_WORK_CACHE 'test-temp') -EvidenceBase (Join-Path $evidenceDirectory 'test-storage')
        } else { Invoke-External $Executable @Arguments }
        $passed = $true
    }
    finally {
        $watch.Stop()
        $script:verificationTimings.Add([ordered]@{
            stage = $Stage
            elapsedMilliseconds = [math]::Round($watch.Elapsed.TotalMilliseconds, 1)
            passed = $passed
        })
        Write-Host "[L12 验证] 阶段 $Stage：$([math]::Round($watch.Elapsed.TotalSeconds, 2)) 秒；通过=$passed"
    }
}

function Assert-PerformanceExceptionsCurrent {
    param([Parameter(Mandatory = $true)][string]$RepositoryRoot)
    $path = Join-Path $RepositoryRoot "ops\performance-exceptions.json"
    $document = Get-Content -LiteralPath $path -Raw -Encoding utf8 | ConvertFrom-Json
    if ($document.schema -ne 1) { throw "性能例外清单格式错误，拒绝复用已验证发布包：$path" }
    $today = [DateTime]::UtcNow.Date
    foreach ($exception in $document.exceptions) {
        $expiryText = [string]$exception.expiresAt
        $expiry = [DateTime]::MinValue
        $parsed = [DateTime]::TryParseExact($expiryText, "yyyy-MM-dd", [Globalization.CultureInfo]::InvariantCulture,
            [Globalization.DateTimeStyles]::None, [ref]$expiry)
        if (-not $parsed -or $expiry.Date -lt $today) {
            throw "性能例外 $($exception.id) 已过期或日期无效（$expiryText）；请修正例外并从干净提交重新完整验证，拒绝复用发布包。"
        }
    }
}

function Get-VerificationEvidenceBytes {
    param([Parameter(Mandatory = $true)][string]$EvidenceRoot)
    if (-not (Test-Path -LiteralPath $EvidenceRoot)) { return 0L }
    $pending = [Collections.Generic.Stack[string]]::new()
    $pending.Push([IO.Path]::GetFullPath($EvidenceRoot))
    $bytes = 0L
    while ($pending.Count -gt 0) {
        $directory = Get-Item -LiteralPath $pending.Pop() -Force
        if (-not $directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "验证证据目录不是普通目录，拒绝越界扫描：$($directory.FullName)"
        }
        foreach ($entry in Get-ChildItem -LiteralPath $directory.FullName -Force) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "验证证据目录包含 junction/symlink，拒绝越界扫描：$($entry.FullName)"
            }
            if ($entry.PSIsContainer) { $pending.Push($entry.FullName) }
            else { $bytes += $entry.Length }
        }
    }
    return $bytes
}

function Get-L12StageCacheBinding {
    param(
        [Parameter(Mandatory = $true)][string]$Commit,
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$ProductionBaseCommit,
        [Parameter(Mandatory = $true)][string]$CardAssetsHash,
        [Parameter(Mandatory = $true)][string]$PlayerReleaseNotesSha256,
        [Parameter(Mandatory = $true)][string]$VerifierSha256
    )
    return [ordered]@{
        schema = 1
        commit = $Commit
        productionBaseCommit = $ProductionBaseCommit
        cardAssetsHash = $CardAssetsHash
        playerReleaseNotesSha256 = $PlayerReleaseNotesSha256
        verifierSha256 = $VerifierSha256
    }
}

function Read-L12StageCache {
    param([Parameter(Mandatory = $true)][string]$Path)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $null }
    try {
        $value = Get-Content -LiteralPath $Path -Raw -Encoding utf8 | ConvertFrom-Json
        if ($value.schema -ne 1 -or $null -eq $value.binding -or $null -eq $value.stages) { return $null }
        return $value
    }
    catch { return $null }
}

function Test-L12StageEvidence {
    param(
        [Parameter(Mandatory = $true)][AllowNull()][object]$Entry,
        [Parameter(Mandatory = $true)][string]$Label
    )
    if ($null -eq $Entry -or $Entry.passed -ne $true -or [string]::IsNullOrWhiteSpace([string]$Entry.evidenceDirectory)) {
        return $false
    }
    $evidenceDirectory = [string]$Entry.evidenceDirectory
    if (-not (Test-Path -LiteralPath $evidenceDirectory -PathType Container)) { return $false }
    $receipts = @(Get-ChildItem -LiteralPath $evidenceDirectory -Recurse -File -Filter 'receipt.json' -ErrorAction SilentlyContinue |
        ForEach-Object {
            try { Get-Content -LiteralPath $_.FullName -Raw -Encoding utf8 | ConvertFrom-Json }
            catch { $null }
        })
    return @($receipts | Where-Object { $_.label -eq $Label -and $_.status -eq 'success' -and $_.exitCode -eq 0 }).Count -gt 0
}

function Test-L12StageCacheEntry {
    param(
        [Parameter(Mandatory = $true)][AllowNull()][object]$Cache,
        [Parameter(Mandatory = $true)][string]$Stage,
        [Parameter(Mandatory = $true)][object]$Binding,
        [Parameter(Mandatory = $true)][string]$ReceiptLabel
    )
    if ($null -eq $Cache -or $null -eq $Cache.binding -or $null -eq $Cache.stages) { return $false }
    foreach ($name in @('commit','productionBaseCommit','cardAssetsHash','playerReleaseNotesSha256','verifierSha256')) {
        if ([string]$Cache.binding.$name -cne [string]$Binding.$name) { return $false }
    }
    $stageProperty = @($Cache.stages.PSObject.Properties | Where-Object { $_.Name -ceq $Stage }) | Select-Object -First 1
    if ($null -eq $stageProperty) { return $false }
    $entry = $stageProperty.Value
    return Test-L12StageEvidence -Entry $entry -Label $ReceiptLabel
}

function Save-L12StageCache {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][object]$Binding,
        [Parameter(Mandatory = $true)][string]$Stage,
        [Parameter(Mandatory = $true)][string]$EvidenceDirectory
    )
    $current = Read-L12StageCache -Path $Path
    $stages = [ordered]@{}
    if ($null -ne $current -and $null -ne $current.stages) {
        foreach ($property in $current.stages.PSObject.Properties) {
            if ($property.Name -in @('rules','platform') -and
                (Test-L12StageCacheEntry -Cache $current -Stage $property.Name -Binding $Binding -ReceiptLabel $property.Name)) {
                $stages[$property.Name] = $property.Value
            }
        }
    }
    $stages[$Stage] = [ordered]@{
        passed = $true
        evidenceDirectory = $EvidenceDirectory
        passedAtUtc = [DateTimeOffset]::UtcNow.ToString('O')
    }
    [ordered]@{
        schema = 1
        binding = $Binding
        stages = $stages
        updatedAtUtc = [DateTimeOffset]::UtcNow.ToString('O')
    } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $Path -Encoding utf8
}

function Add-L12ReusedTiming {
    param([Parameter(Mandatory = $true)][string]$Stage)
    $script:verificationTimings.Add([ordered]@{
        stage = $Stage
        elapsedMilliseconds = 0
        passed = $true
        reused = $true
    })
    Write-Host "[L12 验证] 阶段 $Stage：复用同提交已通过回执；跳过重复全量测试。"
}

function Require-Command {
    param([Parameter(Mandatory = $true)][string]$Name)
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "缺少命令：$Name"
    }
}

function Get-TextSha256 {
    param([Parameter(Mandatory = $true)][string]$Text)
    $algorithm = [Security.Cryptography.SHA256]::Create()
    try {
        $hash = $algorithm.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text))
        return (($hash | ForEach-Object { $_.ToString('x2') }) -join '')
    }
    finally { $algorithm.Dispose() }
}

function Test-ExactJsonInteger {
    param(
        [AllowNull()][object]$Value,
        [Parameter(Mandatory = $true)][long]$Expected
    )
    return (($Value -is [int32] -or $Value -is [int64]) -and [long]$Value -eq $Expected)
}

function Assert-CleanCommit {
    param(
        [Parameter(Mandatory = $true)][string]$ExpectedCommit,
        [Parameter(Mandatory = $true)][string]$Operation
    )

    $currentCommit = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $currentCommit -ne $ExpectedCommit) {
        throw "验证期间 HEAD 已变化，拒绝$Operation。"
    }
    $dirtyPaths = @(& git '-c' 'core.quotepath=false' 'status' '--porcelain=v1' '--untracked-files=all')
    if ($LASTEXITCODE -ne 0) { throw "无法读取 Git 工作区状态，拒绝$Operation。" }
    if ($dirtyPaths.Count -gt 0) {
        throw "工作区存在未提交修改，拒绝$Operation；发布包只能绑定到干净提交。"
    }
}

function Remove-DuplicateTestrunFiles {
    param(
        [Parameter(Mandatory = $true)][string]$ProductionRoot,
        [Parameter(Mandatory = $true)][string]$TestrunRoot,
        [Parameter(Mandatory = $true)][string]$ManifestPath
    )

    $sharedPaths = [Collections.Generic.List[string]]::new()
    $testrunRootPrefix = $TestrunRoot.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    foreach ($testrunFile in Get-ChildItem -LiteralPath $TestrunRoot -Recurse -File) {
        if (-not $testrunFile.FullName.StartsWith($testrunRootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
            throw "测试服产物不在预期根目录内：$($testrunFile.FullName)"
        }
        $relativePath = $testrunFile.FullName.Substring($testrunRootPrefix.Length).Replace('\', '/')
        $productionFile = Join-Path $ProductionRoot $relativePath
        if (-not (Test-Path -LiteralPath $productionFile -PathType Leaf)) { continue }
        if ((Get-Item -LiteralPath $productionFile).Length -ne $testrunFile.Length) { continue }
        $productionHash = (Get-FileHash -LiteralPath $productionFile -Algorithm SHA256).Hash
        $testrunHash = (Get-FileHash -LiteralPath $testrunFile.FullName -Algorithm SHA256).Hash
        if ($productionHash -ne $testrunHash) { continue }
        Remove-Item -LiteralPath $testrunFile.FullName -Force
        $sharedPaths.Add($relativePath)
    }
    $sharedPaths.Sort([StringComparer]::Ordinal)
    $manifestText = if ($sharedPaths.Count -eq 0) { "" } else { ($sharedPaths -join "`n") + "`n" }
    [IO.File]::WriteAllText($ManifestPath, $manifestText, [Text.UTF8Encoding]::new($false))
    Write-Host "[L12 验证] 测试前端复用正式前端静态文件：$($sharedPaths.Count) 个"
}

function Test-CachedArtifact {
    param([Parameter(Mandatory = $true)][string]$ManifestPath)
    if (-not (Test-Path -LiteralPath $ManifestPath)) { return $false }
    try {
        $manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
        if (-not (Test-ExactJsonInteger -Value $manifest.schema -Expected 3)) { return $false }
        if ($manifest.commit -ne $commit) { return $false }
        if (-not (Test-ExactJsonInteger -Value $manifest.deploymentDrainProtocol -Expected 1) -or
            $manifest.requiresExternalStopPermit -isnot [bool] -or -not $manifest.requiresExternalStopPermit -or
            $manifest.runtimeDataCompatibility -ne "l12-runtime-v1") { return $false }
        if ([string]$manifest.runtimeSourceCompatibility -notmatch '^[a-f0-9]{64}$') { return $false }
        if ($manifest.cardAssetsHash -ne $cardAssetsHash) { return $false }
        $cachedReleaseBase = if ($manifest.PSObject.Properties['releaseBaseCommit']) { [string]$manifest.releaseBaseCommit } else { "" }
        $cachedNotesHash = if ($manifest.PSObject.Properties['playerReleaseNotesSha256']) { [string]$manifest.playerReleaseNotesSha256 } else { "" }
        if ($cachedReleaseBase -ne $effectiveReleaseBaseCommit) { return $false }
        if ($cachedNotesHash -ne $playerReleaseNotesSha256) { return $false }
        foreach ($entry in @(
            @{ Path = $manifest.releaseArchive; Hash = $manifest.releaseSha256 },
            @{ Path = $manifest.cardAssetsArchive; Hash = $manifest.cardAssetsSha256 }
        )) {
            if (-not (Test-Path -LiteralPath $entry.Path)) { return $false }
            if ((Get-FileHash -LiteralPath $entry.Path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $entry.Hash) { return $false }
        }
        return $true
    }
    catch { return $false }
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$cacheInitializer = Join-Path $PSScriptRoot "Initialize-L12BuildEnvironment.ps1"
$resolvedCacheRoot = & $cacheInitializer -CacheRoot $CacheRoot | Select-Object -Last 1
$OutputDirectory = Assert-L12GeneratedPath -Path $OutputDirectory -Purpose 'canonical release output'
$originalLocation = Get-Location
$stagingDirectory = $null
$frontendWorkspaceDirectory = $null
$frontendBuildDirectory = $null
$evidenceDirectory = $null
$trxOmittedForBudget = $false
$verificationSucceeded = $false
$suiteJobs = @{}
if ($ParallelQualification) { . (Join-Path $PSScriptRoot 'L12ReleaseSuites.ps1') }
$script:verificationTimings = [Collections.Generic.List[object]]::new()

try {
    Set-Location $repoRoot
    foreach ($commandName in @("git", "dotnet", "npm", "tar", "node")) { Require-Command $commandName }
    $pythonNames = if ([IO.Path]::DirectorySeparatorChar -eq '\') { @('python') } else { @('python3','python') }
    $pythonCommand = Get-Command -Name $pythonNames -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $pythonCommand) { throw '缺少 Python 命令，无法执行发布围栏回归。' }
    $pythonExecutable = $pythonCommand.Source
    $windowsHost = [IO.Path]::DirectorySeparatorChar -eq '\'
    $npmExecutable = 'npm'
    if ($windowsHost) {
        $npmCommand = Get-Command "npm.cmd" -ErrorAction SilentlyContinue
        $npmExecutable = if ($null -ne $npmCommand) { $npmCommand.Source } else { "npm" }
        # npm lifecycle scripts are launched by cmd.exe and need the real Node
        # installation on PATH, not only the PowerShell command shim.  Some
        # managed shells resolve npm.cmd but pass a shortened child PATH, which
        # makes `npm ci` pass while `npm run build` cannot find node/npm.
        $nodeCommand = @(Get-Command "node.exe" -CommandType Application -ErrorAction Stop |
            Where-Object { $_.Source -ieq 'C:\nodejs\node.exe' } |
            Select-Object -First 1)
        if ($nodeCommand.Count -eq 0) {
            $nodeCommand = @(Get-Command "node.exe" -CommandType Application -ErrorAction Stop | Select-Object -First 1)
        }
        $nodeCommand = $nodeCommand[0]
        $nodeDirectory = [IO.Path]::GetDirectoryName($nodeCommand.Source)
        if ([string]::IsNullOrWhiteSpace($nodeDirectory)) { throw '无法确定 Node.js 安装目录。' }
        $env:PATH = $nodeDirectory + [IO.Path]::PathSeparator + $env:PATH
    }
    $commit = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $commit -notmatch '^[0-9a-f]{40}$') { throw "无法读取当前提交" }
    Assert-CleanCommit -ExpectedCommit $commit -Operation "验证或复用发布包"
    Invoke-External node (Join-Path $repoRoot 'scripts/release-ledger.mjs') validate --repo $repoRoot
    Invoke-External node (Join-Path $repoRoot 'scripts/test-release-status.mjs')
    $CardAssetDirectory = (Resolve-Path -LiteralPath $CardAssetDirectory).Path
    $cardAssetManifestPath = Join-Path $CardAssetDirectory "card-assets.manifest.json"
    if (-not (Test-Path -LiteralPath $cardAssetManifestPath -PathType Leaf)) { throw "优化卡图目录缺少发布清单：$cardAssetManifestPath" }
    $cardAssetManifest = Get-Content -LiteralPath $cardAssetManifestPath -Raw -Encoding utf8 | ConvertFrom-Json
    if ($cardAssetManifest.schemaVersion -ne 3 -or -not $cardAssetManifest.complete -or $cardAssetManifest.cardCount -ne 371 -or
        $cardAssetManifest.playableCardCount -ne 329 -or $cardAssetManifest.presentationCardCount -ne 42 -or
        [string]$cardAssetManifest.assetVersion -notmatch '^[0-9a-f]{64}$') {
        throw "优化卡图发布清单必须为完整 schema v3（329 张可玩卡 + 42 张展示版本）内容寻址版本"
    }
    $cardAssetsHash = [string]$cardAssetManifest.assetVersion
    $catalogRoot = Join-Path $repoRoot '服务端WebSocket/TwelveLegions/Data'
    $catalogFiles = (@('cards.s1.json','cards.s2.json','cards.st.json','cards.s3.json','cards.ex02.json') | ForEach-Object { Join-Path $catalogRoot $_ }) -join ';'
    Invoke-External node (Join-Path $repoRoot 'opcgpro-vue/scripts/audit-l12-card-cdn.mjs') --root $CardAssetDirectory --catalog-files $catalogFiles --presentation-catalog (Join-Path $catalogRoot 'card-archive-assets.json')

    if ($IndependentCardArchive -and (Test-Path -LiteralPath $OutputDirectory)) {
        throw 'Independent CI artifacts require a fresh output root'
    }
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
    $artifactDirectory = Join-Path $OutputDirectory $commit
    New-Item -ItemType Directory -Path $artifactDirectory -Force | Out-Null
    $effectiveReleaseBaseCommit = ""
    $generatedPlayerRelease = Join-Path $artifactDirectory "generatedPlayerRelease.ts"
    if (-not [string]::IsNullOrWhiteSpace($ProductionBaseCommit)) {
        if ($ProductionBaseCommit -notmatch '^[0-9a-f]{40}$') { throw "正式服基线提交格式错误：$ProductionBaseCommit" }
        $effectiveReleaseBaseCommit = $ProductionBaseCommit.ToLowerInvariant()
        $releaseSummary = Join-Path $artifactDirectory "player-release-$effectiveReleaseBaseCommit-$commit.json"
        Invoke-External node (Join-Path $repoRoot 'scripts/release-ledger.mjs') release --repo $repoRoot `
            --from $effectiveReleaseBaseCommit --to $commit --output $generatedPlayerRelease --summary $releaseSummary
    }
    else {
        Copy-Item -LiteralPath ".\opcgpro-vue\src\l12\site\generatedPlayerRelease.ts" -Destination $generatedPlayerRelease -Force
    }
    $playerReleaseNotesSha256 = (Get-FileHash -LiteralPath $generatedPlayerRelease -Algorithm SHA256).Hash.ToLowerInvariant()
    $manifestPath = Join-Path $artifactDirectory "l12-release-$commit.json"
    # A cached archive was fully checked at creation, but exception expiry is
    # time-dependent and must never be bypassed by an unchanged commit hash.
    Assert-PerformanceExceptionsCurrent -RepositoryRoot $repoRoot
    $cachedArtifactValid = Test-CachedArtifact $manifestPath
    if (-not $Force -and $cachedArtifactValid) {
        Assert-CleanCommit -ExpectedCommit $commit -Operation "复用发布包"
        Write-Host "[L12 验证] 复用已验证提交产物：$commit"
        Write-Output $manifestPath
        exit 0
    }

    $verifierSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $stageCachePath = Join-Path $artifactDirectory "stage-cache.json"
    $stageBinding = Get-L12StageCacheBinding -Commit $commit `
        -ProductionBaseCommit $effectiveReleaseBaseCommit -CardAssetsHash $cardAssetsHash `
        -PlayerReleaseNotesSha256 $playerReleaseNotesSha256 -VerifierSha256 $verifierSha256
    # A present-but-invalid manifest is an explicit cache invalidation signal
    # (for example card-assets/base-commit drift); do not let an older stage
    # receipt turn that case back into a partial cache hit.
    $stageCache = if ($Force -or $NoReuseSuccessfulStages -or ((Test-Path -LiteralPath $manifestPath -PathType Leaf) -and -not $cachedArtifactValid)) {
        $null
    } else { Read-L12StageCache -Path $stageCachePath }

    $evidenceRoot = Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) "verification-evidence"
    $existingEvidenceBytes = Get-VerificationEvidenceBytes -EvidenceRoot $evidenceRoot
    $trxOmittedForBudget = $existingEvidenceBytes -ge $EvidenceBudgetBytes
    if ($trxOmittedForBudget) {
        Write-Warning "验证证据已有 $existingEvidenceBytes 字节，达到 $EvidenceBudgetBytes 字节预算；本轮继续完整门禁，但不新增可选逐用例 TRX。请人工治理 $evidenceRoot；失败和 PINNED 证据不会自动删除。"
    }
    $runId = "{0}-{1}" -f [DateTime]::UtcNow.ToString("yyyyMMddTHHmmssZ"), [Guid]::NewGuid().ToString('N')
    $evidenceDirectory = Join-Path (Join-Path $evidenceRoot $commit) $runId
    New-Item -ItemType Directory -Path $evidenceDirectory -Force | Out-Null
    Write-Host "[L12 验证] 本次阶段计时与 TRX 证据：$evidenceDirectory"

    if (Test-L12StageCacheEntry -Cache $stageCache -Stage 'rules' -Binding $stageBinding -ReceiptLabel 'rules') {
        Add-L12ReusedTiming -Stage 'rules'
    }
    elseif ($ParallelQualification) {
        $suiteJobs['rules'] = Start-L12SuiteJob $repoRoot $resolvedCacheRoot $evidenceDirectory 'rules' (Join-Path $repoRoot 'TwelveLegions.Tests/TwelveLegions.Tests.csproj') $trxOmittedForBudget
    }
    else {
        Write-Host "[L12 验证] 运行 L12 规则测试..."
        # Keep collections serial inside each process even for isolated suite jobs.
        $ruleTrxArguments = if ($trxOmittedForBudget) { @() } else { @("--logger", "trx;LogFileName=rules.trx", "--results-directory", $evidenceDirectory) }
        Invoke-TimedExternal "rules" dotnet test (Join-Path $repoRoot 'TwelveLegions.Tests/TwelveLegions.Tests.csproj') --configuration Release `
            @ruleTrxArguments '--' 'xUnit.ParallelizeTestCollections=false'
        Save-L12StageCache -Path $stageCachePath -Binding $stageBinding -Stage 'rules' -EvidenceDirectory $evidenceDirectory
        $stageCache = Read-L12StageCache -Path $stageCachePath
    }
    if (Test-L12StageCacheEntry -Cache $stageCache -Stage 'platform' -Binding $stageBinding -ReceiptLabel 'platform') {
        Add-L12ReusedTiming -Stage 'platform'
    }
    elseif ($ParallelQualification) {
        $suiteJobs['platform'] = Start-L12SuiteJob $repoRoot $resolvedCacheRoot $evidenceDirectory 'platform' (Join-Path $repoRoot 'TwelveLegions.Platform.Tests/TwelveLegions.Platform.Tests.csproj') $trxOmittedForBudget
    }
    else {
        Write-Host "[L12 验证] 运行平台持久化测试..."
        # 退役邮箱测试由项目文件显式排除；有效账号与隐私测试仍在平台套件中全量运行。
        $platformTrxArguments = if ($trxOmittedForBudget) { @() } else { @("--logger", "trx;LogFileName=platform.trx", "--results-directory", $evidenceDirectory) }
        Invoke-TimedExternal "platform" dotnet test (Join-Path $repoRoot 'TwelveLegions.Platform.Tests/TwelveLegions.Platform.Tests.csproj') --configuration Release `
            @platformTrxArguments '--' 'xUnit.ParallelizeTestCollections=false'
        Save-L12StageCache -Path $stageCachePath -Binding $stageBinding -Stage 'platform' -EvidenceDirectory $evidenceDirectory
    }
    Invoke-TimedExternal "deployment-drain-consumer" $pythonExecutable -B (Join-Path $repoRoot 'scripts/test-l12-deployment-drain-consumer.py')

    Write-Host "[L12 验证] 在隔离目录安装锁定依赖并构建前端..."
    $frontendSourceRoot = Join-Path $repoRoot "opcgpro-vue"
    $frontendWorkspaceDirectory = Join-Path $artifactDirectory "frontend-work-$([Guid]::NewGuid().ToString('N'))"
    $frontendBuildDirectory = Join-Path $frontendWorkspaceDirectory "opcgpro-vue"
    New-Item -ItemType Directory -Path $frontendBuildDirectory -Force | Out-Null
    $null = Copy-L12PlainDirectory -SourceRoot $frontendSourceRoot -DestinationRoot $frontendBuildDirectory `
        -ExcludedRelativeDirectories @('node_modules','dist','dist-testrun','public/cards')

    # 前端契约检查会读取仓库根级的网络冒烟脚本、服务端入口和发布脚本。
    # 隔离工作区必须保留相同的相对目录结构，避免构建依赖开发工作树。
    $contractFiles = @(
        @{ Source = ".github\workflows\verify-release.yml"; Target = ".github\workflows\verify-release.yml" },
        @{ Source = "ops\performance-budgets.json"; Target = "ops\performance-budgets.json" },
        @{ Source = "ops\performance-exceptions.json"; Target = "ops\performance-exceptions.json" },
        @{ Source = "scripts\verify-l12-change.ps1"; Target = "scripts\verify-l12-change.ps1" },
        @{ Source = "scripts\release-ledger.mjs"; Target = "scripts\release-ledger.mjs" },
        @{ Source = "scripts\ws-smoke.mjs"; Target = "scripts\ws-smoke.mjs" },
        @{ Source = "服务端WebSocket\TwelveLegions\L12WebSocketServer.cs"; Target = "服务端WebSocket\TwelveLegions\L12WebSocketServer.cs" },
        @{ Source = "ops\windows\Initialize-L12BuildEnvironment.ps1"; Target = "ops\windows\Initialize-L12BuildEnvironment.ps1" },
        @{ Source = "ops\windows\L12GeneratedStorage.ps1"; Target = "ops\windows\L12GeneratedStorage.ps1" },
        @{ Source = "ops\windows\L12PlainDirectoryCopy.ps1"; Target = "ops\windows\L12PlainDirectoryCopy.ps1" },
        @{ Source = "ops\windows\verify-l12.ps1"; Target = "ops\windows\verify-l12.ps1" },
        @{ Source = "ops\windows\verify-l12-testrun-performance.ps1"; Target = "ops\windows\verify-l12-testrun-performance.ps1" },
        @{ Source = "ops\windows\deploy-l12.ps1"; Target = "ops\windows\deploy-l12.ps1" },
        @{ Source = "ops\windows\L12DeployTarget.ps1"; Target = "ops\windows\L12DeployTarget.ps1" },
        @{ Source = "ops\server\deploy-l12-release.sh"; Target = "ops\server\deploy-l12-release.sh" },
        @{ Source = "ops\server\legion12-testrun.nginx"; Target = "ops\server\legion12-testrun.nginx" },
        @{ Source = "ops\server\legion12-testrun-http.nginx"; Target = "ops\server\legion12-testrun-http.nginx" },
        @{ Source = "ops\server\legion12-testrun-path.nginx"; Target = "ops\server\legion12-testrun-path.nginx" },
        @{ Source = "ops\server\nginx-l12-share-pages.conf"; Target = "ops\server\nginx-l12-share-pages.conf" },
        @{ Source = "ops\server\activate-l12-share-pages.sh"; Target = "ops\server\activate-l12-share-pages.sh" },
        @{ Source = "ops\server\activate-l12-web-assets.sh"; Target = "ops\server\activate-l12-web-assets.sh" },
        @{ Source = "ops\server\nginx-l12-web-assets.conf"; Target = "ops\server\nginx-l12-web-assets.conf" },
        @{ Source = "ops\server\nginx-l12-card-assets.conf"; Target = "ops\server\nginx-l12-card-assets.conf" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\cards.s1.json"; Target = "服务端WebSocket\TwelveLegions\Data\cards.s1.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\cards.s2.json"; Target = "服务端WebSocket\TwelveLegions\Data\cards.s2.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\cards.st.json"; Target = "服务端WebSocket\TwelveLegions\Data\cards.st.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\cards.s3.json"; Target = "服务端WebSocket\TwelveLegions\Data\cards.s3.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\cards.ex02.json"; Target = "服务端WebSocket\TwelveLegions\Data\cards.ex02.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\preset-decks.s1.json"; Target = "服务端WebSocket\TwelveLegions\Data\preset-decks.s1.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\preset-decks.s2.json"; Target = "服务端WebSocket\TwelveLegions\Data\preset-decks.s2.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\tutorial-decks.v1.json"; Target = "服务端WebSocket\TwelveLegions\Data\tutorial-decks.v1.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\morale-identities.json"; Target = "服务端WebSocket\TwelveLegions\Data\morale-identities.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\card-product-inclusions.json"; Target = "服务端WebSocket\TwelveLegions\Data\card-product-inclusions.json" },
        @{ Source = "服务端WebSocket\TwelveLegions\Data\card-archive-assets.json"; Target = "服务端WebSocket\TwelveLegions\Data\card-archive-assets.json" },
        @{ Source = "TwelveLegions.Platform.Tests\PublicDeckMatchBindingTests.cs"; Target = "TwelveLegions.Platform.Tests\PublicDeckMatchBindingTests.cs" },
        @{ Source = "TwelveLegions.Platform.Tests\RankedAnalyticsRangeTests.cs"; Target = "TwelveLegions.Platform.Tests\RankedAnalyticsRangeTests.cs" },
        @{ Source = "ops\windows\Get-L12BugQueue.ps1"; Target = "ops\windows\Get-L12BugQueue.ps1" },
        # The typography/terminology guard reads this glossary from docs/, so the isolated
        # build needs it or the whole frontend gate stops on a missing file.
        @{ Source = "docs\l12\术语表.json"; Target = "docs\l12\术语表.json" }
    )
    foreach ($contractFile in $contractFiles) {
        $targetPath = Join-Path $frontendWorkspaceDirectory $contractFile.Target
        New-Item -ItemType Directory -Path (Split-Path -Parent $targetPath) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $repoRoot $contractFile.Source) -Destination $targetPath -Force
    }
    # Active QA is source, not a generated acceptance artifact. Reuse its single
    # catalog in the isolated build rather than maintaining another partial list.
    $qaSourceManifest = Join-Path $repoRoot 'ops/qa/toolchain-sources.json'
    $qaSources = Get-Content -LiteralPath $qaSourceManifest -Raw -Encoding utf8 | ConvertFrom-Json
    if ($qaSources.schema -ne 1 -or $qaSources.formalMutationsAllowed -ne $false) { throw 'Invalid active QA source catalog' }
    foreach ($relative in @($qaSources.sources) + @('ops/qa/toolchain-sources.json')) {
        if ($relative -match '\\|(^|/)\.\.?(/|$)|^[A-Za-z]:|^/' -or
            ($relative -notmatch '^(opcgpro-vue/scripts/|ops/qa/|scripts/lib/l12-pressure-checkpoint\.mjs$)')) {
            throw "QA source path escapes its catalog: $relative"
        }
        $targetPath = Join-Path $frontendWorkspaceDirectory $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $targetPath) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $repoRoot $relative) -Destination $targetPath -Force
    }
    Copy-Item -LiteralPath (Join-Path $repoRoot "release-ledger") `
        -Destination (Join-Path $frontendWorkspaceDirectory "release-ledger") -Recurse -Force
    Copy-Item -LiteralPath $generatedPlayerRelease `
        -Destination (Join-Path $frontendBuildDirectory "src\l12\site\generatedPlayerRelease.ts") -Force
    # UI 的玩家文案门禁会全量扫描服务端 Prompt 协议值；隔离构建必须复制全部 C# 定义，
    # 否则门禁会因为缺文件失败，或只扫描局部文件而产生“缺失标签为 0”的假阳性。
    $isolatedServerSourceRoot = Join-Path $frontendWorkspaceDirectory "服务端WebSocket\TwelveLegions"
    New-Item -ItemType Directory -Path $isolatedServerSourceRoot -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $repoRoot "服务端WebSocket\TwelveLegions") -File -Filter "*.cs" |
        Copy-Item -Destination $isolatedServerSourceRoot -Force
    Push-Location $frontendBuildDirectory
    $previousNpmScriptShell = $env:npm_config_script_shell
    # The isolated package below uses absolute npm/node paths. Do not inherit
    # a host-provided npm_config_script_shell: managed shells may point it at a
    # wrapper that exits with a non-Windows status before the first script.
    $env:npm_config_script_shell = $null
    try {
        Invoke-TimedExternal "frontend-npm-ci" $npmExecutable ci --prefer-offline --no-audit
        # Keep the source package scripts byte-for-byte unchanged for their
        # contract checks. In the isolated copy only, prefix build with a
        # PATH assignment so nested `npm run`/`node` commands survive a host
        # cmd.exe that drops PATH while spawning child scripts.
        $isolatedPackageJson = Join-Path $frontendBuildDirectory 'package.json'
        $isolatedPackage = Get-Content -LiteralPath $isolatedPackageJson -Raw -Encoding utf8 | ConvertFrom-Json
        if ($null -eq $isolatedPackage.scripts -or [string]::IsNullOrWhiteSpace([string]$isolatedPackage.scripts.build)) {
            throw '隔离前端 package.json 缺少 build 脚本。'
        }
        if ($windowsHost) {
            $buildScript = [string]$isolatedPackage.scripts.build
            $gitCommand = Get-Command 'git.exe' -CommandType Application -ErrorAction Stop | Select-Object -First 1
            $gitDirectory = [IO.Path]::GetDirectoryName($gitCommand.Source)
            $pythonDirectory = [IO.Path]::GetDirectoryName($pythonExecutable)
            $nodeBinDirectory = Join-Path $frontendBuildDirectory 'node_modules\.bin'
            $pathPrefix = 'set "PATH=' + $nodeDirectory + ';' + $nodeBinDirectory + ';' + $gitDirectory + ';' + $pythonDirectory + ';C:\Windows\System32;C:\Windows" && '
            if (-not $buildScript.StartsWith('set "PATH=', [StringComparison]::OrdinalIgnoreCase)) {
                $isolatedPackage.scripts.build = $pathPrefix + $buildScript
                # Node/Vite reads this generated manifest directly; Windows PowerShell's
                # `utf8` encoding adds a BOM that makes package/PostCSS JSON parsing fail.
                $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
                [System.IO.File]::WriteAllText($isolatedPackageJson, ($isolatedPackage | ConvertTo-Json -Depth 30), $utf8NoBom)
            }
        }
        $previousClientRelease = $env:VITE_APP_VERSION
        $previousQaSourceRepo = $env:L12_QA_SOURCE_REPO
        $previousQaSourceCommit = $env:L12_QA_SOURCE_COMMIT
        try {
            $env:VITE_APP_VERSION = $commit
            $env:L12_QA_SOURCE_REPO = $repoRoot
            $env:L12_QA_SOURCE_COMMIT = $commit
            Invoke-TimedExternal "frontend-build" $npmExecutable run build
        }
        finally {
            $env:VITE_APP_VERSION = $previousClientRelease
            $env:L12_QA_SOURCE_REPO = $previousQaSourceRepo
            $env:L12_QA_SOURCE_COMMIT = $previousQaSourceCommit
        }
    }
    finally {
        $env:npm_config_script_shell = $previousNpmScriptShell
        Pop-Location
    }

    # Hold package assembly until every isolated job has a supervised pass receipt.
    if ($suiteJobs.Count) {
        Wait-L12SuiteJobs -Jobs $suiteJobs -Evidence $evidenceDirectory -Binding $stageBinding -CachePath $stageCachePath -Timings $script:verificationTimings
    }

    $stagingDirectory = Join-Path $artifactDirectory "staging-$([Guid]::NewGuid().ToString('N'))"
    $releaseRoot = Join-Path $stagingDirectory "release"
    $webRoot = Join-Path $releaseRoot "opcgpro-vue\dist"
    $testrunWebRoot = Join-Path $releaseRoot "opcgpro-vue\dist-testrun"
    $publishRoot = Join-Path $releaseRoot "publish"
    $scriptsRoot = Join-Path $releaseRoot "scripts"
    New-Item -ItemType Directory -Path $webRoot, $testrunWebRoot, $publishRoot, $scriptsRoot -Force | Out-Null

    Write-Host "[L12 验证] 生成服务器兼容的框架依赖发布产物..."
    Invoke-TimedExternal "server-restore" dotnet restore (Join-Path $repoRoot '服务端WebSocket/GrandUMIServer.csproj') --ignore-failed-sources
    Invoke-TimedExternal "server-publish" dotnet publish (Join-Path $repoRoot '服务端WebSocket/GrandUMIServer.csproj') `
        --configuration Release --self-contained false --output $publishRoot --no-restore
    $nativeRuntimesRoot = Join-Path $publishRoot "runtimes"
    if (-not (Test-Path -LiteralPath (Join-Path $nativeRuntimesRoot "linux-x64"))) {
        throw "发布产物缺少 linux-x64 原生依赖"
    }
    Get-ChildItem -LiteralPath $nativeRuntimesRoot -Directory |
        Where-Object Name -ne "linux-x64" |
        Remove-Item -Recurse -Force
    Get-ChildItem -LiteralPath (Join-Path $nativeRuntimesRoot "linux-x64") -Recurse -Filter "*.a" |
        Remove-Item -Force

    $backendGitTree = (& git rev-parse "${commit}:服务端WebSocket").Trim()
    if ($LASTEXITCODE -ne 0 -or $backendGitTree -notmatch '^[a-f0-9]{40}$') {
        throw "无法把 runtime 兼容证明绑定到已验证提交的后台 Git subtree。"
    }
    $rootBuildConfiguration = [Collections.Generic.List[object]]::new()
    foreach ($relativePath in @('Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props', 'global.json', 'NuGet.Config')) {
        $configurationPath = Join-Path $repoRoot $relativePath
        if (-not (Test-Path -LiteralPath $configurationPath -PathType Leaf)) { continue }
        $configurationItem = Get-Item -LiteralPath $configurationPath -Force
        if ($configurationItem.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "根级构建/SDK 配置不是普通文件：$relativePath"
        }
        $rootBuildConfiguration.Add([ordered]@{
            path = $relativePath.Replace('\', '/')
            sha256 = (Get-FileHash -LiteralPath $configurationPath -Algorithm SHA256).Hash.ToLowerInvariant()
        })
    }
    $publishDepsPath = Join-Path $publishRoot 'GrandUMIServer.deps.json'
    if (-not (Test-Path -LiteralPath $publishDepsPath -PathType Leaf) -or
        ((Get-Item -LiteralPath $publishDepsPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "实际 publish 缺少普通 GrandUMIServer.deps.json，无法生成 runtime 兼容证明。"
    }
    $runtimeCompatibilityEvidence = [ordered]@{
        schema = 1
        backendGitTree = $backendGitTree
        rootBuildConfiguration = @($rootBuildConfiguration)
        publishDepsSha256 = (Get-FileHash -LiteralPath $publishDepsPath -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    $runtimeSourceCompatibility = Get-TextSha256 `
        ($runtimeCompatibilityEvidence | ConvertTo-Json -Depth 6 -Compress)

    Write-Host "[L12 验证] 汇总前端运行产物（卡图单独缓存）..."
    $frontendDistRoot = (Resolve-Path (Join-Path $frontendBuildDirectory "dist")).Path
    $frontendCardsRoot = Join-Path $frontendDistRoot "cards"
    $frontendTestrunDistRoot = (Resolve-Path (Join-Path $frontendBuildDirectory "dist-testrun")).Path
    $frontendTestrunCardsRoot = Join-Path $frontendTestrunDistRoot "cards"
    $null = Copy-L12PlainDirectory -SourceRoot $frontendDistRoot -DestinationRoot $webRoot -ExcludedRelativeDirectories @('cards')
    $null = Copy-L12PlainDirectory -SourceRoot $frontendTestrunDistRoot -DestinationRoot $testrunWebRoot -ExcludedRelativeDirectories @('cards')
    if (Test-Path -LiteralPath (Join-Path $webRoot "cards")) {
        throw "运行包错误包含卡图目录"
    }
    if (Test-Path -LiteralPath (Join-Path $webRoot "card-assets")) {
        throw "运行包错误包含优化卡图目录"
    }
    if (Test-Path -LiteralPath (Join-Path $testrunWebRoot "cards")) {
        throw "测试服运行包错误包含卡图目录"
    }
    if (Test-Path -LiteralPath (Join-Path $testrunWebRoot "card-assets")) {
        throw "测试服运行包错误包含优化卡图目录"
    }
    Remove-DuplicateTestrunFiles `
        -ProductionRoot $webRoot `
        -TestrunRoot $testrunWebRoot `
        -ManifestPath (Join-Path $releaseRoot "opcgpro-vue\testrun-shared-files.txt")
    Copy-Item ".\scripts\ws-smoke.mjs" (Join-Path $scriptsRoot "ws-smoke.mjs") -Force
    [IO.File]::WriteAllText((Join-Path $releaseRoot ".deployment-commit"), $commit, [Text.UTF8Encoding]::new($false))
    $deploymentCapability = [ordered]@{
        schema = 1
        protocolVersion = 1
        requiresExternalStopPermit = $true
        runtimeDataCompatibility = "l12-runtime-v1"
        runtimeSourceCompatibility = $runtimeSourceCompatibility
        commit = $commit
    } | ConvertTo-Json -Compress
    [IO.File]::WriteAllText(
        (Join-Path $releaseRoot ".deployment-drain-capability.json"),
        $deploymentCapability + "`n",
        [Text.UTF8Encoding]::new($false))

    $releaseArchive = Join-Path $artifactDirectory "l12-release-$commit.tar.gz"
    if (Test-Path -LiteralPath $releaseArchive) { Remove-Item -LiteralPath $releaseArchive -Force }
    Invoke-TimedExternal "release-archive" tar -czf $releaseArchive -C $releaseRoot .
    if ((Get-Item -LiteralPath $releaseArchive).Length -gt 150MB) {
        throw "不含卡图的运行包异常大于 150MB，请检查发布内容是否混入多平台原生库或运行数据"
    }

    $releaseSha256 = (Get-FileHash -LiteralPath $releaseArchive -Algorithm SHA256).Hash.ToLowerInvariant()
    # Both archives belong to the same commit directory: the deploy scripts resolve the card-asset
    # archive next to the manifest, so writing it one level up produced a manifest that pointed at a
    # file no deployer could find.
    $cardAssetsArchive = Join-Path $artifactDirectory "l12-card-assets-$cardAssetsHash.tar.gz"
    $cardArchiveOptions = @()
    if ($IndependentCardArchive) { $cardArchiveOptions += '-IndependentCopy' }
    Invoke-TimedExternal "card-assets-archive" pwsh -NoProfile -File (Join-Path $PSScriptRoot "New-L12CardArchive.ps1") `
        -Source $CardAssetDirectory -Cache (Join-Path $env:L12_DEPENDENCY_CACHE 'card-archive-v1') `
        -Destination $cardAssetsArchive -AssetVersion $cardAssetsHash @cardArchiveOptions
    $cardAssetsSha256 = (Get-FileHash -LiteralPath $cardAssetsArchive -Algorithm SHA256).Hash.ToLowerInvariant()
    # A manifest is only useful if both archives exist where it says they do; assert it here instead
    # of letting a deployer discover a dangling path after a 25-minute package run.
    foreach ($entry in @(
        @{ Path = $releaseArchive; Hash = $releaseSha256 },
        @{ Path = $cardAssetsArchive; Hash = $cardAssetsSha256 })) {
        if (-not (Test-Path -LiteralPath $entry.Path -PathType Leaf)) {
            throw "发布包归档缺失，清单不可用：$($entry.Path)"
        }
        if ((Get-FileHash -LiteralPath $entry.Path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $entry.Hash) {
            throw "发布包归档哈希与清单不一致：$($entry.Path)"
        }
    }
    Assert-CleanCommit -ExpectedCommit $commit -Operation "写入发布包清单"
    [ordered]@{
        schema = 3
        commit = $commit
        deploymentDrainProtocol = 1
        requiresExternalStopPermit = $true
        runtimeDataCompatibility = "l12-runtime-v1"
        runtimeSourceCompatibility = $runtimeSourceCompatibility
        generatedAt = [DateTimeOffset]::UtcNow.ToString("O")
        releaseArchive = $releaseArchive
        releaseSha256 = $releaseSha256
        cardAssetsHash = $cardAssetsHash
        cardAssetsArchive = $cardAssetsArchive
        cardAssetsSha256 = $cardAssetsSha256
        releaseBaseCommit = $effectiveReleaseBaseCommit
        playerReleaseNotesSha256 = $playerReleaseNotesSha256
    } | ConvertTo-Json | Set-Content -LiteralPath $manifestPath -Encoding utf8

    $verificationSucceeded = $true
    Write-Host "[L12 验证] 完整验证与发布包构建通过：$commit"
    Write-Output $manifestPath
}
finally {
    foreach ($job in $suiteJobs.Values) {
        # If a front-end check failed, let supervised suites finish before cleaning up.
        $null = Wait-Job -Job $job
        Remove-Job -Job $job
    }
    Set-Location $originalLocation
    if ($null -ne $evidenceDirectory -and (Test-Path -LiteralPath $evidenceDirectory -PathType Container)) {
        try {
            [ordered]@{
                schema = 1
                commit = $commit
                completedAtUtc = [DateTimeOffset]::UtcNow.ToString("O")
                status = if ($verificationSucceeded) { "success" } else { "failure" }
                trxOmittedForBudget = $trxOmittedForBudget
                stages = @($script:verificationTimings)
            } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $evidenceDirectory "timings.json") -Encoding utf8
        }
        catch { Write-Warning "无法写入验证阶段计时证据：$($_.Exception.Message)" }
    }
    if ($null -ne $frontendWorkspaceDirectory -and (Test-Path -LiteralPath $frontendWorkspaceDirectory)) {
        $resolvedFrontendBuild = (Resolve-Path -LiteralPath $frontendWorkspaceDirectory).Path
        $resolvedOutputRoot = (Resolve-Path -LiteralPath $OutputDirectory).Path
        if (-not $resolvedFrontendBuild.StartsWith($resolvedOutputRoot, [StringComparison]::OrdinalIgnoreCase)) {
            throw "拒绝清理输出目录以外的前端构建目录：$resolvedFrontendBuild"
        }
        Remove-Item -LiteralPath $resolvedFrontendBuild -Recurse -Force
    }
    if ($null -ne $stagingDirectory -and (Test-Path -LiteralPath $stagingDirectory)) {
        Remove-Item -LiteralPath $stagingDirectory -Recurse -Force
    }
}
