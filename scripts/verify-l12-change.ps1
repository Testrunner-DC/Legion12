[CmdletBinding()]
param(
    [ValidateSet("Focused", "Batch", "Release")]
    [string]$Level = "Focused",
    [string[]]$ChangedPaths = @(),
    [string]$CacheRoot = "",
    [string]$ProductionBaseCommit = "",
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest
$script:paths = @()
$script:readBoundariesChecked = $false

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$originalLocation = Get-Location
. (Join-Path $PSScriptRoot 'lib/l12-test-storage.ps1')

function Invoke-Checked {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][string]$Executable,
        [Parameter(Mandatory = $true)][string[]]$Arguments,
        [string]$WorkingDirectory = $repoRoot
    )
    $isolatedBuild = $null
    # Only an explicitly selected local Batch workspace owns these outputs.
    # A new path per suite keeps both success receipts independently verifiable.
    if ($Level -eq 'Batch' -and $Executable -eq 'dotnet' -and $Arguments.Count -eq 6 -and
        $Arguments[0] -eq 'test' -and $Arguments[1] -match '(^|[\\/])TwelveLegions(\.Platform)?\.Tests\.csproj$' -and
        $Arguments[2] -eq '--configuration' -and $Arguments[3] -eq 'Release' -and $Arguments[4] -eq '--' -and
        [IO.Path]::DirectorySeparatorChar -eq '\' -and $CacheRoot -and
        !$env:ArtifactsPath -and !$env:UseArtifactsOutput -and !$env:BaseOutputPath -and !$env:BaseIntermediateOutputPath -and !$env:OutDir) {
        $work = [IO.Path]::GetFullPath($CacheRoot).TrimEnd('\')
        if ($work -match '^D:\\GPT\\Legion12\\cache\\primary\\[a-z0-9_-]{1,32}$' -and
            (Split-Path $work -Leaf) -notin 'q','bin','obj','artifacts','release','dependencies','nuget','npm','tools','test-temp','temp','t','node_modules','test-evidence') {
            $build = Join-Path $work ('batch-' + [guid]::NewGuid().ToString('N'))
            if (!$DryRun) {
                . (Join-Path $repoRoot 'ops/windows/L12GeneratedStorage.ps1')
                if ($work -ine $env:L12_WORK_CACHE.TrimEnd('\') -or (Assert-L12GeneratedPath $build) -ine $build -or
                    (Test-Path -LiteralPath $build)) { throw 'Unsafe or reused Batch output' }
                Assert-L12PlainTestPath $build
            }
            $isolatedBuild = $build
            $Arguments = $Arguments[0..3] + @('--artifacts-path',$build) + $Arguments[4..5]
        }
    }
    Write-Host "[L12 $Level] $Label"
    Write-Host "  $Executable $($Arguments -join ' ')"
    if ($DryRun) { return }
    Push-Location $WorkingDirectory
    try {
        if ($Executable -eq 'dotnet' -and $Arguments[0] -eq 'test') {
            Invoke-L12TestRun -Executable $Executable -Arguments $Arguments -Label $Label `
                -TemporaryBase (Join-Path $env:L12_WORK_CACHE 'test-temp') -EvidenceBase (Join-Path $env:L12_WORK_CACHE 'test-evidence')
            if ($isolatedBuild -and !$script:readBoundariesChecked) {
                # Analyze one server compilation per local isolated Batch, using
                # its exact SDK references in a fresh PowerShell Roslyn host.
                $report = Join-Path $repoRoot 'scripts/report-l12-type-dependencies.ps1'
                & (Join-Path $PSHOME 'pwsh.exe') -NoProfile -File $report -BuildRoot $isolatedBuild -SummaryOnly
                if ($LASTEXITCODE -ne 0) { throw 'Server read dependency checks failed' }
                $script:readBoundariesChecked = $true
            }
            return
        }
        & $Executable @Arguments
        if ($LASTEXITCODE -ne 0) { throw "$Label failed with exit code $LASTEXITCODE" }
    }
    finally { Pop-Location }
}

function Invoke-CheckedPowerShellScript {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][string]$ScriptPath,
        [hashtable]$NamedArguments = @{},
        [string]$WorkingDirectory = $repoRoot
    )
    $renderedArguments = @($NamedArguments.GetEnumerator() | Sort-Object Key | ForEach-Object {
        "-$($_.Key) $($_.Value)"
    }) -join ' '
    Write-Host "[L12 $Level] $Label"
    Write-Host "  & $ScriptPath $renderedArguments"
    if ($DryRun) { return }
    Push-Location $WorkingDirectory
    try {
        & $ScriptPath @NamedArguments
        if (-not $?) { throw "$Label failed" }
    }
    finally { Pop-Location }
}

function Test-AnyPath {
    param([string[]]$Patterns)
    foreach ($path in $script:paths) {
        foreach ($pattern in $Patterns) {
            if ($path -match $pattern) { return $true }
        }
    }
    return $false
}

function Get-GitChangedPathStatus {
    $statusLines = @(& git '-c' 'core.quotepath=false' 'status' '--porcelain=v1' '--untracked-files=all')
    if ($LASTEXITCODE -ne 0) { throw "Unable to read changed paths from Git" }
    return $statusLines
}

function Get-HeadChangedPaths {
    $headPaths = @(& git '-c' 'core.quotepath=false' 'diff-tree' '--root' '--no-commit-id' '--name-only' '-r' '-m' '--first-parent' 'HEAD')
    if ($LASTEXITCODE -ne 0) { throw "Unable to read changed paths from HEAD" }
    return @($headPaths | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
}

try {
    Set-Location $repoRoot
    if ($ProductionBaseCommit.Length -gt 0) {
        if ($Level -ne "Release") { throw "ProductionBaseCommit 仅可用于提交级 Release 验证。" }
        if ($ProductionBaseCommit -notmatch '^[0-9a-fA-F]{40}$') { throw "ProductionBaseCommit 必须为完整 40 位提交 SHA。" }
    }
    if ($Level -eq "Release" -and -not $DryRun) {
        $releaseDirtyPaths = @(Get-GitChangedPathStatus)
        if ($releaseDirtyPaths.Count -gt 0) {
            throw "Release verification requires a clean committed tree; commit or otherwise preserve local changes first."
        }
    }
    $cacheInitializer = Join-Path $repoRoot "ops\windows\Initialize-L12BuildEnvironment.ps1"
    if (-not $DryRun) {
        & $cacheInitializer -CacheRoot $CacheRoot | Out-Null
        if (-not $?) { throw "Build cache initialization failed" }
    }

    if ($ChangedPaths.Count -gt 0) {
        $script:paths = @($ChangedPaths | ForEach-Object { $_.Replace("\", "/") } | Sort-Object -Unique)
    }
    else {
        # 中文路径若沿用 Git 默认 quotepath，会被转义成八进制字符串，导致后端与
        # 平台变更无法命中门禁规则。统一从 porcelain 状态读取已暂存、未暂存及
        # 未跟踪文件，避免多次 Git 调用在 Windows PowerShell 5 下丢失前两次输出。
        $script:paths = @()
        $statusLines = @(Get-GitChangedPathStatus)
        foreach ($statusLine in $statusLines) {
            if (-not $statusLine -or $statusLine.Length -le 3) { continue }
            $path = $statusLine.Substring(3)
            if ($path.Contains(" -> ")) { $path = $path.Substring($path.LastIndexOf(" -> ") + 4) }
            $script:paths += $path.Replace("\", "/")
        }
        # Release is intentionally restricted to a clean commit. In that state the
        # porcelain list is empty, so classify HEAD itself to retain every targeted
        # declaration, atomic, workflow, storage, and configuration audit.
        if ($Level -eq "Release" -and $statusLines.Count -eq 0) {
            $script:paths = @(Get-HeadChangedPaths | ForEach-Object { $_.Replace("\", "/") })
        }
        $script:paths = @($script:paths | Sort-Object -Unique)
    }

    Write-Host "[L12 $Level] Changed files: $($script:paths.Count)"
    $script:paths | ForEach-Object { Write-Host "  $_" }

    Invoke-Checked "P0-P4 architecture exit lock" "node" @((Join-Path $repoRoot "scripts\check-l12-architecture-lock.mjs"))
    Invoke-Checked "Card face projection contract" "node" @((Join-Path $repoRoot "scripts\check-l12-card-face-contract.mjs"))
    Invoke-Checked "Structured logging facade (C4b)" "node" @((Join-Path $repoRoot "scripts\check-l12-console-facade.mjs"))
    Invoke-CheckedPowerShellScript "P1 kernel dependency boundary" `
        (Join-Path $repoRoot "scripts\test-l12-core-architecture-boundaries.ps1")

    $configChanged = Test-AnyPath @('^\.codex/', '(^|/)AGENTS\.md$', '^scripts/verify-l12-change\.ps1$', '^scripts/verify-l12-codex-routing\.ps1$', '^docs/(TASK-LEDGER|CHANGE-BATCH-WORKFLOW|REGRESSION-FIXTURES)\.md$')
    $runtimeEvidenceChanged = Test-AnyPath @('^scripts/lib/l12-card-runtime-evidence\.ps1$', '^scripts/test-l12-card-runtime-evidence\.ps1$', '^scripts/export-l12-card-effect-review-matrix\.ps1$')
    $publicActiveChanged = Test-AnyPath @(
        '^scripts/test-l12-public-active-declarations\.ps1$',
        '(^|/)L12PublicActiveEffectPlans\.cs$',
        '(^|/)L12CompositeEffectPlans\.cs$',
        '(^|/)L12RuleKernelIntegration\.cs$',
        '(^|/)L12S1FactionEffects\.cs$',
        '(^|/)L12S2RemainingEffects\.cs$'
    )
    $publicTriggerChanged = Test-AnyPath @(
        '^scripts/test-l12-public-trigger-declarations\.ps1$',
        '^scripts/test-l12-private-zone-summon-transactions\.ps1$',
        '(^|/)L12PublicTriggerEffectPlans\.cs$',
        '(^|/)L12TrialAdvanceEffectPlans\.cs$',
        '(^|/)L12RuleKernelIntegration\.cs$',
        '(^|/)L12S1FactionEffects\.cs$',
        '(^|/)L12S1ExtendedEffects\.cs$',
        '(^|/)L12S2CounterTactics\.cs$',
        '(^|/)L12S2FactionEffects\.cs$',
        '(^|/)L12S2RemainingEffects\.cs$'
    )
    $publicResponseChanged = Test-AnyPath @(
        '^scripts/test-l12-public-response-declarations\.ps1$',
        '(^|/)L12PublicResponseEffectPlans\.cs$',
        '(^|/)L12CompositeEffectPlans\.cs$',
        '(^|/)L12PromptsAndSetup\.cs$',
        '(^|/)L12PublicTriggerEffectPlans\.cs$',
        '(^|/)L12RuleKernelIntegration\.cs$',
        '(^|/)L12S1ExtendedEffects\.cs$',
        '(^|/)L12S2CounterTactics\.cs$'
    )
    $publicHandPlayChanged = Test-AnyPath @(
        '^scripts/test-l12-hand-play-declarations\.ps1$',
        '^scripts/test-l12-effect-generated-play-transactions\.ps1$',
        '(^|/)L12Actions\.cs$',
        '(^|/)L12CompositeEffectPlans\.cs$',
        '(^|/)L12EffectGeneratedPlay\.cs$',
        '(^|/)L12PromptsAndSetup\.cs$',
        '(^|/)L12RuleKernelIntegration\.cs$',
        '(^|/)L12S1ExtendedEffects\.cs$',
        '(^|/)L12S1FactionEffects\.cs$',
        '(^|/)L12S2UniversalEffects\.cs$'
    )
    $backendChanged = $runtimeEvidenceChanged -or $publicActiveChanged -or $publicTriggerChanged -or $publicResponseChanged -or $publicHandPlayChanged -or (Test-AnyPath @('^TwelveLegions\.Tests/', '^scripts/(audit-l12-atomic-effects|export-l12-legacy-effect-inventory|migrate-l12-card-cases-to-atomic-routes|test-l12-st-effect-audit)'))
    $platformChanged = Test-AnyPath @('^TwelveLegions\.Platform\.Tests/')
    $frontendChanged = Test-AnyPath @('^opcgpro-vue/', '^scripts/(ws-smoke|ws-ui-peer)')
    $cardEffectChanged = $runtimeEvidenceChanged -or $publicActiveChanged -or $publicTriggerChanged -or $publicResponseChanged -or $publicHandPlayChanged -or (Test-AnyPath @('^TwelveLegions\.Tests/'))
    $testStorageChanged = Test-AnyPath @('^scripts/(lib/l12-test-storage|test-l12-test-storage|invoke-l12-tests)\.ps1$', '^scripts/lib/TestStorageIsolationTests\.cs$', '^ops/windows/Initialize-L12BuildEnvironment\.ps1$')
    $nativeCopiesChanged = Test-AnyPath @('^scripts/(Invoke-L12NativeCopies|test-l12-native-copies)\.ps1$', '^scripts/(lib/l12-native-copies|test-l12-native-copies|test-l12-native-policy)\.py$', '^scripts/lib/l12-native-copies\.ps1$', '^scripts/lib/l12_native_policy\.py$')
    $workflowChanged = $testStorageChanged -or (Test-AnyPath @('^\.github/workflows/verify-release\.yml$', '^ops/ci/', '^scripts/(check-l12-architecture-lock\.mjs|verify-l12-github-workflow\.ps1|test-ci-release-entry\.mjs)$'))
    if (Test-AnyPath @('^scripts/(report-l12-type-dependencies|lib/l12-history-dependencies)\.ps1$', '^scripts/lib/L12TypeDependencies\.cs$')) {
        $platformChanged = $true
    }
    if ($testStorageChanged) { $backendChanged=$true; $platformChanged=$true }
    $storageChanged = Test-AnyPath @('^scripts/(audit-l12-storage|clean-l12-generated|test-l12-cleanup|test-l12-storage-audit)\.ps1$', '^ops/windows/(watch-l12-network|finalize-l12-codex-session-move)\.ps1$', '^docs/STORAGE-(GOVERNANCE|MAINTENANCE)\.md$')
    $releaseGateChanged = Test-AnyPath @('^ops/windows/verify-l12\.ps1$', '^ops/windows/deploy-l12\.ps1$', '^scripts/verify-l12-change\.ps1$', '^scripts/test-l12-release-gate\.ps1$', '^scripts/(release-ledger|test-release-ledger|release-status|test-release-status)\.mjs$', '^release-ledger/', '^scripts/verify-l12-doc-ledger\.ps1$', '^docs/l12/DOC-LEDGER-BASELINE\.json$')
    # ops/server nginx 片段与激活脚本由发布工具随包安装并作用于生产站点，
    # 改它们与改发布脚本同险，必须同样重跑部署行为套件。
    $deploymentBehaviorChanged = Test-AnyPath @('^ops/windows/(deploy-l12(-production)?|deploy-l12-testrun|L12DeployTarget)\.ps1$', '^ops/server/(deploy-l12-release\.sh|verify-l12-health\.mjs|verify-l12-runtime-backup\.py|l12-deployment-drain-consumer\.py)$', '^ops/server/(nginx-l12-[^/]+\.conf|activate-l12-[^/]+\.sh)$', '^scripts/(test-l12-deploy-behavior|verify-l12-change)\.ps1$', '^scripts/test-l12-(runtime-backup|deployment-drain-consumer)\.py$')
    $testrunDeploymentChanged = Test-AnyPath @('^ops/server/deploy-l12-testrun-release\.sh$', '^ops/server/(legion12-testrun[^/]*\.nginx|activate-l12-testrun-[^/]+\.sh)$', '^scripts/(test-l12-testrun-deploy-behavior|verify-l12-change)\.ps1$')
    # 赛事演练脚本的契约只在真跑时暴露，所以它的回归必须在脚本自身变更时必跑。
    $rehearsalScriptChanged = Test-AnyPath @('^scripts/(rehearsal-tournament|test-rehearsal-tournament)\.mjs$')
    # 登记条目/结构文档自身的改动必须触发台账门禁，否则新增条目的前向 schema 没有人查（D5 二期）。
    $documentationChanged = Test-AnyPath @('^docs/(BUGFIX-REGISTRY|TASK-LEDGER)\.md$', '^docs/l12/DOC-ENTRY-SCHEMA\.md$', '^scripts/test-l12-doc-ledger-schema\.ps1$')

    # Non-ASCII service paths are classified by their filename. Unknown shared
    # server sources intentionally exercise both suites rather than silently
    # skipping the dedicated platform gate.
    foreach ($path in $script:paths) {
        if (-not $path.EndsWith(".cs", [StringComparison]::OrdinalIgnoreCase)) { continue }
        if ($path -eq 'scripts/lib/TestStorageIsolationTests.cs') { continue } # Both full suites selected above; no card semantics changed.
        if ($path -match '^TwelveLegions\.Tests/') { continue }
        if ($path -match '^TwelveLegions\.Platform\.Tests/') { continue }
        $filename = [IO.Path]::GetFileName($path)
        $platformOnly = $path -match '/TwelveLegions/' -and $filename -match '^(L12PlatformStore(?:\..*)?|MatchRecorder(?:\..*)?|L12AdminControlPlane|L12ServerStorageMonitor|L12UsernamePolicy|L12TrustedClientAddress|MatchAnalyticsModels)\.cs$'
        $ruleOnly = $path -match '/TwelveLegions/' -and $filename -match '^(L12GameEngine(?:\..*)?|L12RuleKernelIntegration|L12CardEffects|L12S[12].*Effects|L12Public(?:Active|Response|Trigger)EffectPlans|L12CompositeEffectPlans|RuleKernel|AtomicEffects)\.cs$'
        if (-not $platformOnly) {
            $backendChanged = $true
            $cardEffectChanged = $true
        }
        if ($platformOnly -or -not $ruleOnly) { $platformChanged = $true }
    }

    # A frontend Batch build and the isolated Release build run the complete
    # performance lock as their first npm build step. Focused and non-frontend
    # Batch paths still run it here because they do not build the frontend.
    if ($Level -eq "Focused" -or ($Level -eq "Batch" -and -not $frontendChanged)) {
        Invoke-Checked "Low-latency performance architecture lock" "npm.cmd" @("run", "check:performance-architecture") (Join-Path $repoRoot "opcgpro-vue")
    }

    Invoke-Checked "Git whitespace and conflict-marker check" "git" @("diff", "--check")

    if ($cardEffectChanged) {
        Invoke-CheckedPowerShellScript "Card runtime semantic evidence mapping" `
            (Join-Path $repoRoot "scripts\test-l12-card-runtime-evidence.ps1")
        Invoke-CheckedPowerShellScript "Public active predeclaration guard" `
            (Join-Path $repoRoot "scripts\test-l12-public-active-declarations.ps1")
        Invoke-CheckedPowerShellScript "Public trigger predeclaration guard" `
            (Join-Path $repoRoot "scripts\test-l12-public-trigger-declarations.ps1")
        Invoke-CheckedPowerShellScript "Public response predeclaration and independent-segment guard" `
            (Join-Path $repoRoot "scripts\test-l12-public-response-declarations.ps1")
        Invoke-CheckedPowerShellScript "Public hand-play predeclaration and independent-segment guard" `
            (Join-Path $repoRoot "scripts\test-l12-hand-play-declarations.ps1")
        Invoke-CheckedPowerShellScript "Effect-generated play and private-zone transaction guard" `
            (Join-Path $repoRoot "scripts\test-l12-effect-generated-play-transactions.ps1")
        Invoke-CheckedPowerShellScript "S01 universal and Heaven per-ability audit guard" `
            (Join-Path $repoRoot "scripts\test-l12-s01-universal-heaven-audit.ps1")
        Invoke-CheckedPowerShellScript "S01 Sun City and Asgard per-ability audit guard" `
            (Join-Path $repoRoot "scripts\test-l12-s01-sun-city-asgard-audit.ps1")
        Invoke-CheckedPowerShellScript "S01 Takamagahara per-ability audit guard" `
            (Join-Path $repoRoot "scripts\test-l12-s01-takamagahara-audit.ps1")
        Invoke-CheckedPowerShellScript "S02 universal and Heaven per-ability audit guard" `
            (Join-Path $repoRoot "scripts\test-l12-s02-universal-heaven-audit.ps1")
        Invoke-CheckedPowerShellScript "S02 Sun City and Asgard per-ability audit guard" `
            (Join-Path $repoRoot "scripts\test-l12-s02-sun-city-asgard-audit.ps1")
        Invoke-CheckedPowerShellScript "S02 Takamagahara and Olympus per-ability audit guard" `
            (Join-Path $repoRoot "scripts\test-l12-s02-takamagahara-olympus-audit.ps1")
        Invoke-CheckedPowerShellScript "S02 Otherworld and disaster per-ability audit guard" `
            (Join-Path $repoRoot "scripts\test-l12-s02-otherworld-disaster-audit.ps1")
        Invoke-CheckedPowerShellScript "Trial completion TriggerBatch and declaration guard" `
            (Join-Path $repoRoot "scripts\test-l12-trial-completion-declarations.ps1")
        Invoke-CheckedPowerShellScript "Private-zone summon resolution transaction guard" `
            (Join-Path $repoRoot "scripts\test-l12-private-zone-summon-transactions.ps1")
        Invoke-CheckedPowerShellScript "ST full catalog effect coverage guard" `
            (Join-Path $repoRoot "scripts\test-l12-st-effect-audit.ps1")
    }

    if ($configChanged) {
        # 只有 .codex 配置本身变更时才要求真实 Codex CLI；仅改 AGENTS.md 等由结构断言覆盖。
        $codexRoutingArguments = @{}
        if (Test-AnyPath @('^\.codex/')) { $codexRoutingArguments['RequireCli'] = $true }
        Invoke-CheckedPowerShellScript "Codex TOML and routing validation" `
            (Join-Path $repoRoot "scripts\verify-l12-codex-routing.ps1") $codexRoutingArguments
    }

    if ($testStorageChanged) {
        Invoke-CheckedPowerShellScript 'Test temporary lifecycle and shared dependency regression' (Join-Path $repoRoot 'scripts/test-l12-test-storage.ps1')
    }
    if ($nativeCopiesChanged) {
        $nativeArgs=@{}
        if ([IO.Path]::DirectorySeparatorChar -ne '\') { $nativeArgs.Portable=$true }
        Invoke-CheckedPowerShellScript 'STORE-02H native copy policy and host-specific regression' (Join-Path $repoRoot 'scripts/test-l12-native-copies.ps1') $nativeArgs
    }
    if ($workflowChanged) {
        Invoke-CheckedPowerShellScript "GitHub verification/release workflow contract" `
            (Join-Path $repoRoot "scripts\verify-l12-github-workflow.ps1")
    }

    if ($storageChanged) {
        Invoke-CheckedPowerShellScript 'Storage scoped-budget and link behavior regression' (Join-Path $repoRoot 'scripts/test-l12-storage-audit.ps1')
        Invoke-CheckedPowerShellScript "D-drive storage budget and layout" `
            (Join-Path $repoRoot "scripts\audit-l12-storage.ps1") @{ Strict = $true; Scope = 'Active'; CandidateRoot = $repoRoot }
        Invoke-CheckedPowerShellScript "Generated-output cleanup behavior regression" `
            (Join-Path $repoRoot "scripts\test-l12-cleanup.ps1")
    }

    if ($releaseGateChanged) {
        Invoke-Checked "Player release ledger regression" "node" @(".\scripts\test-release-ledger.mjs")
        Invoke-Checked "Release status source regression" "node" @(".\scripts\test-release-status.mjs")
        Invoke-CheckedPowerShellScript "Release verification gate regression" `
            (Join-Path $repoRoot "scripts\test-l12-release-gate.ps1")
    }

    if ($rehearsalScriptChanged) {
        Invoke-Checked "Tournament rehearsal HTTP contract regression" "node" @(".\scripts\test-rehearsal-tournament.mjs")
    }

    if ($releaseGateChanged -or $documentationChanged) {
        Invoke-CheckedPowerShellScript "Documentation ledger consistency" `
            (Join-Path $repoRoot "scripts\verify-l12-doc-ledger.ps1")
        Invoke-CheckedPowerShellScript "Documentation entry schema regression" `
            (Join-Path $repoRoot "scripts\test-l12-doc-ledger-schema.ps1")
    }

    if (Test-AnyPath @('^ops/windows/(Invoke-L12ReleaseSession|End-L12ImmediateMaintenance|L12ReleaseSuites|verify-l12)\.ps1$', '^scripts/test-l12-release-session\.ps1$', '^ops/server/l12-release-capacity\.py$', '^scripts/test-l12-release-capacity\.py$')) {
        Invoke-Checked 'Read-only release capacity and snapshot accounting' 'python' @('-B', (Join-Path $repoRoot 'scripts/test-l12-release-capacity.py'))
        $fixtureRoot = if ($DryRun) { 'release-session-fixture' } else { Join-Path $env:L12_WORK_CACHE 'temp/release-session' }
        Invoke-CheckedPowerShellScript 'Release session isolation and resume' (Join-Path $repoRoot 'scripts/test-l12-release-session.ps1') @{ OutputRoot=$fixtureRoot }
        Invoke-CheckedPowerShellScript 'Maintenance states' (Join-Path $repoRoot 'scripts/test-l12-maintenance-open.ps1')
    }
    if (Test-AnyPath @('^ops/qa/release_trends\.py$', '^scripts/test-l12-release-trends\.py$', '^ops/windows/(Invoke-L12ReleaseSession|End-L12ImmediateMaintenance)\.ps1$')) {
        Invoke-Checked 'Release timeline and maintenance ownership' 'python' @('-B', (Join-Path $repoRoot 'scripts/test-l12-release-trends.py'))
    }
    if (Test-AnyPath @('^ops/windows/Invoke-L12ReleaseStorage\.ps1$', '^ops/qa/l12_snapshot_store\.py$', '^scripts/test-l12-snapshot-store\.py$')) {
        $trialRoot = if ($DryRun) { 'snapshot-trial' } else { Join-Path $env:L12_WORK_CACHE 'temp/snapshot-trial' }
        Invoke-CheckedPowerShellScript 'Offline snapshot roundtrip' (Join-Path $repoRoot 'ops/windows/Invoke-L12ReleaseStorage.ps1') @{ Mode='Test';OutputDirectory=$trialRoot }
    }

    if ($deploymentBehaviorChanged) {
        $deploymentCacheRoot = $env:L12_WORK_CACHE
        if ([string]::IsNullOrWhiteSpace($deploymentCacheRoot)) {
            $deploymentCacheRoot = if ($CacheRoot) { $CacheRoot } elseif (Test-Path "D:\GPT\Legion12") { "D:\GPT\Legion12\cache\primary" } else { Join-Path $repoRoot ".l12-cache" }
        }
        # Keep the synthetic deployment fixture root short.  The external-card
        # staging name is intentionally long and native Windows tar has a
        # MAX_PATH boundary; nesting it below the full run cache otherwise
        # causes a false Release failure before any product code is exercised.
        $deploymentFixtureParent = Split-Path -Parent $deploymentCacheRoot
        $deploymentFixtureBase = Join-Path $deploymentFixtureParent "t"
        Invoke-Checked "Deployment target, health and failure-preservation behavior" "pwsh" @(
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
            (Join-Path $repoRoot "scripts\test-l12-deploy-behavior.ps1"),
            "-FixtureBase", $deploymentFixtureBase
        )
        Invoke-Checked "Stopped SQLite/WAL snapshot proof regressions" "python" @("-B", (Join-Path $repoRoot "scripts/test-l12-runtime-backup.py"))
        if ($Level -ne "Release") {
            Invoke-Checked "Deployment drain consumer fault matrix" "python" @(
                "-B", (Join-Path $repoRoot "scripts/test-l12-deployment-drain-consumer.py"))
        }
    }

    if ($testrunDeploymentChanged) {
        $testrunFixtureBase = if ($env:L12_WORK_CACHE) { Join-Path $env:L12_WORK_CACHE "temp" } elseif ($CacheRoot) { Join-Path $CacheRoot "temp" } else { "D:/GPT/Legion12/cache/primary/temp" }
        Invoke-Checked "Test release storage budget and protected evidence behavior" "pwsh" @(
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
            (Join-Path $repoRoot "scripts/test-l12-testrun-deploy-behavior.ps1"), "-FixtureBase", $testrunFixtureBase
        )
    }

    if ($Level -eq "Focused") {
        if ($backendChanged) {
            Invoke-Checked "L12 focused rule tests" "dotnet" @("test", ".\TwelveLegions.Tests\TwelveLegions.Tests.csproj", "--no-restore", "--", "xUnit.ParallelizeTestCollections=false")
        }
        if ($platformChanged) {
            $platformProject = Join-Path $repoRoot "TwelveLegions.Platform.Tests\TwelveLegions.Platform.Tests.csproj"
            Invoke-Checked "Platform persistence focused tests" "dotnet" @("test", $platformProject, "--no-restore", "--", "xUnit.ParallelizeTestCollections=false")
        }
        if ($frontendChanged) {
            # 走包装脚本：它先 dot-source Initialize-L12BuildEnvironment 再执行 npm 链，
    # 否则 test-tutorial-contract.mjs 找不到生成目录（L12_ARTIFACT_ROOT / L12_WORK_CACHE）而失败。
    Invoke-CheckedPowerShellScript "Frontend UI contracts" (Join-Path $repoRoot "scripts\check-l12-ui-contracts.ps1") @{ CacheRoot = $CacheRoot }
        }
        return
    }

    if ($cardEffectChanged) {
        Invoke-CheckedPowerShellScript "Atomic runtime zero-legacy audit" `
            (Join-Path $repoRoot "scripts\audit-l12-atomic-effects.ps1") @{ RequireZero = $true }
    }

    if ($Level -eq "Release") {
        $releaseArguments = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", ".\ops\windows\verify-l12.ps1")
        if (-not [string]::IsNullOrWhiteSpace($env:L12_WORK_CACHE)) {
            $releaseArguments += @("-CacheRoot", $env:L12_WORK_CACHE)
        }
        if ($ProductionBaseCommit.Length -gt 0) {
            $releaseArguments += @("-ProductionBaseCommit", $ProductionBaseCommit)
        }
        Invoke-Checked "Commit-level release verification (no deployment)" "pwsh" $releaseArguments
        return
    }

    if ($backendChanged) {
        Invoke-Checked "L12 full rule tests" "dotnet" @("test", ".\TwelveLegions.Tests\TwelveLegions.Tests.csproj", "--configuration", "Release", "--", "xUnit.ParallelizeTestCollections=false")
    }
    if ($platformChanged) {
        $platformProject = Join-Path $repoRoot "TwelveLegions.Platform.Tests\TwelveLegions.Platform.Tests.csproj"
        Invoke-Checked "Platform persistence release gate" "dotnet" @("test", $platformProject, "--configuration", "Release", "--", "xUnit.ParallelizeTestCollections=false")
    }
    if ($frontendChanged) {
        $clientRelease = (& git -C $repoRoot rev-parse HEAD).Trim()
        if ($LASTEXITCODE -ne 0 -or $clientRelease -notmatch '^[0-9a-f]{40}$') { throw "无法读取前端构建提交版本" }
        $previousClientRelease = $env:VITE_APP_VERSION
        try {
            $env:VITE_APP_VERSION = $clientRelease
            Invoke-Checked "Frontend production build" "npm.cmd" @("run", "build") (Join-Path $repoRoot "opcgpro-vue")
        }
        finally { $env:VITE_APP_VERSION = $previousClientRelease }
    }
}
finally { Set-Location $originalLocation }
