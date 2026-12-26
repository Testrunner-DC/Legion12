[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$verifyScript = Join-Path $repoRoot "ops\windows\verify-l12.ps1"
$deployScript = Join-Path $repoRoot "ops\windows\deploy-l12.ps1"
$changeGateScript = Join-Path $repoRoot "scripts\verify-l12-change.ps1"
$cacheInitializer = Join-Path $repoRoot "ops\windows\Initialize-L12BuildEnvironment.ps1"
$performanceExceptions = Join-Path $repoRoot "ops\performance-exceptions.json"
$releaseLedgerScript = Join-Path $repoRoot "scripts\release-ledger.mjs"
$releaseLedgerRoot = Join-Path $repoRoot "release-ledger"
$generatedPlayerRelease = Join-Path $repoRoot "opcgpro-vue\src\l12\site\generatedPlayerRelease.ts"
$platformProject = Join-Path $repoRoot "TwelveLegions.Platform.Tests\TwelveLegions.Platform.Tests.csproj"
$accountPrivacyTests = Join-Path $repoRoot "TwelveLegions.Platform.Tests\AccountPrivacyLifecycleTests.cs"
$powerShellHost = Get-Command "pwsh" -ErrorAction SilentlyContinue
if ($null -eq $powerShellHost) { $powerShellHost = Get-Command "powershell" -ErrorAction Stop }

function Assert-True {
    param(
        [Parameter(Mandatory = $true)][bool]$Condition,
        [Parameter(Mandatory = $true)][string]$Message
    )
    if (-not $Condition) { throw $Message }
}

function Invoke-ChildPowerShell {
    param(
        [Parameter(Mandatory = $true)][string]$ScriptPath,
        [string[]]$Arguments = @()
    )

    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        $rawOutput = @(& $powerShellHost.Source "-NoProfile" "-ExecutionPolicy" "Bypass" "-File" $ScriptPath @Arguments 2>&1)
        $exitCode = $LASTEXITCODE
    }
    finally { $ErrorActionPreference = $previousErrorAction }
    return [pscustomobject]@{
        ExitCode = $exitCode
        Output = (($rawOutput | ForEach-Object { [string]$_ }) -join [Environment]::NewLine)
    }
}

function Invoke-GitChecked {
    param(
        [Parameter(Mandatory = $true)][string]$WorkingDirectory,
        [Parameter(Mandatory = $true)][string[]]$Arguments
    )

    Push-Location $WorkingDirectory
    try {
        & git @Arguments | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Fixture git command failed: git $($Arguments -join ' ')" }
    }
    finally { Pop-Location }
}

function Write-CardManifest {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Seed
    )

    function Get-Sha256Hex {
        param([Parameter(Mandatory = $true)][string]$Text)
        $sha = [Security.Cryptography.SHA256]::Create()
        try {
            return ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text)))).Replace('-', '').ToLowerInvariant()
        }
        finally { $sha.Dispose() }
    }

    $root = Split-Path -Parent $Path
    $catalogRoot = Join-Path $fixtureRepo "服务端WebSocket\TwelveLegions\Data"
    $catalogVersion = "fixture-$Seed"
    $cards = [ordered]@{}
    $playable = [Collections.Generic.List[object]]::new()
    $presentation = [Collections.Generic.List[object]]::new()
    for ($index = 1; $index -le 329; $index++) {
        $id = "fixture-playable-{0:D3}" -f $index
        $contentHash = Get-Sha256Hex "$Seed|$id"
        $hashShort = $contentHash.Substring(0, 20)
        $relative = "cards/$catalogVersion/$id/$hashShort/original.webp"
        $full = Join-Path $root ($relative -replace '/', '\\')
        New-Item -ItemType Directory -Path (Split-Path -Parent $full) -Force | Out-Null
        [IO.File]::WriteAllBytes($full, [byte[]](0x41))
        $cards[$id] = [ordered]@{
            cardId = $id
            contentHash = $contentHash
            variants = [ordered]@{ original = $relative }
            bytes = [ordered]@{ original = 1 }
        }
        $playable.Add([ordered]@{ id = $id })
    }
    for ($index = 1; $index -le 42; $index++) {
        $id = "fixture-presentation-{0:D3}" -f $index
        $baseCardId = "fixture-playable-{0:D3}" -f $index
        $contentHash = Get-Sha256Hex "$Seed|$id"
        $hashShort = $contentHash.Substring(0, 20)
        $relative = "cards/$catalogVersion/$id/$hashShort/original.webp"
        $full = Join-Path $root ($relative -replace '/', '\\')
        New-Item -ItemType Directory -Path (Split-Path -Parent $full) -Force | Out-Null
        [IO.File]::WriteAllBytes($full, [byte[]](0x42))
        $cards[$id] = [ordered]@{
            cardId = $id
            contentHash = $contentHash
            presentationOnly = $true
            baseCardId = $baseCardId
            variants = [ordered]@{ original = $relative }
            bytes = [ordered]@{ original = 1 }
        }
        $presentation.Add([ordered]@{ id = $id; baseCardId = $baseCardId })
    }
    @(
        @{ Path = (Join-Path $catalogRoot 'cards.s1.json'); Items = @($playable | Select-Object -First 133) }
        @{ Path = (Join-Path $catalogRoot 'cards.s2.json'); Items = @($playable | Select-Object -Skip 133 -First 115) }
        @{ Path = (Join-Path $catalogRoot 'cards.st.json'); Items = @($playable | Select-Object -Skip 248 -First 76) }
        @{ Path = (Join-Path $catalogRoot 'cards.s3.json'); Items = @($playable | Select-Object -Skip 324 -First 4) }
        @{ Path = (Join-Path $catalogRoot 'cards.ex02.json'); Items = @($playable | Select-Object -Skip 328 -First 1) }
    ) | ForEach-Object {
        [IO.File]::WriteAllText($_.Path, (ConvertTo-Json -InputObject @($_.Items) -Depth 8), [Text.UTF8Encoding]::new($false))
    }
    [IO.File]::WriteAllText((Join-Path $catalogRoot 'card-archive-assets.json'),
        ([ordered]@{ cards = @($presentation) } | ConvertTo-Json -Depth 8), [Text.UTF8Encoding]::new($false))
    $assetVersion = Get-Sha256Hex (($cards.GetEnumerator() | ForEach-Object {
        $entry = $_.Value
        "{0}:{1}:{2}:{3}" -f $_.Key, $entry.contentHash, ($(if ($entry.Contains('presentationOnly') -and $entry.presentationOnly) { 'presentation' } else { 'playable' })), ($(if ($entry.Contains('baseCardId')) { $entry.baseCardId } else { '' }))
    } | Sort-Object) -join "`n")
    [ordered]@{
        schemaVersion = 3
        complete = $true
        cardCount = 371
        playableCardCount = 329
        presentationCardCount = 42
        catalogVersion = $catalogVersion
        totalBytes = 371
        assetVersion = $assetVersion
        cards = $cards
    } | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $Path -Encoding utf8
    return $assetVersion
}

function Write-FakeCommand {
    param(
        [Parameter(Mandatory = $true)][string]$Directory,
        [Parameter(Mandatory = $true)][string]$Name,
        [Parameter(Mandatory = $true)][int]$ExitCode
    )

    $body = "@echo off`r`necho $Name %*>>`"%L12_TEST_COMMAND_LOG%`"`r`nexit /b $ExitCode`r`n"
    [IO.File]::WriteAllText((Join-Path $Directory "$Name.cmd"), $body, [Text.Encoding]::ASCII)
}

function Get-FunctionDefinitionText {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Name
    )
    $tokens = $null
    $errors = $null
    $ast = [Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$errors)
    if ($errors.Count -ne 0) { throw "无法解析 PowerShell validator：$Path" }
    $matches = @($ast.FindAll({
        param($node)
        $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -ceq $Name
    }, $true))
    if ($matches.Count -ne 1) { throw "PowerShell validator 函数数量不是 1：$Name" }
    return $matches[0].Extent.Text
}

function Invoke-DeploymentManifestContractProbe {
    param(
        [Parameter(Mandatory = $true)][string]$ExactIntegerDefinition,
        [Parameter(Mandatory = $true)][string]$ManifestContractDefinition,
        [Parameter(Mandatory = $true)][string]$Json
    )
    return & {
        param($ExactDefinition, $ContractDefinition, $DocumentJson)
        . ([scriptblock]::Create($ExactDefinition))
        . ([scriptblock]::Create($ContractDefinition))
        $document = $DocumentJson | ConvertFrom-Json
        Test-DeploymentManifestContract -Manifest $document
    } $ExactIntegerDefinition $ManifestContractDefinition $Json
}

function Invoke-RemoteCapabilityContractProbe {
    param(
        [Parameter(Mandatory = $true)][string]$ExactIntegerDefinition,
        [Parameter(Mandatory = $true)][string]$RemoteCapabilityDefinition,
        [Parameter(Mandatory = $true)][string]$Json,
        [Parameter(Mandatory = $true)][string]$ExpectedCommit,
        [Parameter(Mandatory = $true)][string]$ExpectedFingerprint
    )
    . ([scriptblock]::Create($ExactIntegerDefinition))
    . ([scriptblock]::Create($RemoteCapabilityDefinition))
    $deploymentDeadlineUtc = [DateTimeOffset]::UtcNow.AddMinutes(1)
    $LASTEXITCODE = 0
    function ssh { return $Json }
    try {
        $actual = Read-RemoteActiveRuntimeSourceCompatibility `
            -SshOptions @('-o', 'BatchMode=yes') -Destination 'fixture.invalid' -ExpectedCommit $ExpectedCommit
        return $actual -ceq $ExpectedFingerprint
    }
    catch { return $false }
}

# Release planning may include targeted semantic audits, but the full rules, platform,
# and frontend build must be owned by verify-l12.ps1 exactly once.
$dryRun = Invoke-ChildPowerShell -ScriptPath $changeGateScript -Arguments @(
    "-Level", "Release",
    "-DryRun",
    "-ChangedPaths", "opcgpro-vue/WebSocket.Tests/TwelveLegions/ReleaseGateProbe.cs"
)
Assert-True ($dryRun.ExitCode -eq 0) "Release dry-run failed: $($dryRun.Output)"
$releaseInvocationCount = ([regex]::Matches($dryRun.Output, "Commit-level release verification \(no deployment\)")).Count
Assert-True ($releaseInvocationCount -eq 1) "Release dry-run must schedule the commit-level verifier exactly once."
foreach ($duplicateLabel in @("L12 full rule tests", "Platform persistence release gate", "Frontend production build")) {
    Assert-True (-not $dryRun.Output.Contains($duplicateLabel)) "Release dry-run still schedules duplicate work: $duplicateLabel"
}
Assert-True (-not $dryRun.Output.Contains("Low-latency performance architecture lock")) "Release dry-run must leave the complete performance lock to the isolated frontend build."
Assert-True ($dryRun.Output.Contains("Atomic runtime zero-legacy audit")) "Release dry-run dropped the targeted atomic audit."
Assert-True ($dryRun.Output.Contains(".\ops\windows\verify-l12.ps1")) "Release dry-run does not invoke the commit-level verifier."
Assert-True (-not $dryRun.Output.Contains("-ProductionBaseCommit")) "Unbound Release must retain its original default behavior."
$fixtureBaseSha = "d1659fa3" + ("0" * 32)
$boundReleasePlan = Invoke-ChildPowerShell -ScriptPath $changeGateScript -Arguments @(
    "-Level", "Release", "-DryRun", "-ChangedPaths", "opcgpro-vue/src/l12/platform.ts", "-ProductionBaseCommit", $fixtureBaseSha
)
Assert-True ($boundReleasePlan.ExitCode -eq 0 -and $boundReleasePlan.Output.Contains("-ProductionBaseCommit $fixtureBaseSha")) "Release did not pass the exact formal base commit to the isolated verifier."
$shortBasePlan = Invoke-ChildPowerShell -ScriptPath $changeGateScript -Arguments @(
    "-Level", "Release", "-DryRun", "-ChangedPaths", "opcgpro-vue/src/l12/platform.ts", "-ProductionBaseCommit", "d1659fa3"
)
Assert-True ($shortBasePlan.ExitCode -ne 0 -and $shortBasePlan.Output.Contains("40")) "Release accepted a short production base commit."
$blankBasePlan = Invoke-ChildPowerShell -ScriptPath $changeGateScript -Arguments @(
    "-Level", "Release", "-DryRun", "-ChangedPaths", "opcgpro-vue/src/l12/platform.ts", "-ProductionBaseCommit", " "
)
Assert-True ($blankBasePlan.ExitCode -ne 0 -and $blankBasePlan.Output.Contains("40")) "Release silently ignored a whitespace production base commit."
$batchBasePlan = Invoke-ChildPowerShell -ScriptPath $changeGateScript -Arguments @(
    "-Level", "Batch", "-DryRun", "-ChangedPaths", "opcgpro-vue/src/l12/platform.ts", "-ProductionBaseCommit", $fixtureBaseSha
)
Assert-True ($batchBasePlan.ExitCode -ne 0 -and $batchBasePlan.Output.Contains("仅可用于")) "Non-Release gate accepted a production base commit."

# The real change gate must keep Batch outputs separate from publishing,
# no-restore Focused runs, reserved release roots and explicit build paths.
if ([IO.Path]::DirectorySeparatorChar -eq '\') {
    $savedOutput = @{}
    foreach ($key in 'ArtifactsPath','UseArtifactsOutput','BaseOutputPath','BaseIntermediateOutputPath','OutDir') {
        $savedOutput[$key] = [Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$null,'Process')
    }
    try {
        foreach ($mode in 'Batch','Focused','Release','reserved','override') {
            $level = if ($mode -in 'reserved','override') { 'Batch' } else { $mode }
            $leaf = if ($mode -eq 'reserved') { 'q' } else { 'testgate' }
            if ($mode -eq 'override') { $env:ArtifactsPath = 'explicit' }
            $plan = Invoke-ChildPowerShell -ScriptPath $changeGateScript -Arguments @(
                '-Level',$level,'-DryRun','-ChangedPaths','服务端WebSocket/TwelveLegions/L12RoomManager.cs',
                '-CacheRoot',"D:\GPT\Legion12\cache\primary\$leaf")
            Assert-True ($plan.ExitCode -eq 0) "Batch path probe failed for $mode"
            if ($mode -eq 'Batch') {
                $folders = [regex]::Matches($plan.Output,'--artifacts-path (D:\\GPT\\Legion12\\cache\\primary\\testgate\\batch-[a-f0-9]{32}) -- xUnit\.ParallelizeTestCollections=false')
                Assert-True ($folders.Count -eq 2 -and $folders[0].Value -ne $folders[1].Value) 'Missing independent suite paths or misplaced run settings.'
            } else {
                Assert-True (!$plan.Output.Contains('--artifacts-path')) "Batch output leaked into $mode"
            }
        }
    } finally {
        foreach ($key in $savedOutput.Keys) { [Environment]::SetEnvironmentVariable($key,$savedOutput[$key],'Process') }
    }
}

# A platform-only source must not pay for the rule engine, and a rule-only
# source must not miss its semantic audits. Unknown shared sources run both.
foreach ($case in @(
    @{ Path = "服务端WebSocket/TwelveLegions/L12PlatformStore.Seasons.cs"; Platform = $true; Rules = $false; Audit = $false },
    @{ Path = "服务端WebSocket/TwelveLegions/L12GameEngine.cs"; Platform = $false; Rules = $true; Audit = $true },
    @{ Path = "服务端WebSocket/TwelveLegions/L12RoomManager.cs"; Platform = $true; Rules = $true; Audit = $true },
    @{ Path = "服务端WebSocket/TwelveLegions/L12RoomManager.ResponsePreferences.cs"; Platform = $true; Rules = $true; Audit = $true },
    @{ Path = "TwelveLegions.Platform.Tests/AccountPrivacyLifecycleTests.cs"; Platform = $true; Rules = $false; Audit = $false },
    @{ Path = "TwelveLegions.Tests/RuleKernelTests.cs"; Platform = $false; Rules = $true; Audit = $true }
)) {
    $plan = Invoke-ChildPowerShell -ScriptPath $changeGateScript -Arguments @("-Level", "Batch", "-DryRun", "-ChangedPaths", $case.Path)
    Assert-True ($plan.ExitCode -eq 0) "Selection dry-run failed for $($case.Path): $($plan.Output)"
    Assert-True ($plan.Output.Contains("Platform persistence release gate") -eq $case.Platform) "Platform selection mismatch for $($case.Path)"
    Assert-True ($plan.Output.Contains("L12 full rule tests") -eq $case.Rules) "Rule selection mismatch for $($case.Path)"
    Assert-True ($plan.Output.Contains("Atomic runtime zero-legacy audit") -eq $case.Audit) "Card-effect audit selection mismatch for $($case.Path)"
}

foreach ($case in @(
    @{ Path = 'ops/server/verify-l12-runtime-backup.py'; Production = $true; Consumer = $true; Testrun = $false },
    @{ Path = 'scripts/test-l12-runtime-backup.py'; Production = $true; Consumer = $true; Testrun = $false },
    @{ Path = 'ops/server/l12-deployment-drain-consumer.py'; Production = $true; Consumer = $true; Testrun = $false },
    @{ Path = 'scripts/test-l12-deployment-drain-consumer.py'; Production = $true; Consumer = $true; Testrun = $false },
    @{ Path = 'ops/server/deploy-l12-testrun-release.sh'; Production = $false; Consumer = $false; Testrun = $true },
    @{ Path = 'scripts/test-l12-testrun-deploy-behavior.ps1'; Production = $false; Consumer = $false; Testrun = $true }
)) {
    $plan = Invoke-ChildPowerShell -ScriptPath $changeGateScript -Arguments @('-Level','Batch','-DryRun','-ChangedPaths',$case.Path)
    Assert-True ($plan.ExitCode -eq 0) "Deployment source selection failed: $($case.Path)"
    Assert-True ($plan.Output.Contains('Stopped SQLite/WAL snapshot proof regressions') -eq $case.Production) "Runtime proof selection mismatch: $($case.Path)"
    Assert-True ($plan.Output.Contains('Deployment drain consumer fault matrix') -eq $case.Consumer) "Deployment consumer selection mismatch: $($case.Path)"
    Assert-True ($plan.Output.Contains('Test release storage budget and protected evidence behavior') -eq $case.Testrun) "Test deployment budget selection mismatch: $($case.Path)"
    Assert-True (-not $plan.Output.Contains('L12 full rule tests') -and -not $plan.Output.Contains('Platform persistence release gate')) "Ops-only change should not masquerade as gameplay implementation: $($case.Path)"
}

$verifySource = Get-Content -LiteralPath $verifyScript -Raw
$isolationTokens = $null
$isolationErrors = $null
$isolationAst = [Management.Automation.Language.Parser]::ParseFile($verifyScript, [ref]$isolationTokens, [ref]$isolationErrors)
Assert-True ($isolationErrors.Count -eq 0) 'Release verifier must parse before isolation data is read.'
$isolationAssignments = @($isolationAst.FindAll({ param($node)
    $node -is [Management.Automation.Language.AssignmentStatementAst] -and
    $node.Left -is [Management.Automation.Language.VariableExpressionAst] -and
    $node.Left.VariablePath.UserPath -ceq 'contractFiles'
}, $true))
Assert-True ($isolationAssignments.Count -eq 1) 'Release isolation must have one exact contract-file declaration.'
$isolationValue = $isolationAssignments[0].Right
$unsafeIsolation = @($isolationValue.FindAll({ param($node)
    $node -is [Management.Automation.Language.CommandAst] -or
    $node -is [Management.Automation.Language.InvokeMemberExpressionAst] -or
    $node -is [Management.Automation.Language.ExpandableStringExpressionAst] -or
    $node -is [Management.Automation.Language.VariableExpressionAst] -or
    $node -is [Management.Automation.Language.ScriptBlockExpressionAst]
}, $true))
Assert-True ($unsafeIsolation.Count -eq 0) 'Isolation dependencies must be literal data, not executable expressions.'
$isolationFiles = @(& ([scriptblock]::Create($isolationValue.Extent.Text)))
Assert-True (@($isolationFiles | Where-Object { $_.Source -ceq 'ops\windows\L12GeneratedStorage.ps1' -and $_.Target -ceq 'ops\windows\L12GeneratedStorage.ps1' }).Count -eq 1) 'Isolated frontend checks must retain the physical generated-output guard dependency exactly once.'
function Test-PrebuiltIsolation {
    param([object[]]$Files)
    foreach ($required in @('服务端WebSocket\TwelveLegions\Data\preset-decks.s1.json',
            '服务端WebSocket\TwelveLegions\Data\preset-decks.s2.json',
            '服务端WebSocket\TwelveLegions\Data\tutorial-decks.v1.json')) {
        $matching = @($Files | Where-Object { $_.Source -ceq $required })
        if ($matching.Count -ne 1 -or $matching[0].Target -cne $required) { return $false }
    }
    return $true
}
Assert-True (Test-PrebuiltIsolation $isolationFiles) 'Both shipped prebuilt catalogs must be present at their exact isolated relative paths.'
foreach ($required in @('服务端WebSocket\TwelveLegions\Data\preset-decks.s1.json',
        '服务端WebSocket\TwelveLegions\Data\preset-decks.s2.json',
        '服务端WebSocket\TwelveLegions\Data\tutorial-decks.v1.json')) {
    Assert-True (-not (Test-PrebuiltIsolation @($isolationFiles | Where-Object { $_.Source -cne $required }))) 'Missing prebuilt dependency was not detected.'
}
$wrongTarget = @($isolationFiles | ForEach-Object {
    if ($_.Source -ceq '服务端WebSocket\TwelveLegions\Data\preset-decks.s1.json') {
        @{ Source = $_.Source; Target = 'wrong\preset-decks.s1.json' }
    } else { $_ }
})
Assert-True (-not (Test-PrebuiltIsolation $wrongTarget)) 'Wrong isolated prebuilt target was not detected.'
$deploySource = Get-Content -LiteralPath $deployScript -Raw
$changeGateSource = Get-Content -LiteralPath $changeGateScript -Raw
$platformProjectSource = Get-Content -LiteralPath $platformProject -Raw
$accountPrivacySource = Get-Content -LiteralPath $accountPrivacyTests -Raw
Assert-True (-not $verifySource.Contains('FullyQualifiedName!~EmailAuthAndAccountLifecycleTests')) "Release gate must not hide active platform tests with a class-name filter."
Assert-True (-not $changeGateSource.Contains('FullyQualifiedName!~EmailAuthAndAccountLifecycleTests')) "Batch gate must not hide active platform tests with a class-name filter."
Assert-True ($platformProjectSource.Contains('<Compile Remove="EmailAuthAndAccountLifecycleTests.cs" />')) "Retired email scenarios must be explicitly outside the active product suite."
foreach ($activeTest in @("AdminResetAndLogicalDeletionProtectRootAndSelfAndScrubPersonalData", "MatchRecorderAnonymizesNamesDeckLabelsAndRecordedJson")) {
    Assert-True ($accountPrivacySource.Contains($activeTest)) "Active account/privacy regression is missing: $activeTest"
}
Assert-True (([regex]::Matches($verifySource, [regex]::Escape('Invoke-TimedExternal "rules" dotnet test (Join-Path $repoRoot ''TwelveLegions.Tests/TwelveLegions.Tests.csproj'')'))).Count -eq 1) "Commit-level verifier must run full rules exactly once."
Assert-True (([regex]::Matches($verifySource, [regex]::Escape('Invoke-TimedExternal "platform" dotnet test (Join-Path $repoRoot ''TwelveLegions.Platform.Tests/TwelveLegions.Platform.Tests.csproj'')'))).Count -eq 1) "Commit-level verifier must run the dedicated platform suite exactly once."
Assert-True (([regex]::Matches($verifySource, [regex]::Escape('Invoke-TimedExternal "deployment-drain-consumer" $pythonExecutable -B (Join-Path $repoRoot ''scripts/test-l12-deployment-drain-consumer.py'')'))).Count -eq 1) "Commit-level Release must run the deployment-drain fault matrix exactly once."
Assert-True ($verifySource.Contains('LogFileName=rules.trx') -and $verifySource.Contains('LogFileName=platform.trx') -and
    $verifySource.Contains('"--results-directory", $evidenceDirectory') -and $verifySource.Contains('trxOmittedForBudget = $trxOmittedForBudget')) "Both full suites must write distinct TRX files unless the budget omission is explicitly recorded."
Assert-True (([regex]::Matches($verifySource, [regex]::Escape('Invoke-External node (Join-Path $repoRoot ''scripts/test-release-status.mjs'')'))).Count -eq 1) "Commit-level verifier must validate release state source exactly once."
Assert-True (([regex]::Matches($verifySource, 'Invoke-TimedExternal "frontend-npm-ci" \$npmExecutable ci')).Count -eq 1) "Commit-level verifier must install the isolated frontend exactly once."
Assert-True (([regex]::Matches($verifySource, 'Invoke-TimedExternal "frontend-build" \$npmExecutable run build')).Count -eq 1) "Commit-level verifier must build the isolated frontend exactly once."
Assert-True ($verifySource.Contains('stage-cache.json') -and $verifySource.Contains('Test-L12StageCacheEntry') -and
    $verifySource.Contains('NoReuseSuccessfulStages')) "Commit-level verifier must bind and expose successful-stage reuse instead of rerunning unchanged long gates."
Assert-True ($deploySource.Contains('$cardAssetsProbe = if ($ServerArtifactRoot -eq "/www/legion12")')) "Deployment must probe the server content-addressed card cache before upload."
Assert-True (([regex]::Matches($deploySource, 'if \(\$cardAssetsCached\)')).Count -eq 1 -and $deploySource.Contains('$cardAssetsHash')) "Deployment must explicitly reuse a matching card asset hash."
Assert-True ($deploySource.IndexOf('Invoke-External scp @sshOptions $cardAssetsArchive') -gt $deploySource.IndexOf('else {', $deploySource.IndexOf('if ($cardAssetsCached)'))) "Card asset upload must remain confined to the remote-cache-miss branch."
Assert-True ($deploySource.Contains('Resolve-L12ProductionBaseCommit')) "Production deployment must read the live production commit before aggregating player notes."
Assert-True ($deploySource.Contains('"-ProductionBaseCommit", $productionBaseCommit')) "Production deployment must bind release verification to the live production commit."
Assert-True ($deploySource.Contains('[Security.SecureString]$DeploymentControlSessionToken') -and
    $deploySource.Contains('[Security.SecureString]$SecureStandardInput') -and
    $deploySource.Contains('Invoke-External -NoRetry -SecureStandardInput $DeploymentControlSessionToken ssh') -and
    -not $deploySource.Contains('$env:L12_DEPLOYMENT_DRAIN_TOKEN')) "Deployment control token must remain SecureString-to-stdin only."
Assert-True ($deploySource.Contains('[switch]$Rollback') -and $deploySource.Contains('"rollback"') -and
    $deploySource.Contains('runtimeDataCompatibility') -and $deploySource.Contains('runtimeSourceCompatibility') -and
    $deploySource.Contains('Read-RemoteActiveRuntimeSourceCompatibility')) `
    "Standard deployment entrypoint is missing fail-closed runtime-source-compatible rollback support."
Assert-True ($verifySource.Contains('.deployment-drain-capability.json') -and
    $verifySource.Contains('requiresExternalStopPermit') -and $verifySource.Contains('runtimeDataCompatibility') -and
    $verifySource.Contains('runtimeSourceCompatibility') -and $verifySource.Contains('backendGitTree') -and
    $verifySource.Contains('publishDepsSha256') -and $verifySource.Contains('rootBuildConfiguration')) `
    "Release archive is missing its exact deployment-drain capability marker."
$exactIntegerDefinition = Get-FunctionDefinitionText -Path $deployScript -Name 'Test-ExactJsonInteger'
$manifestContractDefinition = Get-FunctionDefinitionText -Path $deployScript -Name 'Test-DeploymentManifestContract'
$remoteCapabilityDefinition = Get-FunctionDefinitionText -Path $deployScript -Name 'Read-RemoteActiveRuntimeSourceCompatibility'
$validatorCommit = 'a' * 40
$validatorFingerprint = 'f' * 64
$validDeploymentManifest = [ordered]@{
    schema = 3
    deploymentDrainProtocol = 1
    requiresExternalStopPermit = $true
    runtimeDataCompatibility = 'l12-runtime-v1'
    runtimeSourceCompatibility = $validatorFingerprint
} | ConvertTo-Json -Compress
Assert-True (Invoke-DeploymentManifestContractProbe $exactIntegerDefinition $manifestContractDefinition $validDeploymentManifest) `
    '发布清单实际 validator 拒绝了真实 JSON 整数。'
$validRemoteCapability = [ordered]@{
    schema = 1
    protocolVersion = 1
    requiresExternalStopPermit = $true
    runtimeDataCompatibility = 'l12-runtime-v1'
    runtimeSourceCompatibility = $validatorFingerprint
    commit = $validatorCommit
} | ConvertTo-Json -Compress
Assert-True (Invoke-RemoteCapabilityContractProbe $exactIntegerDefinition $remoteCapabilityDefinition `
        $validRemoteCapability $validatorCommit $validatorFingerprint) `
    '远端能力实际 validator 拒绝了真实 JSON 整数。'
foreach ($numericCase in @(
    @{ Field = 'schema'; Value = $true; Label = 'schema bool' },
    @{ Field = 'schema'; Value = '3'; Label = 'schema string' },
    @{ Field = 'schema'; Value = 3.4; Label = 'schema fractional' },
    @{ Field = 'deploymentDrainProtocol'; Value = $true; Label = 'protocol bool' },
    @{ Field = 'deploymentDrainProtocol'; Value = '1'; Label = 'protocol string' },
    @{ Field = 'deploymentDrainProtocol'; Value = 1.4; Label = 'protocol fractional' }
)) {
    $document = $validDeploymentManifest | ConvertFrom-Json
    $document.PSObject.Properties[$numericCase.Field].Value = $numericCase.Value
    $malformedJson = $document | ConvertTo-Json -Compress
    Assert-True (-not (Invoke-DeploymentManifestContractProbe $exactIntegerDefinition `
            $manifestContractDefinition $malformedJson)) `
        "发布清单实际 validator 接受了非精确 JSON 整数：$($numericCase.Label)"
}
foreach ($numericCase in @(
    @{ Field = 'schema'; Value = $true; Label = 'schema bool' },
    @{ Field = 'schema'; Value = '1'; Label = 'schema string' },
    @{ Field = 'schema'; Value = 1.4; Label = 'schema fractional' },
    @{ Field = 'protocolVersion'; Value = $true; Label = 'protocol bool' },
    @{ Field = 'protocolVersion'; Value = '1'; Label = 'protocol string' },
    @{ Field = 'protocolVersion'; Value = 1.4; Label = 'protocol fractional' }
)) {
    $document = $validRemoteCapability | ConvertFrom-Json
    $document.PSObject.Properties[$numericCase.Field].Value = $numericCase.Value
    $malformedJson = $document | ConvertTo-Json -Compress
    Assert-True (-not (Invoke-RemoteCapabilityContractProbe $exactIntegerDefinition `
            $remoteCapabilityDefinition $malformedJson $validatorCommit $validatorFingerprint)) `
        "远端能力实际 validator 接受了非精确 JSON 整数：$($numericCase.Label)"
}
$staleReleaseBaseMessage = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String(
    '5Y+R5biD5YyF55qE5pu05paw5pel5b+X5Z+657q/5LiN5piv5b2T5YmN5q2j5byP5pyN5o+Q5Lqk'))
Assert-True ($deploySource.Contains($staleReleaseBaseMessage)) "A stale or prebuilt manifest must not bypass the production changelog range gate."

. (Join-Path $repoRoot 'ops/windows/L12GeneratedStorage.ps1')
$fixtureCache = if ($env:L12_WORK_CACHE) { $env:L12_WORK_CACHE } else { 'D:/GPT/Legion12/cache/primary' }
$fixtureBase = Assert-L12GeneratedPath -Path (Join-Path $fixtureCache 'release-gate-fixtures') -Purpose 'release gate synthetic fixtures'
New-Item -ItemType Directory -Path $fixtureBase -Force | Out-Null
$fixtureRoot = Join-Path $fixtureBase "l12-release-gate-$([Guid]::NewGuid().ToString('N'))"
$fixtureRepo = Join-Path $fixtureRoot "repo"
$fixtureOutput = Join-Path $fixtureRoot "artifacts"
$fixtureCache = Join-Path $fixtureRoot "cache"
$fixtureCardAssets = Join-Path $fixtureRoot "card-assets"
$fakeBin = Join-Path $fixtureRoot "fake-bin"
$commandLog = Join-Path $fixtureRoot "commands.log"
$originalPath = $env:PATH
$originalCommandLog = $env:L12_TEST_COMMAND_LOG
$originalToolPathFirst = $env:L12_TOOL_PATH_FIRST

try {
    New-Item -ItemType Directory -Path (Join-Path $fixtureRepo "ops\windows"), (Join-Path $fixtureRepo "scripts"), (Join-Path $fixtureRepo "TwelveLegions.Tests"), (Join-Path $fixtureRepo "opcgpro-vue\src\l12\site"), (Join-Path $fixtureRepo "opcgpro-vue\scripts"), (Join-Path $fixtureRepo "服务端WebSocket\TwelveLegions\Data"), $fixtureOutput, $fixtureCardAssets, $fakeBin -Force | Out-Null
    # Exercise real tar/gzip and Windows same-volume hard links entirely inside the gate fixture.
    $archiveTool = Join-Path $repoRoot 'ops/windows/New-L12CardArchive.ps1'
    $sample = Join-Path $fixtureRoot 'c'
    $null = New-Item -ItemType Directory -Path "$sample/src/cards","$sample/A","$sample/B","$sample/C","$sample/D","$sample/E"
    $version = 'a' * 64
    $name = "l12-card-assets-$version.tar.gz"
    Set-Content -LiteralPath "$sample/src/card-assets.manifest.json" -Value (@{assetVersion=$version}|ConvertTo-Json)
    Set-Content -LiteralPath "$sample/src/card-assets.preload.json" -Value '[]'
    Set-Content -LiteralPath "$sample/src/cards/a.webp" -Value 'fixture-a'
    $pair = @('A','B' | ForEach-Object -Parallel {
        try { & $using:archiveTool -Source "$using:sample/src" -Cache "$using:sample/o" `
            -Destination "$using:sample/$_/$using:name" -AssetVersion $using:version | ConvertFrom-Json }
        catch { throw "$($_.Exception.Message) $($_.ScriptStackTrace)" }
    } -ThrottleLimit 2)
    Assert-True ($pair.Count -eq 2 -and @($pair | Where-Object reuse).Count -eq 1 -and
        $pair[0].sha256 -eq $pair[1].sha256) 'Concurrent builds must publish exactly one card object.'
    $initial = $pair[0].sha256
    Assert-True ((Get-Item -LiteralPath "$sample/B/$name").LinkType -eq 'HardLink') 'Card reference must share the object.'
    # Exercise the upload boundary on both a cache miss and a cache hit.
    foreach ($mode in @('cold','warm')) {
        $destination = Join-Path (New-Item -ItemType Directory -Path "$sample/$mode").FullName $name
        $artifact = & $archiveTool -Source "$sample/src" -Cache "$sample/ci" -Destination $destination -AssetVersion $version -IndependentCopy | ConvertFrom-Json
        Assert-True ($artifact.reuse -eq ($mode -eq 'warm') -and $artifact.sha256 -eq $initial -and
            -not (Get-Item -LiteralPath $destination).LinkType) 'CI must export one independent file with the original digest.'
    }
    $refused = $false
    try { & $archiveTool -Source "$sample/src" -Cache "$sample/o" -Destination "$sample/B/$name" -AssetVersion $version -IndependentCopy }
    catch { $refused = $_.Exception.Message -like '*fresh destination*' }
    Assert-True ($refused -and (Get-Item -LiteralPath "$sample/B/$name").LinkType -eq 'HardLink') 'CI cannot adopt or replace a linked output.'
    Remove-Item -LiteralPath "$sample/A/$name" -Force
    (Get-Item -LiteralPath "$sample/src/cards/a.webp").LastWriteTimeUtc = [datetime]::UtcNow.AddDays(-5)
    $cold = & $archiveTool -Source "$sample/src" -Cache "$sample/x" -Destination "$sample/C/$name" -AssetVersion $version | ConvertFrom-Json
    Assert-True ($cold.sha256 -eq $initial) 'Timestamps must not change the archive digest.'
    $again = & $archiveTool -Source "$sample/src" -Cache "$sample/o" -Destination "$sample/A/$name" -AssetVersion $version | ConvertFrom-Json
    $surviving = [IO.File]::OpenRead("$sample/B/$name")
    try { $flags = [IO.File]::GetAttributes($surviving.SafeFileHandle) } finally { $surviving.Dispose() }
    Assert-True ($again.reuse -and ($flags -band [IO.FileAttributes]::ReadOnly)) 'A surviving reference must remain reusable.'
    Set-Content -LiteralPath "$sample/src/cards/a.webp" -Value 'fixture-b'
    $changed = & $archiveTool -Source "$sample/src" -Cache "$sample/o" -Destination "$sample/D/$name" -AssetVersion $version | ConvertFrom-Json
    Assert-True ($changed.sha256 -ne $initial -and (Get-FileHash -LiteralPath "$sample/B/$name").Hash -eq $initial) 'Card changes must preserve rollback bytes.'
    (Get-Item -LiteralPath "$sample/D/$name").IsReadOnly = $false
    Set-Content -LiteralPath "$sample/D/$name" -Value 'damaged'
    $rejected = $false
    try { & $archiveTool -Source "$sample/src" -Cache "$sample/o" -Destination "$sample/E/$name" -AssetVersion $version }
    catch { $rejected = $_.Exception.Message -like '*Corrupt card object*' }
    Assert-True ($rejected -and -not (Test-Path -LiteralPath "$sample/E/$name")) 'Corrupt archive was linked.'
    Write-Host '[L12 release gate] deterministic, shared and failure-closed card archives passed.'
    Copy-Item -LiteralPath $verifyScript -Destination (Join-Path $fixtureRepo "ops\windows\verify-l12.ps1") -Force
    New-Item -ItemType Directory -Path (Join-Path $fixtureRepo 'scripts/lib') -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $repoRoot 'scripts/lib/l12-test-storage.ps1') -Destination (Join-Path $fixtureRepo 'scripts/lib/l12-test-storage.ps1')
    Copy-Item -LiteralPath $cacheInitializer -Destination (Join-Path $fixtureRepo "ops\windows\Initialize-L12BuildEnvironment.ps1") -Force
    Copy-Item -LiteralPath (Join-Path $repoRoot 'ops/windows/L12GeneratedStorage.ps1') -Destination (Join-Path $fixtureRepo 'ops/windows/L12GeneratedStorage.ps1')
    Copy-Item -LiteralPath (Join-Path $repoRoot 'ops/windows/L12PlainDirectoryCopy.ps1') -Destination (Join-Path $fixtureRepo 'ops/windows/L12PlainDirectoryCopy.ps1')
    Copy-Item -LiteralPath $performanceExceptions -Destination (Join-Path $fixtureRepo "ops\performance-exceptions.json") -Force
    Copy-Item -LiteralPath $changeGateScript -Destination (Join-Path $fixtureRepo "scripts\verify-l12-change.ps1") -Force
    Copy-Item -LiteralPath $releaseLedgerScript -Destination (Join-Path $fixtureRepo "scripts\release-ledger.mjs") -Force
    Copy-Item -LiteralPath (Join-Path $repoRoot 'scripts/check-l12-card-face-contract.mjs') -Destination (Join-Path $fixtureRepo "scripts\check-l12-card-face-contract.mjs") -Force
    Copy-Item -LiteralPath (Join-Path $repoRoot 'scripts/release-status.mjs') -Destination (Join-Path $fixtureRepo "scripts\release-status.mjs") -Force
    Copy-Item -LiteralPath (Join-Path $repoRoot 'scripts/test-release-status.mjs') -Destination (Join-Path $fixtureRepo "scripts\test-release-status.mjs") -Force
    Copy-Item -LiteralPath (Join-Path $repoRoot 'opcgpro-vue/scripts/audit-l12-card-cdn.mjs') -Destination (Join-Path $fixtureRepo "opcgpro-vue\scripts\audit-l12-card-cdn.mjs") -Force
    foreach ($catalogFile in @('cards.s1.json','cards.s2.json','cards.st.json','cards.s3.json','cards.ex02.json','card-archive-assets.json')) {
        Copy-Item -LiteralPath (Join-Path $repoRoot "服务端WebSocket\TwelveLegions\Data\$catalogFile") `
            -Destination (Join-Path $fixtureRepo "服务端WebSocket\TwelveLegions\Data\$catalogFile") -Force
    }
    Copy-Item -LiteralPath $releaseLedgerRoot -Destination (Join-Path $fixtureRepo "release-ledger") -Recurse -Force
    Copy-Item -LiteralPath $generatedPlayerRelease -Destination (Join-Path $fixtureRepo "opcgpro-vue\src\l12\site\generatedPlayerRelease.ts") -Force
    $cardManifestPath = Join-Path $fixtureCardAssets "card-assets.manifest.json"
    $assetVersionA = Write-CardManifest -Path $cardManifestPath -Seed 'A'
    $assetVersionB = Write-CardManifest -Path $cardManifestPath -Seed 'B'
    $assetVersionA = Write-CardManifest -Path $cardManifestPath -Seed 'A'
    [IO.File]::WriteAllText((Join-Path $fixtureRepo "tracked.txt"), "clean fixture`n", [Text.Encoding]::ASCII)

    Invoke-GitChecked $fixtureRepo @("init", "--quiet")
    Invoke-GitChecked $fixtureRepo @("config", "user.email", "release-gate@example.invalid")
    Invoke-GitChecked $fixtureRepo @("config", "user.name", "L12 Release Gate")
    Invoke-GitChecked $fixtureRepo @("add", ".")
    Invoke-GitChecked $fixtureRepo @("commit", "--quiet", "-m", "release gate fixture")
    Push-Location $fixtureRepo
    try {
        $primaryBranch = (& git branch --show-current).Trim()
        if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($primaryBranch)) { throw "Unable to read fixture branch." }
    }
    finally { Pop-Location }

    Invoke-GitChecked $fixtureRepo @("switch", "--quiet", "-c", "release-probe")
    [IO.File]::WriteAllText((Join-Path $fixtureRepo "TwelveLegions.Tests\ReleaseGateProbe.cs"), "// committed card-effect probe`n", [Text.Encoding]::ASCII)
    Invoke-GitChecked $fixtureRepo @("add", "TwelveLegions.Tests/ReleaseGateProbe.cs")
    Invoke-GitChecked $fixtureRepo @("commit", "--quiet", "-m", "add card-effect probe")
    Invoke-GitChecked $fixtureRepo @("switch", "--quiet", $primaryBranch)
    [IO.File]::WriteAllText((Join-Path $fixtureRepo "first-parent.txt"), "first parent`n", [Text.Encoding]::ASCII)
    Invoke-GitChecked $fixtureRepo @("add", "first-parent.txt")
    Invoke-GitChecked $fixtureRepo @("commit", "--quiet", "-m", "advance first parent")
    Invoke-GitChecked $fixtureRepo @("merge", "--quiet", "--no-ff", "release-probe", "-m", "merge release probe")
    Push-Location $fixtureRepo
    try {
        $fixtureCommit = (& git rev-parse HEAD).Trim()
        if ($LASTEXITCODE -ne 0) { throw "Unable to read fixture merge commit." }
    }
    finally { Pop-Location }

    # With an empty porcelain status and no explicit ChangedPaths, Release must
    # classify the committed HEAD diff so card-effect declaration/atomic audits
    # remain active while the full runtime tests are still delegated only once.
    $fixtureChangeGate = Join-Path $fixtureRepo "scripts\verify-l12-change.ps1"
    $cleanReleasePlan = Invoke-ChildPowerShell -ScriptPath $fixtureChangeGate -Arguments @("-Level", "Release", "-DryRun")
    Assert-True ($cleanReleasePlan.ExitCode -eq 0) "Clean committed Release dry-run failed: $($cleanReleasePlan.Output)"
    Assert-True ($cleanReleasePlan.Output.Contains("TwelveLegions.Tests/ReleaseGateProbe.cs")) "Clean Release did not classify the committed HEAD diff."
    Assert-True ($cleanReleasePlan.Output.Contains("Public active predeclaration guard")) "Clean committed card-effect change dropped declaration audits."
    Assert-True ($cleanReleasePlan.Output.Contains("Atomic runtime zero-legacy audit")) "Clean committed card-effect change dropped the atomic audit."
    Assert-True (([regex]::Matches($cleanReleasePlan.Output, "Commit-level release verification \(no deployment\)")).Count -eq 1) "Clean Release must schedule the commit-level verifier exactly once."
    Assert-True (-not $cleanReleasePlan.Output.Contains("Low-latency performance architecture lock")) "Clean Release must not repeat the isolated build performance lock."
    foreach ($duplicateLabel in @("L12 full rule tests", "Platform persistence release gate", "Frontend production build")) {
        Assert-True (-not $cleanReleasePlan.Output.Contains($duplicateLabel)) "Clean Release still schedules duplicate work: $duplicateLabel"
    }

    foreach ($fakeCommand in @(
        @{ Name = "node"; ExitCode = 0 },
        @{ Name = "dotnet"; ExitCode = 91 },
        @{ Name = "npm"; ExitCode = 92 },
        @{ Name = "tar"; ExitCode = 93 }
    )) {
        Write-FakeCommand -Directory $fakeBin -Name $fakeCommand.Name -ExitCode $fakeCommand.ExitCode
    }
    $env:PATH = "$fakeBin$([IO.Path]::PathSeparator)$originalPath"
    # 构建初始化器会把 PATH 换成固定白名单（防 Win32 error 8），继承的 PATH 不再生效；
    # 合成垫片必须显式排在白名单之前，否则这些场景会去跑真实 dotnet/npm/tar。
    $env:L12_TOOL_PATH_FIRST = $fakeBin
    $env:L12_TEST_COMMAND_LOG = $commandLog

    $runtimeSourceCompatibility = "f" * 64

    $artifactDirectory = Join-Path $fixtureOutput $fixtureCommit
    New-Item -ItemType Directory -Path $artifactDirectory -Force | Out-Null
    $releaseArchive = Join-Path $artifactDirectory "l12-release-$fixtureCommit.tar.gz"
    $cardArchive = Join-Path $fixtureOutput "l12-card-assets-$assetVersionA.tar.gz"
    [IO.File]::WriteAllText($releaseArchive, "verified release", [Text.Encoding]::ASCII)
    [IO.File]::WriteAllText($cardArchive, "verified cards", [Text.Encoding]::ASCII)
    $releaseSha = (Get-FileHash -LiteralPath $releaseArchive -Algorithm SHA256).Hash.ToLowerInvariant()
    $cardSha = (Get-FileHash -LiteralPath $cardArchive -Algorithm SHA256).Hash.ToLowerInvariant()
    $cachedManifest = Join-Path $artifactDirectory "l12-release-$fixtureCommit.json"
    $fixtureNotesHash = (Get-FileHash -LiteralPath (Join-Path $fixtureRepo "opcgpro-vue\src\l12\site\generatedPlayerRelease.ts") -Algorithm SHA256).Hash.ToLowerInvariant()
    [ordered]@{
        schema = 3
        commit = $fixtureCommit
        deploymentDrainProtocol = 1
        requiresExternalStopPermit = $true
        runtimeDataCompatibility = "l12-runtime-v1"
        runtimeSourceCompatibility = $runtimeSourceCompatibility
        generatedAt = [DateTimeOffset]::UtcNow.ToString("O")
        releaseArchive = $releaseArchive
        releaseSha256 = $releaseSha
        cardAssetsHash = $assetVersionA
        cardAssetsArchive = $cardArchive
        cardAssetsSha256 = $cardSha
        releaseBaseCommit = ""
        playerReleaseNotesSha256 = $fixtureNotesHash
    } | ConvertTo-Json | Set-Content -LiteralPath $cachedManifest -Encoding utf8
    $validCachedManifestJson = Get-Content -LiteralPath $cachedManifest -Raw

    Remove-Item -LiteralPath $commandLog -Force -ErrorAction SilentlyContinue
    $fixtureVerify = Join-Path $fixtureRepo "ops\windows\verify-l12.ps1"
    $verifyArguments = @(
        "-OutputDirectory", $fixtureOutput,
        "-CacheRoot", $fixtureCache,
        "-CardAssetDirectory", $fixtureCardAssets
    )
    $cacheHit = Invoke-ChildPowerShell -ScriptPath $fixtureVerify -Arguments $verifyArguments
    Assert-True ($cacheHit.ExitCode -eq 0) "Valid commit/card cache was not reused: $($cacheHit.Output)"
    Assert-True ($cacheHit.Output.Contains($cachedManifest)) "Valid cache did not return its manifest path."
    $cacheHitCommands = if (Test-Path -LiteralPath $commandLog) { Get-Content -LiteralPath $commandLog -Raw } else { "" }
    Assert-True (-not $cacheHitCommands.Contains("dotnet ")) "Valid cache unexpectedly reran full rule tests."

    # A still-valid archive hash must not make a cache entry reusable after the
    # current card asset version changes.
    Write-CardManifest -Path $cardManifestPath -Seed 'B' | Out-Null
    Remove-Item -LiteralPath $commandLog -Force -ErrorAction SilentlyContinue
    $staleCardCache = Invoke-ChildPowerShell -ScriptPath $fixtureVerify -Arguments $verifyArguments
    Assert-True ($staleCardCache.ExitCode -ne 0) "Stale cardAssetsHash cache was incorrectly reused."
    Assert-True (-not $staleCardCache.Output.Contains($cachedManifest)) "Stale cardAssetsHash cache returned the old manifest."
    $staleCommands = if (Test-Path -LiteralPath $commandLog) { Get-Content -LiteralPath $commandLog -Raw } else { "" }
    Assert-True ($staleCommands.Contains("dotnet test")) "Card asset version mismatch did not fall through to fresh full verification."
    Assert-True ($staleCommands.Contains("LogFileName=rules.trx") -and $staleCommands.Contains("--results-directory")) "Full rules did not request an isolated TRX result."
    $failureEvidenceRoot = Join-Path (Join-Path $fixtureOutput "verification-evidence") $fixtureCommit
    $failureRuns = @(Get-ChildItem -LiteralPath $failureEvidenceRoot -Directory)
    Assert-True ($failureRuns.Count -eq 1) "Failed full verification did not retain one unique D-drive evidence run."
    $failureTiming = Get-Content -LiteralPath (Join-Path $failureRuns[0].FullName "timings.json") -Raw | ConvertFrom-Json
    Assert-True ($failureTiming.status -eq "failure" -and $failureTiming.stages.Count -eq 1 -and
        $failureTiming.stages[0].stage -eq "rules" -and -not $failureTiming.stages[0].passed -and
        -not $failureTiming.trxOmittedForBudget) "Failed rule stage did not retain its elapsed time, failure status and TRX intent."

    # A full evidence directory may omit optional TRX, but must still execute
    # the complete rule command and mark the omission in durable timing output.
    Remove-Item -LiteralPath $commandLog -Force -ErrorAction SilentlyContinue
    $budgetRun = Invoke-ChildPowerShell -ScriptPath $fixtureVerify -Arguments ($verifyArguments + @("-EvidenceBudgetBytes", "1"))
    Assert-True ($budgetRun.ExitCode -ne 0 -and $budgetRun.Output.Contains("不新增可选逐用例 TRX")) "Budgeted verification did not warn while continuing to the full rule suite."
    $budgetCommands = if (Test-Path -LiteralPath $commandLog) { Get-Content -LiteralPath $commandLog -Raw } else { "" }
    Assert-True ($budgetCommands.Contains("dotnet test") -and $budgetCommands.Contains("LogFileName=pass-proof.trx") -and -not $budgetCommands.Contains("LogFileName=rules.trx")) "Evidence budget changed coverage or dropped the mandatory cleanup pass proof. Commands: $budgetCommands Output: $($budgetRun.Output)"
    $budgetRuns = @(Get-ChildItem -LiteralPath $failureEvidenceRoot -Directory)
    Assert-True ($budgetRuns.Count -eq 2) "Budgeted verification did not retain a separate stage record."
    $budgetTimings = @($budgetRuns | ForEach-Object { Get-Content -LiteralPath (Join-Path $_.FullName "timings.json") -Raw | ConvertFrom-Json })
    Assert-True (@($budgetTimings | Where-Object { $_.trxOmittedForBudget -and $_.status -eq "failure" }).Count -eq 1) "Budgeted failure did not record that its TRX was omitted."

    # Invoke the real cached-artifact validator with JSON values that PowerShell
    # can coerce numerically. Only actual JSON Int32/Int64 values may reuse cache.
    foreach ($numericCase in @(
        @{ Field = 'schema'; Value = $true; Label = 'schema bool' },
        @{ Field = 'schema'; Value = '3'; Label = 'schema string' },
        @{ Field = 'schema'; Value = 3.4; Label = 'schema fractional' },
        @{ Field = 'deploymentDrainProtocol'; Value = $true; Label = 'protocol bool' },
        @{ Field = 'deploymentDrainProtocol'; Value = '1'; Label = 'protocol string' },
        @{ Field = 'deploymentDrainProtocol'; Value = 1.4; Label = 'protocol fractional' }
    )) {
        $malformedManifest = $validCachedManifestJson | ConvertFrom-Json
        $malformedManifest.PSObject.Properties[$numericCase.Field].Value = $numericCase.Value
        $malformedManifest | ConvertTo-Json | Set-Content -LiteralPath $cachedManifest -Encoding utf8
        Remove-Item -LiteralPath $commandLog -Force -ErrorAction SilentlyContinue
        $numericRejection = Invoke-ChildPowerShell -ScriptPath $fixtureVerify -Arguments $verifyArguments
        Assert-True ($numericRejection.ExitCode -ne 0 -and
            -not $numericRejection.Output.Contains($cachedManifest)) `
            "真实缓存 validator 接受了非精确 JSON 整数：$($numericCase.Label)"
        $numericCommands = if (Test-Path -LiteralPath $commandLog) { Get-Content -LiteralPath $commandLog -Raw } else { "" }
        Assert-True ($numericCommands.Contains('dotnet test')) `
            "非精确 JSON 整数没有使真实缓存 validator 失效并进入重新验证：$($numericCase.Label)"
    }
    [IO.File]::WriteAllText($cachedManifest, $validCachedManifestJson, [Text.UTF8Encoding]::new($false))

    # Both entry points must fail before audit/build/cache reuse when any tracked
    # or untracked content makes the commit identity ambiguous.
    Write-CardManifest -Path $cardManifestPath -Seed 'A' | Out-Null
    [IO.File]::WriteAllText((Join-Path $fixtureRepo "dirty-untracked.txt"), "dirty`n", [Text.Encoding]::ASCII)
    Remove-Item -LiteralPath $commandLog -Force -ErrorAction SilentlyContinue
    $dirtyVerify = Invoke-ChildPowerShell -ScriptPath $fixtureVerify -Arguments $verifyArguments
    Assert-True ($dirtyVerify.ExitCode -ne 0) "Direct verifier accepted a dirty worktree."
    Assert-True (-not $dirtyVerify.Output.Contains($cachedManifest)) "Direct verifier reused an old HEAD cache from a dirty worktree."
    $dirtyCommands = if (Test-Path -LiteralPath $commandLog) { Get-Content -LiteralPath $commandLog -Raw } else { "" }
    Assert-True ([string]::IsNullOrWhiteSpace($dirtyCommands)) "Dirty direct verification executed audit or build commands before failing."

    $dirtyRelease = Invoke-ChildPowerShell -ScriptPath $fixtureChangeGate -Arguments @(
        "-Level", "Release",
        "-CacheRoot", $fixtureCache
    )
    Assert-True ($dirtyRelease.ExitCode -ne 0) "Release change gate accepted a dirty worktree."
    Assert-True ($dirtyRelease.Output.Contains("clean committed tree")) "Dirty Release failure did not explain the clean-commit requirement."

    # An expired exception must reject even an otherwise valid cached archive,
    # before the test/build commands run and without deleting prior failure TRX.
    Remove-Item -LiteralPath (Join-Path $fixtureRepo "dirty-untracked.txt") -Force
    $fixtureExceptions = Join-Path $fixtureRepo "ops\performance-exceptions.json"
    $expiredDocument = Get-Content -LiteralPath $fixtureExceptions -Raw | ConvertFrom-Json
    # An empty real exception list is valid (the last two exceptions expired out
    # of the product). This isolated expiry probe must own its synthetic row.
    $expiredDocument.exceptions = @([pscustomobject]@{ id = 'expired-release-fixture'; expiresAt = '2020-01-01' })
    $expiredDocument | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $fixtureExceptions -Encoding utf8
    Invoke-GitChecked $fixtureRepo @("add", "ops/performance-exceptions.json")
    Invoke-GitChecked $fixtureRepo @("commit", "--quiet", "-m", "expired performance exception fixture")
    Push-Location $fixtureRepo
    try {
        $expiredCommit = (& git rev-parse HEAD).Trim()
        if ($LASTEXITCODE -ne 0) { throw "Unable to read expired fixture commit." }
    }
    finally { Pop-Location }
    $expiredArtifactDirectory = Join-Path $fixtureOutput $expiredCommit
    New-Item -ItemType Directory -Path $expiredArtifactDirectory -Force | Out-Null
    $expiredManifest = Join-Path $expiredArtifactDirectory "l12-release-$expiredCommit.json"
    [ordered]@{
        schema = 3
        commit = $expiredCommit
        deploymentDrainProtocol = 1
        requiresExternalStopPermit = $true
        runtimeDataCompatibility = "l12-runtime-v1"
        runtimeSourceCompatibility = $runtimeSourceCompatibility
        generatedAt = [DateTimeOffset]::UtcNow.ToString("O")
        releaseArchive = $releaseArchive
        releaseSha256 = $releaseSha
        cardAssetsHash = $assetVersionA
        cardAssetsArchive = $cardArchive
        cardAssetsSha256 = $cardSha
        releaseBaseCommit = ""
        playerReleaseNotesSha256 = $fixtureNotesHash
    } | ConvertTo-Json | Set-Content -LiteralPath $expiredManifest -Encoding utf8
    Remove-Item -LiteralPath $commandLog -Force -ErrorAction SilentlyContinue
    $expiredCache = Invoke-ChildPowerShell -ScriptPath $fixtureVerify -Arguments $verifyArguments
    Assert-True ($expiredCache.ExitCode -ne 0 -and $expiredCache.Output.Contains("请修正例外")) "Expired performance exception did not reject cached release reuse."
    Assert-True (-not $expiredCache.Output.Contains($expiredManifest)) "Expired performance exception returned a cached release manifest."
    $expiredCommands = if (Test-Path -LiteralPath $commandLog) { Get-Content -LiteralPath $commandLog -Raw } else { "" }
    Assert-True (-not $expiredCommands.Contains("dotnet test")) "Expired cached release started the full test run before explaining the exception."
}
finally {
    $env:PATH = $originalPath
    $env:L12_TEST_COMMAND_LOG = $originalCommandLog
    $env:L12_TOOL_PATH_FIRST = $originalToolPathFirst
    if (Test-Path -LiteralPath $fixtureRoot) {
        $resolvedFixtureRoot = (Resolve-Path -LiteralPath $fixtureRoot).Path
        $resolvedFixtureBase = [IO.Path]::GetFullPath($fixtureBase)
        if (-not $resolvedFixtureRoot.StartsWith($resolvedFixtureBase, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to clean fixture outside the governed temporary root: $resolvedFixtureRoot"
        }
        Remove-Item -LiteralPath $resolvedFixtureRoot -Recurse -Force
    }
}

Write-Host "[L12 release gate] dry-run single-pass, dirty-tree rejection, and commit/card cache binding passed."
