[CmdletBinding()]
param([string]$FixtureBase = "")

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Assert-True {
    param(
        [Parameter(Mandatory = $true)][bool]$Condition,
        [Parameter(Mandatory = $true)][string]$Message
    )
    if (-not $Condition) { throw $Message }
}

function Write-Utf8NoBom {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$Content
    )
    [IO.File]::WriteAllText($Path, $Content, [Text.UTF8Encoding]::new($false))
}

function Get-TextSha256 {
    param([Parameter(Mandatory = $true)][string]$Text)
    $algorithm = [Security.Cryptography.SHA256]::Create()
    try {
        return (($algorithm.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text)) |
            ForEach-Object { $_.ToString('x2') }) -join '')
    }
    finally { $algorithm.Dispose() }
}

function ConvertTo-MsysPath {
    param([Parameter(Mandatory = $true)][string]$Path)
    $full = [IO.Path]::GetFullPath($Path).Replace('\', '/')
    if ($full -match '^([A-Za-z]):/(.*)$') {
        return "/$($matches[1].ToLowerInvariant())/$($matches[2])"
    }
    return $full
}

function Get-BashPath {
    $bash = Get-Command bash -ErrorAction SilentlyContinue
    if ($bash) { return $bash.Source }
    $git = Get-Command git -ErrorAction Stop
    $gitRoot = Split-Path (Split-Path $git.Source -Parent) -Parent
    $bundledShell = Join-Path $gitRoot "usr\bin\sh.exe"
    if (-not (Test-Path -LiteralPath $bundledShell -PathType Leaf)) {
        throw "找不到可用于服务器发布行为模拟的 Bash。"
    }
    return $bundledShell
}

function Invoke-NativeCapture {
    param(
        [Parameter(Mandatory = $true)][string]$Executable,
        [Parameter(Mandatory = $true)][AllowEmptyString()][string[]]$Arguments,
        [AllowEmptyString()][string]$StandardInput = ""
    )
    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $Executable
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.RedirectStandardInput = $true
    foreach ($argument in $Arguments) { [void]$startInfo.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    [void]$process.Start()
    if ($StandardInput.Length -gt 0) { $process.StandardInput.Write($StandardInput) }
    $process.StandardInput.Close()
    $stdout = $process.StandardOutput.ReadToEnd()
    $stderr = $process.StandardError.ReadToEnd()
    $process.WaitForExit()
    [pscustomobject]@{ ExitCode = $process.ExitCode; Output = "$stdout$stderr" }
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$windowsDeploy = Join-Path $repoRoot "ops\windows\deploy-l12.ps1"
$targetHelper = Join-Path $repoRoot "ops\windows\L12DeployTarget.ps1"
$serverDeploy = Join-Path $repoRoot "ops\server\deploy-l12-release.sh"
$drainConsumer = Join-Path $repoRoot "ops\server\l12-deployment-drain-consumer.py"
$webAssetsNginx = Join-Path $repoRoot "ops\server\nginx-l12-web-assets.conf"
$webAssetsActivator = Join-Path $repoRoot "ops\server\activate-l12-web-assets.sh"
$sharePagesNginx = Join-Path $repoRoot "ops\server\nginx-l12-share-pages.conf"
$gzipNginx = Join-Path $repoRoot "ops\server\nginx-l12-gzip.conf"
$gzipActivator = Join-Path $repoRoot "ops\server\activate-l12-gzip.sh"
$upstreamKeepaliveNginx = Join-Path $repoRoot "ops\server\nginx-l12-upstream-keepalive.conf"
$upstreamKeepaliveActivator = Join-Path $repoRoot "ops\server\activate-l12-upstream-keepalive.sh"
$healthVerifier = Join-Path $repoRoot "ops\server\verify-l12-health.mjs"
$bashPath = Get-BashPath
$nodePath = (Get-Command node -ErrorAction Stop).Source
$powerShellPath = (Get-Command pwsh -ErrorAction SilentlyContinue)
if (-not $powerShellPath) { $powerShellPath = Get-Command powershell -ErrorAction Stop }

$fixtureBasePath = if ([string]::IsNullOrWhiteSpace($FixtureBase)) {
    [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
}
else {
    [IO.Path]::GetFullPath((Resolve-Path -LiteralPath $FixtureBase -ErrorAction Stop).Path)
}
$fixtureBasePath = $fixtureBasePath.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$fixtureRoot = Join-Path $fixtureBasePath "l12-deploy-behavior-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $fixtureRoot -Force | Out-Null
$suitePassed = $false

try {
    & (Join-Path $PSScriptRoot 'test-l12-deploy-retry-policy.ps1')
    if (-not $?) { throw 'Deployment retry behavior regression failed.' }
    . $targetHelper

    # Load only the pure Git binding function, never the mutating deployment body.
    $bindingTokens = $null
    $bindingErrors = $null
    $bindingAst = [Management.Automation.Language.Parser]::ParseFile($windowsDeploy,
        [ref]$bindingTokens, [ref]$bindingErrors)
    Assert-True ($bindingErrors.Count -eq 0) 'Deployment wrapper parse failed.'
    $bindingFunction = @($bindingAst.FindAll({ param($node)
        $node -is [Management.Automation.Language.FunctionDefinitionAst] -and
        $node.Name -ceq 'Test-L12AcceptedApplicationBinding'
    }, $false))
    Assert-True ($bindingFunction.Count -eq 1) 'Application binding function missing or ambiguous.'
    Invoke-Expression $bindingFunction[0].Extent.Text
    $bindingRoot = Join-Path $fixtureRoot 'application-binding'
    New-Item -ItemType Directory -Path $bindingRoot | Out-Null
    & git -C $bindingRoot init -q
    if ($LASTEXITCODE -ne 0) { throw 'Binding fixture Git initialization failed.' }
    & git -C $bindingRoot config user.name 'L12 synthetic verification'
    & git -C $bindingRoot config user.email 'synthetic@example.invalid'
    $bindingPaths = @('docs/HANDOFF.md','docs/TASK-LEDGER.md','docs/BUGFIX-REGISTRY.md',
        'docs/NEW-PLAYER-TUTORIAL-IMPLEMENTATION.md',
        'ops/windows/deploy-l12.ps1','ops/server/deploy-l12-release.sh','scripts/test-l12-deploy-behavior.ps1',
        'server.cs','opcgpro-vue/src/net.ts','release-ledger/entry.json','global.json',
        'appsettings.json','ops/server/deploy-l12-release.sh','docs/ARCHITECTURE-LOCK.md',
        'ops/qa/not-admitted.mjs')
    foreach ($bindingPath in $bindingPaths) {
        $file = Join-Path $bindingRoot $bindingPath
        New-Item -ItemType Directory -Path (Split-Path -Parent $file) -Force | Out-Null
        Write-Utf8NoBom $file 'base'
    }
    $qaBindingPaths = @('opcgpro-vue/scripts/qa-tutorial-candidate-images-20261023.mjs',
        'opcgpro-vue/scripts/test-testrun-pressure-current.mjs','opcgpro-vue/scripts/test-tutorial-deployed.mjs',
        'opcgpro-vue/scripts/test-tutorial-ui.mjs','opcgpro-vue/scripts/test-tutorial-wire-observer.mjs',
        'opcgpro-vue/scripts/testrun-pressure-finalizer.mjs','opcgpro-vue/scripts/tutorial-wire-observer.mjs',
        'ops/qa/restore-startup-drill.mjs','ops/qa/restore-startup-drill.py',
        'ops/qa/revalidate-pressure-clock-origin-3a376f17.mjs','ops/qa/test-restore-startup-drill.py','ops/qa/toolchain-sources.json')
    foreach ($bindingPath in $qaBindingPaths) {
        if($bindingPath -ceq 'ops/qa/restore-startup-drill.py'){continue} # Exercise a genuinely added named QA file.
        $file=Join-Path $bindingRoot $bindingPath
        New-Item -ItemType Directory -Path (Split-Path -Parent $file) -Force | Out-Null
        Write-Utf8NoBom $file 'base'
    }
    $bindingPaths += $qaBindingPaths
    $packagePath=Join-Path $bindingRoot 'opcgpro-vue/package.json'
    $basePackage=[ordered]@{name='synthetic';dependencies=@{test='1'};scripts=[ordered]@{
        'check:performance-architecture'='node check.mjs && node scripts/test-testrun-observation-policy.mjs';build='vite build'}}
    Write-Utf8NoBom $packagePath ($basePackage|ConvertTo-Json -Depth 8)
    & git -C $bindingRoot add -- .
    & git -C $bindingRoot commit -qm 'synthetic base'
    if ($LASTEXITCODE -ne 0) { throw 'Binding fixture base commit failed.' }
    $bindingBase = (& git -C $bindingRoot rev-parse HEAD).Trim()
    Assert-True (Test-L12AcceptedApplicationBinding $bindingRoot $bindingBase $bindingBase) 'Exact accepted application rejected.'
    $bindingCases = 1
    foreach ($bindingPath in $bindingPaths) {
        Write-Utf8NoBom (Join-Path $bindingRoot $bindingPath) 'changed'
        & git -C $bindingRoot add -- $bindingPath
        & git -C $bindingRoot commit -qm 'synthetic scoped change'
        if ($LASTEXITCODE -ne 0) { throw 'Binding fixture scoped commit failed.' }
        $bindingHead = (& git -C $bindingRoot rev-parse HEAD).Trim()
        $expectedBinding = $bindingPath -cin (@('docs/HANDOFF.md','docs/TASK-LEDGER.md',
            'docs/BUGFIX-REGISTRY.md','docs/NEW-PLAYER-TUTORIAL-IMPLEMENTATION.md',
            'ops/windows/deploy-l12.ps1','ops/server/deploy-l12-release.sh','scripts/test-l12-deploy-behavior.ps1') + $qaBindingPaths)
        Assert-True ((Test-L12AcceptedApplicationBinding $bindingRoot $bindingBase $bindingHead) -eq $expectedBinding) "Wrong application binding: $bindingPath"
        Assert-True (-not (Test-L12AcceptedApplicationBinding $bindingRoot $bindingHead $bindingBase)) 'Non-ancestor binding accepted.'
        $bindingCases += 2
        # Return the synthetic file to its base content without reset or checkout.
        Write-Utf8NoBom (Join-Path $bindingRoot $bindingPath) 'base'
        & git -C $bindingRoot add -- $bindingPath
        & git -C $bindingRoot commit -qm 'synthetic restore'
        if ($LASTEXITCODE -ne 0) { throw 'Binding fixture restore commit failed.' }
    }
    foreach ($badCommit in @('', 'HEAD', ('0' * 40), ($bindingBase + ';echo'))) {
        Assert-True (-not (Test-L12AcceptedApplicationBinding $bindingRoot $badCommit $bindingBase)) 'Malformed/unknown binding accepted.'
        $bindingCases++
    }
    foreach ($fault in @('exact-extra-qa','dependency','build-command','removed-original-check','extra-other-script')) {
        $package=($basePackage|ConvertTo-Json -Depth 8)|ConvertFrom-Json
        $package.scripts.'check:performance-architecture'='node check.mjs && node scripts/test-tutorial-wire-observer.mjs && node scripts/test-testrun-observation-policy.mjs'
        if($fault -ceq 'dependency'){$package.dependencies.test='2'}
        if($fault -ceq 'build-command'){$package.scripts.build='unknown build'}
        if($fault -ceq 'removed-original-check'){$package.scripts.'check:performance-architecture'='node scripts/test-tutorial-wire-observer.mjs'}
        if($fault -ceq 'extra-other-script'){$package.scripts|Add-Member -NotePropertyName unknown -NotePropertyValue 'node unknown.mjs'}
        Write-Utf8NoBom $packagePath ($package|ConvertTo-Json -Depth 8)
        & git -C $bindingRoot add -- opcgpro-vue/package.json
        & git -C $bindingRoot commit -qm 'synthetic package boundary'
        if($LASTEXITCODE -ne 0){throw 'Package boundary fixture commit failed'}
        $bindingHead=(& git -C $bindingRoot rev-parse HEAD).Trim()
        Assert-True ((Test-L12AcceptedApplicationBinding $bindingRoot $bindingBase $bindingHead) -eq ($fault -ceq 'exact-extra-qa')) "Package boundary: $fault"
        $bindingCases++
    }
    Write-Utf8NoBom $packagePath ($basePackage|ConvertTo-Json -Depth 8)
    & git -C $bindingRoot add -- opcgpro-vue/package.json
    & git -C $bindingRoot commit -qm 'restore synthetic package'
    & git -C $bindingRoot rm -q -- docs/HANDOFF.md
    & git -C $bindingRoot commit -qm 'synthetic deletion'
    $bindingHead = (& git -C $bindingRoot rev-parse HEAD).Trim()
    Assert-True (-not (Test-L12AcceptedApplicationBinding $bindingRoot $bindingBase $bindingHead)) 'Record deletion accepted as metadata-only.'
    $bindingCases++
    Write-Host "Accepted application package binding: $bindingCases cases passed; no remote operations."

    $pinnedFunction = @($bindingAst.FindAll({ param($node)
        $node -is [Management.Automation.Language.FunctionDefinitionAst] -and
        $node.Name -ceq 'Test-L12PinnedSharedGalleryBinding'
    }, $false))
    Assert-True ($pinnedFunction.Count -eq 1) 'Pinned shared-gallery binding function missing or ambiguous.'
    Invoke-Expression $pinnedFunction[0].Extent.Text

    # Exercise the one-off topology and manifest binding in an isolated local
    # repository. The production record stays fixed inside deploy-l12.ps1.
    $pinnedRoot = Join-Path $fixtureRoot 'pinned-shared-gallery-binding'
    New-Item -ItemType Directory -Path $pinnedRoot | Out-Null
    & git -C $pinnedRoot init -q
    if ($LASTEXITCODE -ne 0) { throw 'Pinned binding fixture Git initialization failed.' }
    & git -C $pinnedRoot config user.name 'L12 synthetic verification'
    & git -C $pinnedRoot config user.email 'synthetic@example.invalid'
    $pinnedProductPath = '服务端WebSocket/TwelveLegions/L12HttpReliability.cs'
    $pinnedQaPath = 'TwelveLegions.Platform.Tests/HttpTrafficReliabilityTests.cs'
    $pinnedChangedPaths = @($pinnedQaPath, 'docs/BUGFIX-REGISTRY.md', 'docs/HANDOFF.md',
        'docs/TASK-LEDGER.md', $pinnedProductPath)
    foreach ($path in $pinnedChangedPaths) {
        $file = Join-Path $pinnedRoot $path
        New-Item -ItemType Directory -Path (Split-Path -Parent $file) -Force | Out-Null
        Write-Utf8NoBom $file "base:$path"
    }
    & git -C $pinnedRoot add -- .
    & git -C $pinnedRoot commit -qm 'pinned base'
    if ($LASTEXITCODE -ne 0) { throw 'Pinned binding base commit failed.' }
    $pinnedBase = (& git -C $pinnedRoot rev-parse HEAD).Trim()

    foreach ($path in $pinnedChangedPaths) {
        Write-Utf8NoBom (Join-Path $pinnedRoot $path) "candidate:$path"
    }
    $pinnedLedgerPath = 'release-ledger/entries/20261026-shared-gallery-media-hotfix.json'
    $pinnedLedgerFile = Join-Path $pinnedRoot $pinnedLedgerPath
    New-Item -ItemType Directory -Path (Split-Path -Parent $pinnedLedgerFile) -Force | Out-Null
    Write-Utf8NoBom $pinnedLedgerFile '{"schema":1}'
    & git -C $pinnedRoot add -- .
    & git -C $pinnedRoot commit -qm 'pinned six-leaf candidate'
    if ($LASTEXITCODE -ne 0) { throw 'Pinned binding candidate commit failed.' }
    $pinnedCandidate = (& git -C $pinnedRoot rev-parse HEAD).Trim()
    $pinnedTree = (& git -C $pinnedRoot rev-parse "${pinnedCandidate}^{tree}").Trim()
    $pinnedRawChanges = @(& git -C $pinnedRoot -c core.quotepath=false diff-tree `
        --no-commit-id --raw -r --no-renames $pinnedCandidate --)
    Assert-True ($LASTEXITCODE -eq 0 -and $pinnedRawChanges.Count -eq 6) 'Pinned six-leaf fixture is not exact.'
    $pinnedProductBlob = (& git -C $pinnedRoot rev-parse "${pinnedCandidate}:$pinnedProductPath").Trim()
    $pinnedQaBlob = (& git -C $pinnedRoot rev-parse "${pinnedCandidate}:$pinnedQaPath").Trim()

    & git -C $pinnedRoot switch -q --detach $pinnedBase
    if ($LASTEXITCODE -ne 0) { throw 'Pinned reference checkout failed.' }
    Write-Utf8NoBom (Join-Path $pinnedRoot $pinnedProductPath) "candidate:$pinnedProductPath"
    Write-Utf8NoBom (Join-Path $pinnedRoot $pinnedQaPath) "candidate:$pinnedQaPath"
    & git -C $pinnedRoot add -- $pinnedProductPath $pinnedQaPath
    & git -C $pinnedRoot commit -qm 'pinned reference implementation'
    if ($LASTEXITCODE -ne 0) { throw 'Pinned reference commit failed.' }
    $pinnedReference = (& git -C $pinnedRoot rev-parse HEAD).Trim()
    Write-Utf8NoBom (Join-Path $pinnedRoot 'tool.txt') 'current main tool'
    & git -C $pinnedRoot add -- tool.txt
    & git -C $pinnedRoot commit -qm 'pinned current tool'
    if ($LASTEXITCODE -ne 0) { throw 'Pinned tool commit failed.' }
    $pinnedTool = (& git -C $pinnedRoot rev-parse HEAD).Trim()

    & git -C $pinnedRoot switch -q --detach $pinnedBase
    if ($LASTEXITCODE -ne 0) { throw 'Pinned seventh-leaf checkout failed.' }
    foreach ($path in $pinnedChangedPaths) {
        Write-Utf8NoBom (Join-Path $pinnedRoot $path) "candidate:$path"
    }
    New-Item -ItemType Directory -Path (Split-Path -Parent $pinnedLedgerFile) -Force | Out-Null
    Write-Utf8NoBom $pinnedLedgerFile '{"schema":1}'
    Write-Utf8NoBom (Join-Path $pinnedRoot 'seventh.txt') 'not admitted'
    & git -C $pinnedRoot add -- .
    & git -C $pinnedRoot commit -qm 'pinned seventh-leaf candidate'
    if ($LASTEXITCODE -ne 0) { throw 'Pinned seventh-leaf commit failed.' }
    $pinnedSeventh = (& git -C $pinnedRoot rev-parse HEAD).Trim()
    $pinnedSeventhTree = (& git -C $pinnedRoot rev-parse "${pinnedSeventh}^{tree}").Trim()

    function New-PinnedManifestFixture {
        param(
            [Parameter(Mandatory)][string]$Name,
            [Parameter(Mandatory)][string]$Commit,
            [Parameter(Mandatory)][string]$ReleaseBaseCommit,
            [int]$Schema = 3
        )
        $path = Join-Path $pinnedRoot $Name
        $content = [ordered]@{
            schema = $Schema
            deploymentDrainProtocol = 1
            requiresExternalStopPermit = $true
            runtimeDataCompatibility = 'l12-runtime-v1'
            runtimeSourceCompatibility = ('a' * 64)
            commit = $Commit
            releaseBaseCommit = $ReleaseBaseCommit
        } | ConvertTo-Json -Compress
        Write-Utf8NoBom $path $content
        [pscustomobject]@{
            Path = $path
            Manifest = $content | ConvertFrom-Json
            Sha256 = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
        }
    }

    $pinnedManifest = New-PinnedManifestFixture 'valid-manifest.json' $pinnedCandidate $pinnedBase
    $pinnedWrongCommitManifest = New-PinnedManifestFixture 'wrong-commit-manifest.json' $pinnedTool $pinnedBase
    $pinnedWrongBaseManifest = New-PinnedManifestFixture 'wrong-base-manifest.json' $pinnedCandidate $pinnedReference
    $pinnedWrongSchemaManifest = New-PinnedManifestFixture 'wrong-schema-manifest.json' $pinnedCandidate $pinnedBase 2
    $pinnedSeventhManifest = New-PinnedManifestFixture 'seventh-manifest.json' $pinnedSeventh $pinnedBase

    function Set-ValidPinnedBindingFixture {
        $script:L12PinnedSharedGalleryBinding = [ordered]@{
            ProductionBaseCommit = $pinnedBase
            ApplicationCommit = $pinnedCandidate
            ApplicationTree = $pinnedTree
            ReferenceCommit = $pinnedReference
            ReferenceProductBlob = $pinnedProductBlob
            ReferenceQaBlob = $pinnedQaBlob
            ProductPath = $pinnedProductPath
            QaPath = $pinnedQaPath
            ManifestSha256 = $pinnedManifest.Sha256
            ExpectedRawChanges = @($pinnedRawChanges)
        }
    }
    Set-ValidPinnedBindingFixture
    $pinnedCall = @{
        RepositoryRoot = $pinnedRoot
        ApplicationCommit = $pinnedCandidate
        ToolCommit = $pinnedTool
        ProductionBaseCommit = $pinnedBase
        Rollback = $false
        ExplicitArtifactManifest = $true
        ArtifactManifestPath = $pinnedManifest.Path
        Manifest = $pinnedManifest.Manifest
    }
    Assert-True (-not (Test-L12AcceptedApplicationBinding $pinnedRoot $pinnedCandidate $pinnedTool)) `
        'Pinned fixture unexpectedly selected the ordinary ancestor binding.'
    Assert-True (Test-L12PinnedSharedGalleryBinding @pinnedCall) 'Exact pinned shared-gallery binding rejected.'
    $pinnedCases = 1

    $case = @{} + $pinnedCall; $case.Rollback = $true
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted rollback.'; $pinnedCases++
    $case = @{} + $pinnedCall; $case.ExplicitArtifactManifest = $false
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted an implicit manifest.'; $pinnedCases++
    $case = @{} + $pinnedCall; $case.ProductionBaseCommit = $pinnedReference
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted the wrong live base.'; $pinnedCases++
    $case = @{} + $pinnedCall; $case.ApplicationCommit = $pinnedTool
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted the wrong application.'; $pinnedCases++
    $case = @{} + $pinnedCall; $case.ToolCommit = $pinnedBase
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted a tool without the reference ancestor.'; $pinnedCases++

    Set-ValidPinnedBindingFixture
    $script:L12PinnedSharedGalleryBinding.ManifestSha256 = '0' * 64
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @pinnedCall)) 'Pinned binding accepted the fail-closed digest placeholder.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    $script:L12PinnedSharedGalleryBinding.ManifestSha256 = $pinnedWrongCommitManifest.Sha256
    $case = @{} + $pinnedCall; $case.ArtifactManifestPath = $pinnedWrongCommitManifest.Path; $case.Manifest = $pinnedWrongCommitManifest.Manifest
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted the wrong manifest commit.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    $script:L12PinnedSharedGalleryBinding.ManifestSha256 = $pinnedWrongBaseManifest.Sha256
    $case = @{} + $pinnedCall; $case.ArtifactManifestPath = $pinnedWrongBaseManifest.Path; $case.Manifest = $pinnedWrongBaseManifest.Manifest
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted the wrong manifest release base.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    $script:L12PinnedSharedGalleryBinding.ManifestSha256 = $pinnedWrongSchemaManifest.Sha256
    $case = @{} + $pinnedCall; $case.ArtifactManifestPath = $pinnedWrongSchemaManifest.Path; $case.Manifest = $pinnedWrongSchemaManifest.Manifest
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted the wrong manifest schema.'; $pinnedCases++

    Set-ValidPinnedBindingFixture
    $script:L12PinnedSharedGalleryBinding.ProductionBaseCommit = $pinnedReference
    $script:L12PinnedSharedGalleryBinding.ManifestSha256 = $pinnedWrongBaseManifest.Sha256
    $case = @{} + $pinnedCall; $case.ProductionBaseCommit = $pinnedReference
    $case.ArtifactManifestPath = $pinnedWrongBaseManifest.Path; $case.Manifest = $pinnedWrongBaseManifest.Manifest
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted a candidate with the wrong parent.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    $script:L12PinnedSharedGalleryBinding.ApplicationCommit = $pinnedSeventh
    $script:L12PinnedSharedGalleryBinding.ApplicationTree = $pinnedSeventhTree
    $script:L12PinnedSharedGalleryBinding.ManifestSha256 = $pinnedSeventhManifest.Sha256
    $case = @{} + $pinnedCall; $case.ApplicationCommit = $pinnedSeventh
    $case.ArtifactManifestPath = $pinnedSeventhManifest.Path; $case.Manifest = $pinnedSeventhManifest.Manifest
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @case)) 'Pinned binding accepted a seventh leaf.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    $changedRaw = @($pinnedRawChanges); $changedRaw[0] = $changedRaw[0].Replace(" M`t", " A`t")
    $script:L12PinnedSharedGalleryBinding.ExpectedRawChanges = $changedRaw
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @pinnedCall)) 'Pinned binding accepted the wrong leaf status.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    $changedRaw = @($pinnedRawChanges); $changedRaw[0] = $changedRaw[0].Replace($pinnedQaBlob, ('f' * 40))
    $script:L12PinnedSharedGalleryBinding.ExpectedRawChanges = $changedRaw
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @pinnedCall)) 'Pinned binding accepted the wrong leaf blob.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    $script:L12PinnedSharedGalleryBinding.ReferenceProductBlob = (& git -C $pinnedRoot rev-parse "${pinnedBase}:$pinnedProductPath").Trim()
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @pinnedCall)) 'Pinned binding accepted the wrong reference product blob.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    $script:L12PinnedSharedGalleryBinding.ApplicationTree = 'f' * 40
    Assert-True (-not (Test-L12PinnedSharedGalleryBinding @pinnedCall)) 'Pinned binding accepted the wrong candidate tree.'; $pinnedCases++
    Set-ValidPinnedBindingFixture
    Write-Host "Pinned shared-gallery binding: $pinnedCases cases passed; no remote operations."

    $deployBindingSource = Get-Content -LiteralPath $windowsDeploy -Raw
    $normalModeText = '$applicationBindingMode = ''accepted-ancestor'''
    $pinnedCallText = '$acceptedApplicationBinding = Test-L12PinnedSharedGalleryBinding'
    $pinnedModeText = '$applicationBindingMode = ''pinned-shared-gallery'''
    $pinnedLogText = '[L12 部署] 仅消费固定 8300 窄包：$commit；工具主线其余产品不部署，工具HEAD：$toolCommit'
    $normalLogText = '[L12 部署] 复用完整验收的同一应用包：$commit；后续仅具名记录/Windows发布工具，工具HEAD：$toolCommit'
    $normalModeIndex = $deployBindingSource.IndexOf($normalModeText, [StringComparison]::Ordinal)
    $pinnedCallIndex = $deployBindingSource.IndexOf($pinnedCallText, [StringComparison]::Ordinal)
    $pinnedModeIndex = $deployBindingSource.IndexOf($pinnedModeText, [StringComparison]::Ordinal)
    Assert-True ($normalModeIndex -ge 0 -and $normalModeIndex -lt $pinnedCallIndex -and
        $pinnedCallIndex -lt $pinnedModeIndex) 'Pinned fallback does not select its explicit binding mode.'
    Assert-True (([regex]::Matches($deployBindingSource, [regex]::Escape($pinnedLogText))).Count -eq 1 -and
        ([regex]::Matches($deployBindingSource, [regex]::Escape($normalLogText))).Count -eq 1 -and
        $deployBindingSource.Contains("if (`$applicationBindingMode -ceq 'pinned-shared-gallery')")) `
        'Pinned and ordinary accepted-package logs are not separated by binding mode.'
    Write-Host 'Pinned application selection and dual-mode deployment logs passed.'

    $serverDeploySource = Get-Content -LiteralPath $serverDeploy -Raw
    $stopFunction = [regex]::Match($serverDeploySource, '(?ms)^stop_service_and_confirm\(\) \{\r?\n.*?^\}')
    Assert-True ($stopFunction.Success) 'Actual normal-stop confirmation helper is missing.'
    $stopProbe = Join-Path $fixtureRoot 'actual-normal-stop-confirmation.sh'
    $stopProbeBody = @'
set -eu
service_name=fixture.service
fault="$1"
systemctl() {
  if [ "$1" = stop ]; then
    [ "$fault" != stop-exit ] || return 73
    return 0
  fi
  [ "$1" = show ] || return 2
  property="$3"
  [ "$fault:$property" != query-failure:Result ] || return 9
  [ "$fault:$property" != missing:Result ] || return 0
  case "$fault:$property" in
    failed:ActiveState) printf 'failed\n'; return 0 ;;
    active:ActiveState) printf 'active\n'; return 0 ;;
    duplicate:ActiveState) printf 'inactive\ninactive\n'; return 0 ;;
    running:SubState) printf 'running\n'; return 0 ;;
    pid:MainPID) printf '101\n'; return 0 ;;
    malformed-pid:MainPID) printf '00\n'; return 0 ;;
    timeout:Result) printf 'timeout\n'; return 0 ;;
    exit-code:Result) printf 'exit-code\n'; return 0 ;;
    status:ExecMainStatus) printf '9\n'; return 0 ;;
  esac
  case "$property" in
    ActiveState) printf 'inactive\n' ;;
    SubState) printf 'dead\n' ;;
    MainPID|ExecMainStatus) printf '0\n' ;;
    Result) printf 'success\n' ;;
    *) return 2 ;;
  esac
}
stop_service_and_confirm
'@
    Write-Utf8NoBom $stopProbe ((($stopFunction.Value -replace "`r", ''), $stopProbeBody) -join "`n")
    foreach ($fault in @('normal', 'failed', 'active', 'duplicate', 'running', 'pid', 'malformed-pid',
            'timeout', 'exit-code', 'status', 'missing', 'query-failure', 'stop-exit')) {
        $stopResult = Invoke-NativeCapture -Executable $bashPath -Arguments @(
            (ConvertTo-MsysPath $stopProbe), $fault)
        Assert-True (($stopResult.ExitCode -eq 0) -eq ($fault -eq 'normal')) "Stop result '$fault' was misclassified."
        if ($fault -eq 'stop-exit') { Assert-True ($stopResult.ExitCode -eq 73) 'The real stop failure exit code was lost.' }
    }
    $drainConsumerSource = Get-Content -LiteralPath $drainConsumer -Raw
    $webAssetsActivatorSource = Get-Content -LiteralPath $webAssetsActivator -Raw
    $webAssetsNginxSource = Get-Content -LiteralPath $webAssetsNginx -Raw
    $sharePagesNginxSource = Get-Content -LiteralPath $sharePagesNginx -Raw
    Assert-True ($webAssetsNginxSource.Contains('location ^~ /assets/') -and $webAssetsNginxSource.Contains('root /opt/legion12-web-assets;')) `
        "正式 Nginx 未使用共享前端哈希资源入口。"
    $webAssetLocation = [regex]::Match($webAssetsNginxSource, 'location\s+\^~\s+/assets/\s*\{(?<body>.*?)\}', [Text.RegularExpressions.RegexOptions]::Singleline)
    Assert-True ($webAssetLocation.Success -and $webAssetLocation.Groups['body'].Value.Contains('try_files $uri =404;') -and -not $webAssetLocation.Groups['body'].Value.Contains('index.html')) `
        "正式 /assets 缺失资源仍可能回退到 HTML。"
    Assert-True ($webAssetsNginxSource.Contains('max-age=31536000, immutable') -and $webAssetsNginxSource.Contains('location = /index.html') -and $webAssetsNginxSource.Contains('Cache-Control "no-cache"')) `
        "正式哈希资源或 HTML 缓存策略不符合兼容边界。"
    $audioLocation = [regex]::Match($webAssetsNginxSource, 'location\s+\^~\s+/audio/\s*\{(?<body>.*?)\}', [Text.RegularExpressions.RegexOptions]::Singleline)
    Assert-True ($audioLocation.Success -and $audioLocation.Groups['body'].Value.Contains('root /opt/legion12-test/opcgpro-vue/dist;') -and
        $audioLocation.Groups['body'].Value.Contains('try_files $uri =404;') -and $audioLocation.Groups['body'].Value.Contains('etag on;')) `
        "正式音乐必须由当前静态目录提供，保留校验标记且缺失时返回404。"
    Assert-True ($audioLocation.Groups['body'].Value.Contains('expires 1d;') -and
        -not $audioLocation.Groups['body'].Value.Contains('add_header ') -and
        -not $audioLocation.Groups['body'].Value.Contains('immutable') -and
        -not $audioLocation.Groups['body'].Value.Contains('index.html')) `
        "固定名称音乐必须使用一天有界缓存，不能永久缓存或回退HTML。"
    Assert-True ($serverDeploySource.Contains('find "${static_web_assets_dir}/${public_prefix}" -type d -exec chmod 0755 {} +')) `
        "正式发布没有规范多级 UTF-8 前端资源目录的 Web 读取权限。"
    Assert-True ($serverDeploySource.Contains('chmod 0755 "$prefix_path"') -and $serverDeploySource.Contains('for component in "${prefix_components[@]}"')) `
        "正式发布没有规范共享资源根目录及公开前缀的逐级 Web 读取权限。"
    Assert-True ($webAssetsActivatorSource.Contains('include /etc/nginx/snippets/legion12-web-assets.conf;') -and
        $webAssetsActivatorSource.Contains('production HTTPS host marker is not unique') -and
        $webAssetsActivatorSource.Contains('trap rollback EXIT ERR INT TERM')) `
        "正式前端哈希资源路由激活器缺少唯一站点定位或失败回滚。"
    Assert-True (([regex]::Matches($sharePagesNginxSource, 'proxy_hide_header Cache-Control;')).Count -eq 4 -and ([regex]::Matches($sharePagesNginxSource, 'add_header Cache-Control "no-cache" always;')).Count -eq 4) `
        "正式分享页 HTML 没有统一覆盖为 no-cache。"
    $gzipNginxSource = Get-Content -LiteralPath $gzipNginx -Raw
    $gzipActivatorSource = Get-Content -LiteralPath $gzipActivator -Raw
    $upstreamKeepaliveNginxSource = Get-Content -LiteralPath $upstreamKeepaliveNginx -Raw
    $upstreamKeepaliveActivatorSource = Get-Content -LiteralPath $upstreamKeepaliveActivator -Raw
    Assert-True ($gzipNginxSource.Contains('gzip on;') -and $gzipNginxSource.Contains('gzip_proxied any;') -and $gzipNginxSource.Contains('gzip_vary on;') -and $gzipNginxSource.Contains('gzip_comp_level 5;') -and $gzipNginxSource.Contains('gzip_min_length 1024;') -and $gzipNginxSource.Contains('image/svg+xml;')) `
        "正式主站文本资产 gzip 允许清单或阈值缺失。"
    $gzipTypeList = [regex]::Match($gzipNginxSource, 'gzip_types(?<list>.*?);', [Text.RegularExpressions.RegexOptions]::Singleline).Groups['list'].Value
    Assert-True ($gzipTypeList.Contains('application/javascript') -and $gzipTypeList.Contains('application/json') -and -not ($gzipTypeList -match 'image/(jpeg|png|webp|avif|gif)|video/|audio/|font/')) `
        "正式 gzip 允许清单包含已压缩格式或缺少文本类型。"
    Assert-True (-not ($gzipNginxSource -match '(?m)^\s*add_header\b') -and -not ($gzipNginxSource -match '(?m)^\s*location\b')) `
        "正式 gzip 片段混入 add_header 或 location 会改变既有头继承与路由。"
    Assert-True ($upstreamKeepaliveNginxSource.Contains('upstream l12_app_main {') -and $upstreamKeepaliveNginxSource.Contains('server 127.0.0.1:8083;') -and $upstreamKeepaliveNginxSource.Contains('keepalive 32;') -and -not $upstreamKeepaliveNginxSource.Contains('server {')) `
        "正式 upstream keepalive 池缺失或混入 server 块。"
    Assert-True ($gzipActivatorSource.Contains('include /etc/nginx/snippets/legion12-gzip.conf;') -and $gzipActivatorSource.Contains('production HTTPS host marker is not unique') -and $gzipActivatorSource.Contains('trap rollback EXIT ERR INT TERM') -and $gzipActivatorSource.Contains('add_header: it would shadow inherited header sets')) `
        "正式 gzip 激活器缺少唯一站点定位、add_header 拒绝或失败回滚。"
    Assert-True ($upstreamKeepaliveActivatorSource.Contains('include /etc/nginx/snippets/legion12-upstream-keepalive.conf;') -and $upstreamKeepaliveActivatorSource.Contains('http block marker is missing or ambiguous') -and $upstreamKeepaliveActivatorSource.Contains('proxy_set_header Connection "";') -and $upstreamKeepaliveActivatorSource.Contains('trap rollback EXIT ERR INT TERM')) `
        "正式 upstream keepalive 激活器缺少 http 上下文定位、keepalive 三件套或失败回滚。"
    # Exercise only the real draft location editor and pre-reload check on local text.
    $editor = [regex]::Match($upstreamKeepaliveActivatorSource, "(?s)<<'DRAFT_PROXY'\r?\n(.*?)\r?\nDRAFT_PROXY")
    $gate = [regex]::Match($upstreamKeepaliveActivatorSource, '(?ms)^for version in .*?^done(?=\r?\nsystemctl reload nginx)')
    Assert-True ($editor.Success -and $gate.Success) 'Draft proxy editor or pre-reload check is missing.'
    $python = Get-Command python -ErrorAction SilentlyContinue
    if (-not $python) { $python = Get-Command python3 -ErrorAction Stop }
    $editorFile = Join-Path $fixtureRoot 'draft-proxy.py'
    $siteFile = Join-Path $fixtureRoot 'draft-proxy.conf'
    Write-Utf8NoBom $editorFile $editor.Groups[1].Value
    $site = @(
        'server {'
        '    server_name legion-12.com;'
        '    location = /api/admin/site/media { client_max_body_size 64m; }'
        '    location /api/ {'
        '        client_max_body_size 1m;'
        '        allow 127.0.0.1;'
        '        deny all;'
        '        proxy_set_header Host $host;'
        '        proxy_set_header Connection "";'
        '        proxy_pass http://l12_app_main;'
        '    }'
        '    location /ws { proxy_set_header Upgrade $http_upgrade; }'
        '}'
    ) -join "`n"
    $routes = @('/api/admin/v1/content/rules.rulings/draft', '/api/admin/v1/content/draft-batch',
        '/api/admin/content/rules.rulings/draft', '/api/admin/content/draft-batch')
    $children = ($routes | ForEach-Object { "        location = $_ { client_max_body_size 20m; proxy_pass http://l12_app_main; }" }) -join "`n"
    $target = '        proxy_pass http://l12_app_main;'
    foreach ($header in @('location /api/', 'location ^~ /api/')) {
        $original = $site.Replace('location /api/', $header)
        $expected = $original.Replace($target, "$target`n$children")
        Write-Utf8NoBom $siteFile $original
        foreach ($attempt in 1..2) {
            $result = Invoke-NativeCapture $python.Source @('-B', $editorFile, $siteFile, 'l12_app_main')
            Assert-True ($result.ExitCode -eq 0 -and [IO.File]::ReadAllText($siteFile) -ceq $expected) "Draft proxy pass $attempt changed unrelated settings or failed. $($result.Output)"
        }
    }
    foreach ($invalid in @(
        $site.Replace('legion-12.com', 'other.invalid')
        $site.Replace('/api/', '/else/')
        $site.Replace('l12_app_main', 'other_backend')
        $site.Replace($target, "        rewrite ^ /other break;`n$target")
        $site.Replace('location /ws', 'location ^~ /api/admin/')
        $site.Replace('location /ws', 'location ~* ^/api/admin/')
        $site.Replace('location /ws', 'location = /api/admin/v1/content/draft-batch')
        $site.Replace('location /ws', 'location /api/')
        $expected.Replace('20m;', '21m;')
    )) {
        Write-Utf8NoBom $siteFile $invalid
        $result = Invoke-NativeCapture $python.Source @('-B', $editorFile, $siteFile, 'l12_app_main')
        Assert-True ($result.ExitCode -ne 0 -and [IO.File]::ReadAllText($siteFile) -ceq $invalid) 'Draft proxy editor accepted or modified an unexpected site.'
    }
    $probe = 'PATH=/usr/bin:$PATH; upstream_name=l12_app_main; fail() { exit 1; }; nginx_dump="$(cat)"' + "`n" + $gate.Value.Replace("`r", '')
    foreach ($dump in @($expected, $expected.Replace('rules.rulings/draft', 'another/draft'))) {
        $result = Invoke-NativeCapture $bashPath @('-c', $probe) $dump
        Assert-True (($result.ExitCode -eq 0) -eq ($dump -ceq $expected)) 'Draft proxy pre-reload validation did not enforce all four routes.'
    }

    # Run only the real budget preflight. No deployment commands or database access.
    $budgetBlock = [regex]::Match($serverDeploySource, '(?ms)^readonly runtime_proof_timeout_seconds=.*?(?=^\[\[ "\$web_asset_retention_minutes")')
    Assert-True $budgetBlock.Success 'Runtime budget preflight missing.'
    $budgetProbe = @'
set -eu
fail() { exit 2; }
unset L12_RUNTIME_PROOF_TIMEOUT_SECONDS L12_RUNTIME_PROOF_LIMIT_SECONDS
if [[ "$1" != default ]]; then export L12_RUNTIME_PROOF_TIMEOUT_SECONDS="$1"; fi
if [[ "$2" != default ]]; then export L12_RUNTIME_PROOF_LIMIT_SECONDS="$2"; fi
'@
    $budgetProbe += ("`n" + $budgetBlock.Value + 'printf "%s/%s/%s" "$runtime_proof_timeout_seconds" "$L12_RUNTIME_PROOF_LIMIT_SECONDS" "$runtime_proof_limit_ms"')
    foreach ($case in @(
        'default,default,900/840/840000','311,310,311/310/310000','900,899,900/899/899000',
        '900,300','900,309','310,310','840,default','900,900','901,840','900,0310',
        '900,','900,invalid','900,999999999999999999999',',840'
    )) {
        $inputs = $case.Split(',')
        $result = Invoke-NativeCapture -Executable $bashPath -Arguments @(
            '-c', ($budgetProbe.Replace("`r", '')), 'budget', $inputs[0], $inputs[1])
        if ($inputs.Count -eq 3) {
            Assert-True ($result.ExitCode -eq 0 -and $result.Output -ceq $inputs[2]) "Budget propagation mismatch for $case"
        } else {
            Assert-True ($result.ExitCode -eq 2) "Invalid runtime budget accepted for $case"
        }
    }
    Assert-True ($serverDeploySource.Contains('runtime_proof_timeout_seconds="${L12_RUNTIME_PROOF_TIMEOUT_SECONDS-900}"') -and
        $serverDeploySource.Contains('timeout "$runtime_proof_timeout_seconds" python3 -B "$runtime_verifier"')) `
        "停服数据库证明没有使用受界 900 秒可配置外层超时。"
    Assert-True ($serverDeploySource.Contains('runtimeProofFailureCode=%s')) `
        "停服数据库证明失败现场没有持久化常量原因码。"
    Assert-True ($drainConsumerSource.Contains('LOOPBACK_PORT = 8083') -and
        -not $drainConsumerSource.Contains('8084') -and $drainConsumerSource.Contains('sys.stdin.buffer.read')) `
        "部署排空消费者没有固定到正式 8083 或没有仅从 stdin 读取会话。"
    Assert-True ($serverDeploySource.Contains('l12-deployment-drain-consumer.py') -and
        $serverDeploySource.Contains('deployment_recovery_reserve_seconds=900') -and
        $serverDeploySource.Contains('"rollback"') -and $serverDeploySource.Contains('systemctl show --property MainPID --value')) `
        "服务器标准 deploy/rollback 没有接入有界排空消费者、截止时间或精确进程更换证明。"
    Assert-True ($serverDeploySource.Contains('health_attempts="${L12_DEPLOY_HEALTH_ATTEMPTS:-90}"') -and
        $serverDeploySource.Contains('system_upload_reserve_bytes=$((256 * 1024 * 1024))') -and
        $serverDeploySource.Contains('systemIncomingBytes=${incoming_bytes}') -and
        $serverDeploySource.Contains('prepare-storage </opt|/www/legion12> [incomingBytes] [reserveBytes] [sourceSha256]')) `
        "服务器标准入口没有延长生产健康窗口或在上传前记录同源容量预检回执。"
    Assert-True ($serverDeploySource.Contains('runtimeSourceCompatibility') -and
        $serverDeploySource.Contains('target_runtime_source_compatibility') -and
        $serverDeploySource.Contains('current_runtime_source_compatibility')) `
        "服务器 rollback 没有把目标与当前活动包绑定到同一 runtime 源兼容指纹。"
    $finalFenceRemoval = $serverDeploySource.IndexOf('remove_sandbox_fence_and_confirm || fail')
    $finalOpen = $serverDeploySource.IndexOf('if cancel_restarted_drain "$commit"')
    Assert-True ($finalFenceRemoval -ge 0 -and $finalFenceRemoval -lt $finalOpen) `
        "最终沙盒围栏没有在 exact cancel/Open 业务成功线性化之前严格清除。"
    $restartHealthFunction = $serverDeploySource.IndexOf('wait_for_restarted_local_health()')
    $restartHealthCall = $serverDeploySource.IndexOf('wait_for_restarted_local_health "$commit"')
    $restartDrainObserve = $serverDeploySource.IndexOf('if [[ "$force_activity_excluded" -eq 1 ]]; then')
    Assert-True ($restartHealthFunction -ge 0 -and $restartHealthCall -ge 0 -and
        $restartHealthCall -lt $restartDrainObserve) `
        "重启后没有先等待同一提交的本机健康接口再读取排空围栏，启动竞态可能被误记为人工对账阻断。"
    foreach ($reasonCode in @(
        "TIME_BUDGET_EXCEEDED", "SNAPSHOT_NOT_LATEST", "PERSISTENT_FACTS_CHANGED",
        "BACKUP_CHECKSUM_CHANGED", "SQLITE_INTEGRITY_REJECTED", "SCHEMA_CONTRACT_REJECTED",
        "UNSAFE_PATH_OR_FILE_SET", "SQLITE_READ_UNAVAILABLE", "PROOF_REJECTED", "EXTERNAL_TIMEOUT"
    )) {
        Assert-True ($serverDeploySource.Contains($reasonCode)) "停服数据库证明编排缺少固定原因码：$reasonCode"
    }

    foreach ($accepted in @("root@legion-12.com", "root@154.201.80.91")) {
        $endpoint = Resolve-L12ProductionEndpoint -RemoteServer $accepted
        Assert-True ($endpoint.TrustedHostKeyAlias -eq "154.201.80.91") "合法生产目标没有固定到新机主机密钥别名：$accepted"
    }
    foreach ($rejected in @(
        "root@38.76.208.25",
        "root@103.146.230.37",
        "root@example.com",
        "operator@legion-12.com",
        "root@legion-12.com:22",
        "-o@legion-12.com"
    )) {
        $wasRejected = $false
        try { Resolve-L12ProductionEndpoint -RemoteServer $rejected | Out-Null }
        catch { $wasRejected = $true }
        Assert-True $wasRejected "生产目标白名单错误接受：$rejected"
    }

    $invalidEntrypoint = Invoke-NativeCapture -Executable $powerShellPath.Source -Arguments @(
        "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $windowsDeploy,
        "-Server", "root@103.146.230.37", "-DryRun"
    )
    Assert-True ($invalidEntrypoint.ExitCode -ne 0) "Windows 正式部署入口接受了退役旧机。"
    Assert-True ($invalidEntrypoint.Output.Contains("拒绝向非当前生产节点部署")) "旧机拒绝没有发生在部署入口的前置目标门禁。"
    Assert-True (-not $invalidEntrypoint.Output.Contains("同步并核对 GitHub main")) "旧机目标在拒绝前已进入同步/远程阶段。"

    $sshFixture = Join-Path $fixtureRoot "ssh"
    $identityFixture = Join-Path $sshFixture "separate-identity"
    New-Item -ItemType Directory -Path $sshFixture, $identityFixture -Force | Out-Null
    $keyPath = Join-Path $identityFixture "host"
    $keygen = Invoke-NativeCapture -Executable (Get-Command ssh-keygen -ErrorAction Stop).Source -Arguments @(
        "-q", "-t", "ed25519", "-N", "", "-f", $keyPath
    )
    Assert-True ($keygen.ExitCode -eq 0) "SSH 主机指纹夹具生成失败：$($keygen.Output)"
    $publicKeyParts = (Get-Content -LiteralPath "$keyPath.pub" -Raw).Trim().Split(' ')
    $knownHosts = Join-Path $sshFixture "known_hosts"
    Write-Utf8NoBom $knownHosts "154.201.80.91 $($publicKeyParts[0]) $($publicKeyParts[1])`n"
    $sshOptions = @(Resolve-L12SshOptions -RepositoryRoot $repoRoot -RemoteServer "root@legion-12.com" -KnownHostsFile $knownHosts)
    Assert-True ($sshOptions -contains "StrictHostKeyChecking=yes") "生产 SSH 没有严格主机密钥校验。"
    Assert-True ($sshOptions -contains "HostName=154.201.80.91") "生产 SSH 没有固定连接新机 IP。"
    Assert-True ($sshOptions -contains "HostKeyAlias=154.201.80.91") "生产主域没有固定使用新机 IP 指纹。"
    $explicitSshOptions = @(Resolve-L12SshOptions -RepositoryRoot $repoRoot `
        -RemoteServer "root@legion-12.com" -KnownHostsFile $knownHosts -IdentityFile $keyPath)
    $resolvedExplicitIdentity = (Resolve-Path -LiteralPath $keyPath).Path
    Assert-True ($explicitSshOptions -contains "IdentitiesOnly=yes") "显式 SSH identity 没有限制为唯一身份。"
    Assert-True ($explicitSshOptions -contains $resolvedExplicitIdentity) "显式 SSH identity 未进入独立参数数组。"
    $missingIdentityRejected = $false
    try {
        Resolve-L12SshOptions -RepositoryRoot $repoRoot -RemoteServer "root@legion-12.com" `
            -KnownHostsFile $knownHosts -IdentityFile (Join-Path $identityFixture "missing") | Out-Null
    }
    catch { $missingIdentityRejected = $_.Exception.Message.Contains("identity 文件不存在") }
    Assert-True $missingIdentityRejected "不存在的显式 SSH identity 没有失败关闭。"
    $deployCommand = Get-Command -Name $windowsDeploy -ErrorAction Stop
    Assert-True ($deployCommand.Parameters.ContainsKey("KnownHostsFile")) "Windows 部署入口未公开 known_hosts 参数。"
    Assert-True ($deployCommand.Parameters.ContainsKey("IdentityFile")) "Windows 部署入口未公开 identity 参数。"
    Assert-True ($deployCommand.Parameters.ContainsKey("ServerArtifactRoot")) "Windows 部署入口未公开固定服务器制品根参数。"
    $artifactRootParameter = $deployCommand.Parameters["ServerArtifactRoot"]
    $artifactRootValidateSet = @($artifactRootParameter.Attributes |
        Where-Object { $_ -is [Management.Automation.ValidateSetAttribute] } |
        ForEach-Object { $_.ValidValues })
    Assert-True ($artifactRootValidateSet.Count -eq 2) "服务器制品根参数不是精确双值白名单。"
    Assert-True ($artifactRootValidateSet -contains "/opt") "服务器制品根参数缺少兼容 /opt。"
    Assert-True ($artifactRootValidateSet -contains "/www/legion12") "服务器制品根参数缺少固定 /www/legion12。"
    Assert-True ((Get-Content -Raw -LiteralPath $windowsDeploy).Contains('[string]$ServerArtifactRoot = "/opt"')) `
        "Windows 正式部署入口没有默认使用稳定 /opt 制品根。"
    $emptyKnownHosts = Join-Path $sshFixture "empty_known_hosts"
    Write-Utf8NoBom $emptyKnownHosts ""
    $missingTrustRejected = $false
    try { Resolve-L12SshOptions -RepositoryRoot $repoRoot -RemoteServer "root@legion-12.com" -KnownHostsFile $emptyKnownHosts | Out-Null }
    catch { $missingTrustRejected = $_.Exception.Message.Contains("缺少已人工核验的新生产服务器") }
    Assert-True $missingTrustRejected "缺少新机 IP 指纹时没有失败关闭。"

    $commitA = "a" * 40
    $commitB = "b" * 40
    $runtimeSourceCompatibility = "a" * 64
    $validHealth = "{`"status`":`"ok`",`"maintenance`":false,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}"
    $validResult = Invoke-NativeCapture -Executable $nodePath -Arguments @($healthVerifier, $commitA) -StandardInput $validHealth
    Assert-True ($validResult.ExitCode -eq 0) "精确健康身份被错误拒绝：$($validResult.Output)"
    $maintenanceHealth = "{`"status`":`"maintenance`",`"maintenance`":true,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}"
    $strictMaintenance = Invoke-NativeCapture -Executable $nodePath -Arguments @($healthVerifier, $commitA) -StandardInput $maintenanceHealth
    Assert-True ($strictMaintenance.ExitCode -ne 0) "默认严格 ok 校验错误接受了维护状态。"
    $deploymentMaintenance = Invoke-NativeCapture -Executable $nodePath `
        -Arguments @($healthVerifier, $commitA, "--allow-maintenance") -StandardInput $maintenanceHealth
    Assert-True ($deploymentMaintenance.ExitCode -eq 0) "部署维护模式错误拒绝了一致的维护状态：$($deploymentMaintenance.Output)"
    $deploymentOk = Invoke-NativeCapture -Executable $nodePath `
        -Arguments @($healthVerifier, $commitA, "--allow-maintenance") -StandardInput $validHealth
    Assert-True ($deploymentOk.ExitCode -eq 0) "部署维护模式错误拒绝了一致的 ok 状态：$($deploymentOk.Output)"
    $unknownHealthMode = Invoke-NativeCapture -Executable $nodePath `
        -Arguments @($healthVerifier, $commitA, "--unknown-mode") -StandardInput $validHealth
    Assert-True ($unknownHealthMode.ExitCode -eq 2) "未知健康校验模式没有按参数错误失败关闭。"
    foreach ($invalidHealth in @(
        "{`"status`":`"degraded`",`"maintenance`":false,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}",
        "{`"status`":`"unknown`",`"maintenance`":false,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}",
        "{`"status`":`"ok`",`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}",
        "{`"status`":`"ok`",`"maintenance`":false,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitB`",`"engineVersion`":`"l12-engine/$commitA`"}",
        "{`"status`":`"ok`",`"maintenance`":false,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitB`"}",
        "{`"status`":`"ok`",`"maintenance`":false,`"service`":`"other`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}",
        "not-json"
    )) {
        $invalidResult = Invoke-NativeCapture -Executable $nodePath -Arguments @($healthVerifier, $commitA) -StandardInput $invalidHealth
        Assert-True ($invalidResult.ExitCode -ne 0) "健康身份校验器接受了错误响应：$invalidHealth"
    }
    foreach ($invalidDeploymentHealth in @(
        "{`"status`":`"maintenance`",`"maintenance`":false,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}",
        "{`"status`":`"ok`",`"maintenance`":true,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}",
        "{`"status`":`"degraded`",`"maintenance`":true,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitA`",`"engineVersion`":`"l12-engine/$commitA`"}",
        "{`"status`":`"maintenance`",`"maintenance`":true,`"service`":`"twelve-legions`",`"serverVersion`":`"$commitB`",`"engineVersion`":`"l12-engine/$commitB`"}"
    )) {
        $invalidDeploymentResult = Invoke-NativeCapture -Executable $nodePath `
            -Arguments @($healthVerifier, $commitA, "--allow-maintenance") -StandardInput $invalidDeploymentHealth
        Assert-True ($invalidDeploymentResult.ExitCode -ne 0) "部署健康校验器接受了错误或不一致响应：$invalidDeploymentHealth"
    }

    function New-FakeCommand {
        param([string]$Directory, [string]$Name, [string]$Body)
        $path = Join-Path $Directory $Name
        Write-Utf8NoBom $path "#!/usr/bin/env sh`n$Body"
        return $path
    }

    $serverScenarioCount = 0

    function Invoke-ServerScenario {
        param(
            [Parameter(Mandatory = $true)][string]$Name,
            [string]$LocalCommitOverride = "",
            [string]$PublicCommitOverride = "",
            [string]$HealthStatus = "ok",
            [string]$HealthMaintenance = "",
            [ValidateSet("deploy", "rollback", "dry-run")][string]$Mode = "deploy",
            [switch]$StageRelease,
            [string]$ArtifactRoot = "/opt",
            [string]$ExternalMountTarget = "",
            [string]$ExternalMountSource = "",
            [string]$ExternalMountOptions = "",
            [string]$ExternalFstabTarget = "",
            [long]$SystemAvailableBytes = 0,
            [long]$ExternalAvailableBytes = 0,
            [long]$BackupMaxBytes = 0,
            [switch]$FailBackup,
            [switch]$FailBackupValidation,
            [switch]$FailBackupSha,
            [ValidateSet("", "rejected", "timeout", "invalid-json", "wrong-sha", "known-reason", "private-unknown-reason", "missing-stage-timings", "missing-empty-wal-transitions", "bad-stage-order", "negative-empty-wal-transitions", "invalid-stage-duration")][string]$RuntimeProofFault = "",
            [switch]$WriteOnStart,
            [switch]$DisabledService,
            [switch]$PreexistingBlock,
            [switch]$SameCandidateStaleBlock,
            [ValidateSet("none", "opt-cache", "external-archive")][string]$CardAssetsScenario = "none",
            [switch]$ExternalMountSymlink,
            [ValidateSet("", "final", "partial", "sha", "sha-partial")][string]$ExistingBackupTarget = "",
            [ValidateSet("file", "symlink")][string]$ExistingBackupTargetKind = "file",
            [ValidateSet("", "directory", "symlink")][string]$ExistingStageTarget = "",
            [switch]$ExistingReleaseTarget,
            [switch]$ExternalCardTargetSymlink,
            [switch]$OmitArtifactRootArgument,
            [switch]$SeedStorageCleanup,
            [ValidateSet("", "missing", "bad-protocol", "wrong-commit", "missing-runtime-fingerprint", "bad-runtime-fingerprint")][string]$CapabilityFault = "",
            [switch]$RuntimeCompatibilityMismatch,
            [ValidateSet("", "unavailable", "blocker", "invalid-receipt", "closed", "observe-failure", "cancel-failure", "sandbox-fence-race", "private-stage", "private-key", "invalid-json", "duplicate-private-stage")][string]$DrainFault = "",
            [int]$DeadlineOffsetSeconds = 3600,
            [switch]$FailStopConfirmation,
            [switch]$FailSandboxFenceCleanup,
            [switch]$PreexistingSandboxFence,
            [switch]$DriftSandboxFenceOwnership
        )

        $script:serverScenarioCount += 1

        # The outer owned root already supplies the required safety prefix.
        # Avoid a second copy of it so native Windows tar fixture paths stay bounded.
        $root = Join-Path $fixtureRoot $Name
        $active = Join-Path $root "opt\legion12-test"
        $runtime = Join-Path $root "opt\legion12-runtime"
        $externalMount = Join-Path $root "www"
        if ($ExternalMountSymlink) {
            $externalMountBacking = Join-Path $root "www-target"
            New-Item -ItemType Directory -Path $externalMountBacking -Force | Out-Null
            New-Item -ItemType Junction -Path $externalMount -Target $externalMountBacking | Out-Null
        }
        else {
            New-Item -ItemType Directory -Path $externalMount -Force | Out-Null
        }
        $externalArtifactRoot = Join-Path $externalMount "legion12"
        $staticWebAssets = if ($ArtifactRoot -eq "/www/legion12") {
            Join-Path $externalArtifactRoot "web-assets"
        }
        else {
            Join-Path $root "opt\legion12-static\web-assets"
        }
        $incoming = if ($ArtifactRoot -eq "/www/legion12") {
            Join-Path $externalArtifactRoot "incoming"
        }
        else {
            Join-Path $root "opt\legion12-deployment\incoming"
        }
        $package = Join-Path $root "package"
        $fakeBin = Join-Path $root "fake-bin"
        New-Item -ItemType Directory -Path `
            (Join-Path $active "publish"), `
            (Join-Path $active "opcgpro-vue\dist"), `
            (Join-Path $active "opcgpro-vue\dist\assets"), `
            (Join-Path $active "scripts"), `
            $runtime, $incoming, $package, $fakeBin, `
            (Join-Path $root "etc") -Force | Out-Null

        Write-Utf8NoBom (Join-Path $active ".deployment-commit") "$commitA`n"
        Write-Utf8NoBom (Join-Path $active ".deployment-drain-capability.json") `
            (([ordered]@{
                schema = 1
                protocolVersion = 1
                requiresExternalStopPermit = $true
                runtimeDataCompatibility = "l12-runtime-v1"
                runtimeSourceCompatibility = $runtimeSourceCompatibility
                commit = $commitA
            } | ConvertTo-Json -Compress) + "`n")
        Write-Utf8NoBom (Join-Path $active "publish\GrandUMIServer.dll") "old"
        Write-Utf8NoBom (Join-Path $active "opcgpro-vue\dist\index.html") "old"
        Write-Utf8NoBom (Join-Path $active "opcgpro-vue\dist\assets\Page-old.js") "export const release = 'old'"
        Write-Utf8NoBom (Join-Path $active "opcgpro-vue\dist\assets\Page-old.css") ".old{display:block}"
        Write-Utf8NoBom (Join-Path $active "scripts\ws-smoke.mjs") "// old"
        Write-Utf8NoBom (Join-Path $runtime "authoritative-before.txt") "preserve"
        if ($PreexistingSandboxFence) {
            Write-Utf8NoBom (Join-Path $runtime ".maintenance-sandbox-drain") "foreign-preexisting-fence`n"
        }
        New-Item -ItemType Directory -Path (Join-Path $root "usr\local\libexec") -Force | Out-Null
        Write-Utf8NoBom (Join-Path $root "usr\local\libexec\verify-legion12-runtime-backup.py") "# Synthetic command-boundary fixture; real SQLite cases run separately."
        Write-Utf8NoBom (Join-Path $root "etc\legion12-test.env") "fixture=1`n"
        if ($PreexistingBlock) {
            Write-Utf8NoBom (Join-Path $root "opt\legion12-deployment\deployment-blocked.txt") "manual-reconciliation-required`n"
        }

        New-Item -ItemType Directory -Path `
            (Join-Path $package "publish"), `
            (Join-Path $package "opcgpro-vue\dist"), `
            (Join-Path $package "opcgpro-vue\dist\assets"), `
            (Join-Path $package "scripts") -Force | Out-Null
        Write-Utf8NoBom (Join-Path $package ".deployment-commit") "$commitB`n"
        if ($CapabilityFault -ne "missing") {
            $capabilityCommit = if ($CapabilityFault -eq "wrong-commit") { $commitA } else { $commitB }
            $capabilityProtocol = if ($CapabilityFault -eq "bad-protocol") { 2 } else { 1 }
            $targetRuntimeSourceCompatibility = if ($RuntimeCompatibilityMismatch) { "b" * 64 } `
                elseif ($CapabilityFault -eq "bad-runtime-fingerprint") { "invalid" } else { $runtimeSourceCompatibility }
            $capability = [ordered]@{
                schema = 1
                protocolVersion = $capabilityProtocol
                requiresExternalStopPermit = $true
                runtimeDataCompatibility = "l12-runtime-v1"
                commit = $capabilityCommit
            }
            if ($CapabilityFault -ne "missing-runtime-fingerprint") {
                $capability['runtimeSourceCompatibility'] = $targetRuntimeSourceCompatibility
            }
            Write-Utf8NoBom (Join-Path $package ".deployment-drain-capability.json") `
                (($capability | ConvertTo-Json -Compress) + "`n")
        }
        Write-Utf8NoBom (Join-Path $package "publish\GrandUMIServer.dll") "new"
        Write-Utf8NoBom (Join-Path $package "opcgpro-vue\dist\index.html") "new"
        Write-Utf8NoBom (Join-Path $package "opcgpro-vue\dist\assets\Page-new.js") "export const release = 'new'"
        Write-Utf8NoBom (Join-Path $package "opcgpro-vue\dist\assets\Page-new.css") ".new{display:block}"
        New-Item -ItemType Directory -Path (Join-Path $package "opcgpro-vue\dist\assets\l12\special\round") -Force | Out-Null
        Write-Utf8NoBom (Join-Path $package "opcgpro-vue\dist\assets\l12\special\round\Round_S01-0216-卡诺匹斯箱.png") "unicode asset"
        Write-Utf8NoBom (Join-Path $package "scripts\ws-smoke.mjs") "// probe"

        New-Item -ItemType Directory -Path (Join-Path $staticWebAssets "assets") -Force | Out-Null
        $expiredOrphan = Join-Path $staticWebAssets "assets\expired-orphan.js"
        $recentOrphan = Join-Path $staticWebAssets "assets\recent-orphan.js"
        Write-Utf8NoBom $expiredOrphan "expired"
        Write-Utf8NoBom $recentOrphan "recent"
        (Get-Item -LiteralPath $expiredOrphan).LastWriteTimeUtc = [DateTime]::UtcNow.AddHours(-49)
        (Get-Item -LiteralPath $recentOrphan).LastWriteTimeUtc = [DateTime]::UtcNow.AddHours(-23)

        $archive = Join-Path $incoming "l12-release-$commitB.tar.gz"
        $tarResult = Invoke-NativeCapture -Executable (Get-Command tar -ErrorAction Stop).Source -Arguments @(
            "-czf", $archive, "-C", $package, "."
        )
        Assert-True ($tarResult.ExitCode -eq 0) "无法创建服务器发布夹具：$($tarResult.Output)"
        $archiveSha = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($SameCandidateStaleBlock) {
            Write-Utf8NoBom (Join-Path $root "opt\legion12-deployment\deployment-blocked.txt") @"
markerSchema=2
status=failed
failedCommit=$commitB
releaseSha256=$archiveSha
deploymentOperationId=$(([string]('3' * 32)))
deploymentAction=deploy
failureStage=cancel-open
drainFailureCode=CANCEL_FAILED
drainFailureDisposition=closed
recordedAt=2026-09-09T00:00:00Z
"@
        }

        $cardAssetsHash = "c" * 64
        $cardAssetsSha = "-"
        $cardAssetsArgument = "-"
        $cardAssetsFixture = $null
        if ($CardAssetsScenario -ne "none") {
            $cardAssetsFixture = if ($CardAssetsScenario -eq "opt-cache") {
                Join-Path $root "opt\legion12-static\card-assets\$cardAssetsHash"
            }
            else {
                Join-Path $root "card-assets-package"
            }
            New-Item -ItemType Directory -Path (Join-Path $cardAssetsFixture "cards") -Force | Out-Null
            Write-Utf8NoBom (Join-Path $cardAssetsFixture "card-assets.manifest.json") `
                "{`"assetVersion`":`"$cardAssetsHash`",`"cards`":{`"ST01-01`":{`"variants`":{`"thumbWebp`":`"cards/sample.webp`"}}}}`n"
            Write-Utf8NoBom (Join-Path $cardAssetsFixture "card-assets.preload.json") "{`"entries`":[]}`n"
            Write-Utf8NoBom (Join-Path $cardAssetsFixture "cards\sample.webp") "fixture-card"
            if ($CardAssetsScenario -eq "external-archive") {
                $cardAssetsArchive = Join-Path $incoming "l12-card-assets-$cardAssetsHash.tar.gz"
                $cardTarResult = Invoke-NativeCapture -Executable (Get-Command tar -ErrorAction Stop).Source -Arguments @(
                    "-czf", $cardAssetsArchive, "-C", $cardAssetsFixture, "."
                )
                Assert-True ($cardTarResult.ExitCode -eq 0) "无法创建卡图发布夹具：$($cardTarResult.Output)"
                $cardAssetsSha = (Get-FileHash -LiteralPath $cardAssetsArchive -Algorithm SHA256).Hash.ToLowerInvariant()
                $cardAssetsArgument = ConvertTo-MsysPath $cardAssetsArchive
            }
        }

        $fixtureTimestamp = "20260909T000000Z"
        $managedRuntimeBackupDirectory = if ($ArtifactRoot -eq "/www/legion12") {
            Join-Path $externalArtifactRoot "runtime-backups"
        }
        else {
            Join-Path $root "opt\legion12-deployment\runtime-backups"
        }
        $managedReleasesDirectory = if ($ArtifactRoot -eq "/www/legion12") {
            Join-Path $externalArtifactRoot "releases"
        }
        else {
            Join-Path $root "opt\legion12-releases"
        }
        $expectedBackup = Join-Path $managedRuntimeBackupDirectory "runtime-before-$($commitB.Substring(0, 12))-$fixtureTimestamp.tar.gz"
        $rootBackupSentinels = @()
        if ($ArtifactRoot -eq "/www/legion12") {
            $rootBackupDirectory = Join-Path $root "opt\legion12-deployment\runtime-backups"
            New-Item -ItemType Directory -Path $rootBackupDirectory -Force | Out-Null
            foreach ($sentinelName in @("runtime-before-root-old-a.tar.gz", "runtime-before-root-old-b.tar.gz")) {
                $sentinelPath = Join-Path $rootBackupDirectory $sentinelName
                Write-Utf8NoBom $sentinelPath "preserve-root-backup"
                $rootBackupSentinels += $sentinelPath
            }
        }
        $existingTargetPath = ""
        $existingTargetMarker = ""
        if (-not [string]::IsNullOrEmpty($ExistingBackupTarget)) {
            New-Item -ItemType Directory -Path $managedRuntimeBackupDirectory -Force | Out-Null
            $existingTargetPath = switch ($ExistingBackupTarget) {
                "final" { $expectedBackup }
                "partial" { "$expectedBackup.partial" }
                "sha" { "$expectedBackup.sha256" }
                "sha-partial" { "$expectedBackup.sha256.partial" }
            }
            if ($ExistingBackupTargetKind -eq "symlink") {
                $existingTargetBacking = Join-Path $root "existing-backup-target-backing"
                New-Item -ItemType Directory -Path $existingTargetBacking -Force | Out-Null
                $existingTargetMarker = Join-Path $existingTargetBacking "marker.txt"
                Write-Utf8NoBom $existingTargetMarker "do-not-overwrite"
                New-Item -ItemType Junction -Path $existingTargetPath -Target $existingTargetBacking | Out-Null
            }
            else {
                Write-Utf8NoBom $existingTargetPath "do-not-overwrite"
                $existingTargetMarker = $existingTargetPath
            }
        }
        if ($ExistingReleaseTarget) {
            New-Item -ItemType Directory -Path $managedReleasesDirectory -Force | Out-Null
            $existingReleasePath = Join-Path $managedReleasesDirectory "$commitB-$fixtureTimestamp"
            New-Item -ItemType Directory -Path $existingReleasePath -Force | Out-Null
            Write-Utf8NoBom (Join-Path $existingReleasePath "marker.txt") "preserve-release"
        }
        $managedStageParent = if ($ArtifactRoot -eq "/www/legion12") {
            Join-Path $externalArtifactRoot "staging"
        }
        else {
            Join-Path $root "opt"
        }
        $existingStagePath = Join-Path $managedStageParent "legion12-staging-$($commitB.Substring(0, 12))-$fixtureTimestamp"
        $existingStageMarker = ""
        if (-not [string]::IsNullOrEmpty($ExistingStageTarget)) {
            New-Item -ItemType Directory -Path $managedStageParent -Force | Out-Null
            if ($ExistingStageTarget -eq "symlink") {
                $existingStageBacking = Join-Path $root "existing-stage-backing"
                New-Item -ItemType Directory -Path $existingStageBacking -Force | Out-Null
                $existingStageMarker = Join-Path $existingStageBacking "marker.txt"
                Write-Utf8NoBom $existingStageMarker "preserve-stage"
                New-Item -ItemType Junction -Path $existingStagePath -Target $existingStageBacking | Out-Null
            }
            else {
                New-Item -ItemType Directory -Path $existingStagePath -Force | Out-Null
                $existingStageMarker = Join-Path $existingStagePath "marker.txt"
                Write-Utf8NoBom $existingStageMarker "preserve-stage"
            }
        }
        $externalCardTarget = Join-Path $externalArtifactRoot "card-assets\$cardAssetsHash"
        $externalCardTargetMarker = ""
        if ($ExternalCardTargetSymlink) {
            $externalCardParent = Split-Path -Parent $externalCardTarget
            $externalCardBacking = Join-Path $root "external-card-target-backing"
            New-Item -ItemType Directory -Path $externalCardParent, $externalCardBacking -Force | Out-Null
            $externalCardTargetMarker = Join-Path $externalCardBacking "marker.txt"
            Write-Utf8NoBom $externalCardTargetMarker "preserve-card-target"
            New-Item -ItemType Junction -Path $externalCardTarget -Target $externalCardBacking | Out-Null
        }

        $seededRetainedRelease = ""
        $seededRemovedRelease = ""
        $seededRuntimeBackup = ""
        $seededConsumedIncoming = ""
        $seededUnprovenIncoming = ""
        $seededStaging = ""
        $seededOrphanCardAssets = ""
        if ($SeedStorageCleanup) {
            $rollbackCommit = "c" * 40
            $expiredCommit = "d" * 40
            $unprovenCommit = "e" * 40
            $seededRetainedRelease = Join-Path $managedReleasesDirectory "$rollbackCommit-retained"
            $seededRemovedRelease = Join-Path $managedReleasesDirectory "$expiredCommit-expired"
            foreach ($seed in @(
                @{ Path = $seededRetainedRelease; Commit = $rollbackCommit; Asset = "rollback-retained.js"; Stamp = [DateTime]::UtcNow.AddHours(-2) },
                @{ Path = $seededRemovedRelease; Commit = $expiredCommit; Asset = "rollback-expired.js"; Stamp = [DateTime]::UtcNow.AddHours(-4) }
            )) {
                New-Item -ItemType Directory -Path (Join-Path $seed.Path "opcgpro-vue\dist\assets") -Force | Out-Null
                Write-Utf8NoBom (Join-Path $seed.Path ".deployment-commit") "$($seed.Commit)`n"
                Write-Utf8NoBom (Join-Path $seed.Path "opcgpro-vue\dist\assets\$($seed.Asset)") "seed"
                (Get-Item -LiteralPath $seed.Path).LastWriteTimeUtc = $seed.Stamp
            }
            New-Item -ItemType Directory -Path $managedRuntimeBackupDirectory -Force | Out-Null
            $seededRuntimeBackup = Join-Path $managedRuntimeBackupDirectory "runtime-before-seeded-old.tar.gz"
            Write-Utf8NoBom $seededRuntimeBackup "snapshot"
            Write-Utf8NoBom "$seededRuntimeBackup.sha256" "fixture checksum sidecar"
            $seededConsumedIncoming = Join-Path $incoming "l12-release-$expiredCommit.tar.gz"
            $seededUnprovenIncoming = Join-Path $incoming "l12-release-$unprovenCommit.tar.gz"
            Write-Utf8NoBom $seededConsumedIncoming "consumed"
            Write-Utf8NoBom $seededUnprovenIncoming "unproven"
            $seededStaging = Join-Path $managedStageParent "legion12-staging-seeded-expired"
            New-Item -ItemType Directory -Path $seededStaging -Force | Out-Null
            Write-Utf8NoBom (Join-Path $seededStaging "stale.txt") "stale"
            $seededOrphanCardAssets = Join-Path $(if ($ArtifactRoot -eq "/www/legion12") { $externalArtifactRoot } else { Join-Path $root "opt\legion12-static" }) ("card-assets\" + ("f" * 64))
            New-Item -ItemType Directory -Path $seededOrphanCardAssets -Force | Out-Null
            Write-Utf8NoBom (Join-Path $seededOrphanCardAssets "orphan.txt") "orphan"
        }

        New-FakeCommand $fakeBin "systemctl" @'
printf 'systemctl %s\n' "$*" >> "$L12_TEST_COMMAND_LOG"
case "${1:-}" in
  cat|daemon-reload) exit 0 ;;
  is-enabled) [ "${L12_TEST_SERVICE_ENABLED:-1}" = "1" ] && exit 0; exit 1 ;;
  stop)
    if [ "${L12_TEST_FAIL_STOP_CONFIRMATION:-0}" = "1" ]; then exit 0; fi
    printf 'stopped\n' > "$L12_TEST_SERVICE_STATE"
    printf '0\n' > "$L12_TEST_SERVICE_PID"
    exit 0 ;;
  is-active)
    [ -f "$L12_TEST_SERVICE_STATE" ] && [ "$(tr -d '\r\n' < "$L12_TEST_SERVICE_STATE")" = "running" ] && exit 0
    exit 3 ;;
  show)
    case "${3:-}" in
      ActiveState) if [ "$(tr -d '\r\n' < "$L12_TEST_SERVICE_STATE")" = stopped ]; then printf 'inactive\n'; else printf 'active\n'; fi ;;
      SubState) if [ "$(tr -d '\r\n' < "$L12_TEST_SERVICE_STATE")" = stopped ]; then printf 'dead\n'; else printf 'running\n'; fi ;;
      MainPID) cat "$L12_TEST_SERVICE_PID" ;;
      Result) printf 'success\n' ;;
      ExecMainStatus) printf '0\n' ;;
      *) exit 2 ;;
    esac
    exit 0 ;;
  start)
    next_pid=$(( $(tr -d '\r\n' < "$L12_TEST_SERVICE_PID_COUNTER") + 1 ))
    printf '%s\n' "$next_pid" > "$L12_TEST_SERVICE_PID_COUNTER"
    printf '%s\n' "$next_pid" > "$L12_TEST_SERVICE_PID"
    printf 'running\n' > "$L12_TEST_SERVICE_STATE"
    if [ "${L12_TEST_WRITE_ON_START:-0}" = "1" ]; then
      printf 'accepted-after-launch\n' > "$L12_TEST_RUNTIME_DIR/post-launch-write.txt"
    fi
    if [ "${L12_TEST_FAIL_SANDBOX_FENCE_CLEANUP:-0}" = "1" ]; then
      rm -f "$L12_TEST_SANDBOX_FENCE"
      mkdir "$L12_TEST_SANDBOX_FENCE"
    fi
    if [ "${L12_TEST_DRIFT_SANDBOX_FENCE_OWNERSHIP:-0}" = "1" ]; then
      printf 'foreign-drift-fence\n' > "$L12_TEST_SANDBOX_FENCE"
    fi
    exit 0 ;;
esac
exit 0
'@ | Out-Null
        New-FakeCommand $fakeBin "nginx" @'
if [ "${1:-}" = "-T" ]; then
  printf '%s\n' 'location = /api/admin/site/media' 'client_max_body_size 64m' 'media_upload_too_large' 'location = /card-assets/card-assets.manifest.json' 'location ^~ /assets/' 'root /opt/legion12-web-assets;' 'try_files $uri =404;' 'max-age=31536000, immutable'
fi
exit 0
'@ | Out-Null
        New-FakeCommand $fakeBin "runuser" @'
printf 'runuser %s\n' "$*" >> "$L12_TEST_COMMAND_LOG"
while [ "$#" -gt 0 ] && [ "$1" != "--" ]; do shift; done
if [ "${1:-}" = "--" ]; then shift; fi
"$@"
'@ | Out-Null
        New-FakeCommand $fakeBin "curl" @'
url=""
for argument in "$@"; do url="$argument"; done
printf 'curl %s\n' "$url" >> "$L12_TEST_COMMAND_LOG"
if [ "$url" = "$L12_DEPLOY_LOCAL_BASE/api/admin/runtime/status" ]; then
  printf '{"roomCount":0,"activeGameCount":0}\n'
  exit 0
fi
if [ "$url" = "$L12_DEPLOY_LOCAL_BASE/api/admin/deployment-drain/status" ]; then
  served_commit="$(tr -d '\r\n' < "$L12_TEST_ACTIVE_DIR/.deployment-commit")"
  printf '{"phase":"open","epoch":0,"processInstance":"11111111111111111111111111111111","activeCommit":"%s","owner":null,"admissionLeases":0,"activityLeases":0,"fenceSynchronized":true,"fenceUnknown":false,"stopConsumed":false}\n' "$served_commit"
  exit 0
fi
if [ "$url" = "$L12_DEPLOY_LOCAL_BASE/health" ] || [ "$url" = "$L12_DEPLOY_PUBLIC_BASE/health" ]; then
  served_commit="$(tr -d '\r\n' < "$L12_TEST_ACTIVE_DIR/.deployment-commit")"
  active_commit="$served_commit"
  engine_commit="$served_commit"
  if [ "$url" = "$L12_DEPLOY_LOCAL_BASE/health" ]; then health_scope=local; else health_scope=public; fi
  health_count_file="${L12_TEST_HEALTH_CALL_STATE}.${health_scope}"
  health_count=0
  [ -f "$health_count_file" ] && health_count="$(tr -d '\r\n' < "$health_count_file")"
  health_count=$((health_count + 1))
  printf '%s\n' "$health_count" > "$health_count_file"
  apply_health_fault=0
  if [ "$active_commit" = "$L12_TEST_TARGET_COMMIT" ] || [ "$health_count" -gt 1 ]; then apply_health_fault=1; fi
  if [ "$apply_health_fault" = "1" ] && [ "$url" = "$L12_DEPLOY_LOCAL_BASE/health" ] && [ -n "${L12_TEST_LOCAL_COMMIT_OVERRIDE:-}" ]; then served_commit="$L12_TEST_LOCAL_COMMIT_OVERRIDE"; fi
  if [ "$apply_health_fault" = "1" ] && [ "$url" = "$L12_DEPLOY_PUBLIC_BASE/health" ] && [ -n "${L12_TEST_PUBLIC_COMMIT_OVERRIDE:-}" ]; then served_commit="$L12_TEST_PUBLIC_COMMIT_OVERRIDE"; fi
  engine_commit="$served_commit"
  health_status=ok
  health_maintenance=false
  if [ "$apply_health_fault" = "1" ]; then
    health_status="${L12_TEST_HEALTH_STATUS:-ok}"
    health_maintenance="${L12_TEST_HEALTH_MAINTENANCE:-}"
  fi
  if [ -z "$health_maintenance" ]; then
    if [ "$health_status" = "maintenance" ]; then health_maintenance=true; else health_maintenance=false; fi
  fi
  printf '{"status":"%s","maintenance":%s,"service":"twelve-legions","serverVersion":"%s","engineVersion":"l12-engine/%s"}\n' "$health_status" "$health_maintenance" "$served_commit" "$engine_commit"
fi
exit 0
'@ | Out-Null
        New-FakeCommand $fakeBin "timeout" @'
printf 'timeout %s\n' "$*" >> "$L12_TEST_COMMAND_LOG"
case "${2:-}" in tar|sha256sum) shift; exec "$@" ;; esac
if [ "${2:-}" = "python3" ]; then
  [ "${L12_TEST_RUNTIME_PROOF_FAULT:-}" = "timeout" ] && exit 124
  shift
  exec "$@"
fi
exit 0
'@ | Out-Null
        New-FakeCommand $fakeBin "python3" @'
printf 'runtime-proof\n' >> "$L12_TEST_COMMAND_LOG"
case "${L12_TEST_RUNTIME_PROOF_FAULT:-}" in
  rejected) exit 1 ;;
  invalid-json) printf 'invalid-proof'; exit 0 ;;
  known-reason)
    printf '%s\n' '{"schema":1,"verified":false,"reasonCode":"SNAPSHOT_NOT_LATEST","failedStage":"snapshot_stream","elapsedMilliseconds":1.25,"stageTimings":[{"stage":"path_guard","elapsedMilliseconds":0.1},{"stage":"backup_hash_before","elapsedMilliseconds":0.1},{"stage":"database_hash_before","elapsedMilliseconds":0.1},{"stage":"snapshot_stream","elapsedMilliseconds":0.1}]}'
    exit 1 ;;
  private-unknown-reason)
    printf '%s\n' '{"schema":1,"verified":false,"reasonCode":"PRIVATE_SENTINEL_/secret/runtime","failedStage":"PRIVATE_SENTINEL_/secret/stage","elapsedMilliseconds":1.25,"stageTimings":[],"detail":"PRIVATE_SENTINEL_/secret/detail"}'
    exit 1 ;;
esac
sha="$5"
if [ "${L12_TEST_RUNTIME_PROOF_FAULT:-}" = "wrong-sha" ]; then sha="wrong"; fi
stages='[{"stage":"path_guard","elapsedMilliseconds":0.1},{"stage":"backup_hash_before","elapsedMilliseconds":0.1},{"stage":"database_hash_before","elapsedMilliseconds":0.1},{"stage":"snapshot_stream","elapsedMilliseconds":0.1},{"stage":"sqlite_platform","elapsedMilliseconds":0.1},{"stage":"sqlite_matches","elapsedMilliseconds":0.1},{"stage":"database_hash_after","elapsedMilliseconds":0.1},{"stage":"backup_hash_after","elapsedMilliseconds":0.1}]'
empty_wal_transitions=0
case "${L12_TEST_RUNTIME_PROOF_FAULT:-}" in
  missing-stage-timings)
    printf '{"schema":1,"verified":true,"databases":2,"sqliteQuickCheck":"ok","schemaAnchorsVerified":true,"latestDatabaseAndWalEqualBackup":true,"persistentFactMutations":0,"checkpointOrRepairPerformed":false,"emptyWalPresenceTransitions":0,"elapsedMilliseconds":0.8,"backupSha256":"%s","databaseWalFingerprintSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}\n' "$sha"
    exit 0 ;;
  missing-empty-wal-transitions)
    printf '{"schema":1,"verified":true,"databases":2,"sqliteQuickCheck":"ok","schemaAnchorsVerified":true,"latestDatabaseAndWalEqualBackup":true,"persistentFactMutations":0,"checkpointOrRepairPerformed":false,"stageTimings":%s,"elapsedMilliseconds":0.8,"backupSha256":"%s","databaseWalFingerprintSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}\n' "$stages" "$sha"
    exit 0 ;;
  bad-stage-order)
    stages='[{"stage":"backup_hash_before","elapsedMilliseconds":0.1},{"stage":"path_guard","elapsedMilliseconds":0.1},{"stage":"database_hash_before","elapsedMilliseconds":0.1},{"stage":"snapshot_stream","elapsedMilliseconds":0.1},{"stage":"sqlite_platform","elapsedMilliseconds":0.1},{"stage":"sqlite_matches","elapsedMilliseconds":0.1},{"stage":"database_hash_after","elapsedMilliseconds":0.1},{"stage":"backup_hash_after","elapsedMilliseconds":0.1}]' ;;
  negative-empty-wal-transitions) empty_wal_transitions=-1 ;;
  invalid-stage-duration)
    stages='[{"stage":"path_guard","elapsedMilliseconds":"PRIVATE_SENTINEL"},{"stage":"backup_hash_before","elapsedMilliseconds":0.1},{"stage":"database_hash_before","elapsedMilliseconds":0.1},{"stage":"snapshot_stream","elapsedMilliseconds":0.1},{"stage":"sqlite_platform","elapsedMilliseconds":0.1},{"stage":"sqlite_matches","elapsedMilliseconds":0.1},{"stage":"database_hash_after","elapsedMilliseconds":0.1},{"stage":"backup_hash_after","elapsedMilliseconds":0.1}]' ;;
esac
printf '{"schema":1,"verified":true,"databases":2,"sqliteQuickCheck":"ok","schemaAnchorsVerified":true,"latestDatabaseAndWalEqualBackup":true,"persistentFactMutations":0,"checkpointOrRepairPerformed":false,"emptyWalPresenceTransitions":%s,"stageTimings":%s,"elapsedMilliseconds":0.8,"backupSha256":"%s","databaseWalFingerprintSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}\n' "$empty_wal_transitions" "$stages" "$sha"
'@ | Out-Null
        $fakeDrainConsumer = Join-Path $root "usr\local\libexec\l12-deployment-drain-consumer.py"
        Write-Utf8NoBom $fakeDrainConsumer @'
#!/usr/bin/env sh
set -eu
IFS= read -r token || exit 2
[ "${#token}" -eq 64 ] || exit 2
case "$token" in *[!0-9a-f]*) exit 2 ;; esac
command_name="${1:-}"
shift
action=""; package=""; operation=""; target=""; active=""; previous_process=""; previous_epoch=""; process=""; epoch=""
while [ "$#" -gt 0 ]; do
  key="$1"; value="${2:-}"; shift 2
  case "$key" in
    --action) action="$value" ;;
    --package-sha256) package="$value" ;;
    --operation-id) operation="$value" ;;
    --target-commit) target="$value" ;;
    --expected-active-commit) active="$value" ;;
    --previous-process-instance) previous_process="$value" ;;
    --previous-epoch) previous_epoch="$value" ;;
    --process-instance) process="$value" ;;
    --epoch) epoch="$value" ;;
  esac
done
printf 'drain-consumer %s %s %s %s\n' "$command_name" "$action" "$package" "$target" >> "$L12_TEST_COMMAND_LOG"
failure() {
  printf '{"failedStage":"seal","ok":false,"reasonCode":"%s","retrySafe":%s,"schema":1,"stateDisposition":"%s"}\n' "$1" "$2" "$3"
  exit 2
}
case "${L12_TEST_DRAIN_FAULT:-}:$command_name" in
  unavailable:acquire-stop) failure PROTOCOL_UNAVAILABLE false unchanged ;;
  blocker:acquire-stop) failure DRAIN_TIMEOUT true open ;;
  closed:acquire-stop) failure CANCEL_FAILED false closed ;;
  observe-failure:observe-restart) failure RESTART_STATE_REJECTED false closed ;;
  cancel-failure:cancel-open) failure CANCEL_FAILED false closed ;;
  private-stage:acquire-stop)
    printf '{"failedStage":"PRIVATE_SENTINEL_%s","ok":false,"reasonCode":"DRAIN_TIMEOUT","retrySafe":true,"schema":1,"stateDisposition":"open"}\n' "$token"; exit 2 ;;
  private-key:acquire-stop)
    printf '{"failedStage":"seal","ok":false,"reasonCode":"DRAIN_TIMEOUT","retrySafe":true,"schema":1,"stateDisposition":"open","token":"PRIVATE_SENTINEL_%s"}\n' "$token"; exit 2 ;;
  invalid-json:acquire-stop) printf 'PRIVATE_SENTINEL_%s\n' "$token"; exit 2 ;;
  duplicate-private-stage:acquire-stop)
    printf '{"failedStage":"PRIVATE_SENTINEL_%s","failedStage":"seal","ok":false,"reasonCode":"DRAIN_TIMEOUT","retrySafe":true,"schema":1,"stateDisposition":"open"}\n' "$token"; exit 2 ;;
esac
if [ "${L12_TEST_DRAIN_FAULT:-}" = "invalid-receipt" ] && [ "$command_name" = "acquire-stop" ]; then
  printf '{"schema":1,"ok":true,"unexpected":true}\n'
  exit 0
fi
case "$command_name" in
  acquire-stop) result_process=11111111111111111111111111111111; result_epoch=3; seal=33333333333333333333333333333333; phase=sealed ;;
  observe-restart) result_process=22222222222222222222222222222222; result_epoch=$((previous_epoch + 1)); seal=-; phase=draining ;;
  cancel-open) result_process="$process"; result_epoch=$((epoch + 1)); seal=-; phase=open ;;
  *) exit 2 ;;
esac
if [ "${L12_TEST_DRAIN_FAULT:-}" = "sandbox-fence-race" ] && [ "$command_name" = "acquire-stop" ]; then
  printf 'foreign-race-fence\n' > "$L12_TEST_SANDBOX_FENCE"
fi
node - "$command_name" "$action" "$package" "$operation" "$target" "$active" "$result_process" "$result_epoch" "$seal" "$phase" <<'NODE'
const { createHash } = require('node:crypto')
const [command,action,packageSha256,operationId,targetCommit,activeCommit,processInstance,epochText,sealText,phase]=process.argv.slice(2)
const epoch=Number(epochText); const sealId=sealText==='-'?null:sealText
const transactionBindingSha256=createHash('sha256').update(JSON.stringify({action,operationId,packageSha256,schema:1,targetCommit})).digest('hex')
const stateBindingSha256=createHash('sha256').update(JSON.stringify({activeCommit,epoch,processInstance,sealId,transactionBindingSha256})).digest('hex')
process.stdout.write(JSON.stringify({schema:1,ok:true,command,protocolVersion:1,action,packageSha256,operationId,targetCommit,activeCommit,processInstance,epoch,sealId,phase,transactionBindingSha256,stateBindingSha256})+'\n')
NODE
'@
        $consumerExecutable = Invoke-NativeCapture -Executable $bashPath -Arguments @(
            "-c", 'test -f "$1" && test -x "$1"', "l12-consumer-mode", (ConvertTo-MsysPath $fakeDrainConsumer)
        )
        Assert-True ($consumerExecutable.ExitCode -eq 0) `
            "MSYS 夹具没有把普通部署排空消费者视为可执行文件：$($consumerExecutable.Output)"
        New-FakeCommand $fakeBin "flock" "exit 0`n" | Out-Null
        New-FakeCommand $fakeBin "id" @'
if [ "${1:-}" = "-u" ]; then printf '0\n'; fi
exit 0
'@ | Out-Null
        New-FakeCommand $fakeBin "chown" "exit 0`n" | Out-Null
        New-FakeCommand $fakeBin "chmod" @'
printf 'chmod %s\n' "$*" >> "$L12_TEST_COMMAND_LOG"
exit 0
'@ | Out-Null
        New-FakeCommand $fakeBin "seq" "exit 0`n" | Out-Null
        New-FakeCommand $fakeBin "sha256sum" @'
if [ "${1:-}" = "--" ]; then shift; fi
case "${1:-}" in
  *runtime-before-*.partial)
    if [ "${L12_TEST_FAIL_BACKUP_SHA:-0}" = "1" ]; then exit 92; fi ;;
esac
if [ "$#" -eq 0 ]; then
  node -e "const fs=require('node:fs'),crypto=require('node:crypto');process.stdout.write(crypto.createHash('sha256').update(fs.readFileSync(0)).digest('hex')+'  -\n')"
else
  node -e "const fs=require('node:fs'),crypto=require('node:crypto');const p=process.argv[1];process.stdout.write(crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex')+'  '+p+'\n')" "$1"
fi
'@ | Out-Null
        New-FakeCommand $fakeBin "stat" @'
if [ "${1:-}" = "-c" ] && [ "${2:-}" = "%s" ]; then
  node -e "process.stdout.write(String(require('node:fs').statSync(process.argv[1]).size)+'\n')" "$3"
  exit 0
fi
exit 64
'@ | Out-Null
        New-FakeCommand $fakeBin "ln" @'
printf 'ln %s\n' "$*" >> "$L12_TEST_COMMAND_LOG"
if [ "${1:-}" != "-s" ]; then exit 64; fi
# The fixture materializes successful directory links because unprivileged
# Windows runners cannot create or atomically rename Unix-equivalent links.
# Adversarial symlink/escape cases still use real NTFS junctions above.
node -e "const fs=require('node:fs');const source=process.argv[1],target=process.argv[2];if(!fs.statSync(source).isDirectory())process.exit(64);fs.cpSync(source,target,{recursive:true,errorOnExist:true,force:false})" "$2" "$3"
'@ | Out-Null
        New-FakeCommand $fakeBin "mv" @'
printf 'mv %s\n' "$*" >> "$L12_TEST_COMMAND_LOG"
node -e "const fs=require('node:fs');const args=process.argv.slice(1);const flag=args[0].startsWith('-')?args.shift():'';if(args.length!==2)process.exit(64);const [source,target]=args;if(flag.includes('n')&&fs.existsSync(target))process.exit(0);if(flag.includes('f')&&fs.existsSync(target))fs.rmSync(target,{recursive:true,force:true});fs.renameSync(source,target)" -- "$@"
'@ | Out-Null
        New-FakeCommand $fakeBin "install" @'
if [ "${1:-}" = "-m" ]; then shift 2; fi
if [ "$#" -ne 2 ]; then exit 64; fi
cp "$1" "$2"
'@ | Out-Null
        New-FakeCommand $fakeBin "tar" @'
if [ "${L12_TEST_FAIL_BACKUP:-0}" = "1" ]; then
  is_runtime_backup=0
  for argument in "$@"; do
    if [ "$argument" = "$L12_TEST_RUNTIME_DIR" ]; then is_runtime_backup=1; fi
  done
  if [ "$is_runtime_backup" = "1" ]; then exit 91; fi
fi
if [ "${L12_TEST_FAIL_BACKUP_VALIDATION:-0}" = "1" ]; then
  for argument in "$@"; do
    case "$argument" in *runtime-before-*.partial) exit 93 ;; esac
  done
fi
translated=()
for argument in "$@"; do
  case "$argument" in
    /[A-Za-z]/*)
      drive="${argument:1:1}"
      rest="${argument:3}"
      translated+=("${drive^^}:/${rest}")
      ;;
    *) translated+=("$argument") ;;
  esac
done
exec "$L12_TEST_REAL_TAR" "${translated[@]}"
'@ | Out-Null

        $rootPosix = ConvertTo-MsysPath $root
        $fakeBinPosix = ConvertTo-MsysPath $fakeBin
        $serverDeployPosix = ConvertTo-MsysPath $serverDeploy
        $healthVerifierPosix = ConvertTo-MsysPath $healthVerifier
        $nodeDirectoryPosix = ConvertTo-MsysPath (Split-Path $nodePath -Parent)
        $archivePosix = ConvertTo-MsysPath $archive
        $externalMountPosix = ConvertTo-MsysPath $externalMount
        $realTarPosix = ConvertTo-MsysPath (Get-Command tar -ErrorAction Stop).Source
        $commandLog = Join-Path $root "commands.log"
        $serviceState = Join-Path $root "service.state"
        $servicePid = Join-Path $root "service.pid"
        $servicePidCounter = Join-Path $root "service.pid-counter"
        Write-Utf8NoBom $serviceState "running`n"
        Write-Utf8NoBom $servicePid "1001`n"
        Write-Utf8NoBom $servicePidCounter "1001`n"

        $environment = @{
            L12_DEPLOY_TEST_MODE = "1"
            L12_STAGE_RELEASE = $(if ($StageRelease) { "1" } else { "0" })
            L12_DEPLOY_TEST_ROOT = $rootPosix
            L12_DEPLOY_HEALTH_VERIFIER = $healthVerifierPosix
            L12_DEPLOY_HEALTH_ATTEMPTS = "1"
            L12_DEPLOY_HEALTH_DELAY_SECONDS = "0"
            L12_DEPLOY_LOCKED = "1"
            L12_DEPLOY_LOCAL_BASE = "http://127.0.0.1:8083"
            L12_DEPLOY_PUBLIC_BASE = "https://legion-12.com"
            L12_TEST_FAKE_BIN = $fakeBinPosix
            L12_TEST_NODE_DIR = $nodeDirectoryPosix
            L12_TEST_SERVER_SCRIPT = $serverDeployPosix
            L12_TEST_REAL_TAR = $realTarPosix
            L12_TEST_COMMAND_LOG = (ConvertTo-MsysPath $commandLog)
            L12_TEST_SERVICE_STATE = (ConvertTo-MsysPath $serviceState)
            L12_TEST_SERVICE_PID = (ConvertTo-MsysPath $servicePid)
            L12_TEST_SERVICE_PID_COUNTER = (ConvertTo-MsysPath $servicePidCounter)
            L12_TEST_ACTIVE_DIR = "$rootPosix/opt/legion12-test"
            L12_TEST_TARGET_COMMIT = $commitB
            L12_TEST_HEALTH_CALL_STATE = (ConvertTo-MsysPath (Join-Path $root "health-calls"))
            L12_TEST_RUNTIME_DIR = "$rootPosix/opt/legion12-runtime"
            L12_TEST_LOCAL_COMMIT_OVERRIDE = $LocalCommitOverride
            L12_TEST_PUBLIC_COMMIT_OVERRIDE = $PublicCommitOverride
            L12_TEST_HEALTH_STATUS = $HealthStatus
            L12_TEST_HEALTH_MAINTENANCE = $HealthMaintenance
            L12_TEST_FAIL_BACKUP = $(if ($FailBackup) { "1" } else { "0" })
            L12_TEST_FAIL_BACKUP_VALIDATION = $(if ($FailBackupValidation) { "1" } else { "0" })
            L12_TEST_FAIL_BACKUP_SHA = $(if ($FailBackupSha) { "1" } else { "0" })
            L12_TEST_RUNTIME_PROOF_FAULT = $RuntimeProofFault
            L12_TEST_WRITE_ON_START = $(if ($WriteOnStart) { "1" } else { "0" })
            L12_TEST_DRAIN_FAULT = $DrainFault
            L12_DEPLOY_TEST_OPERATION_ID = ("4" * 32)
            L12_TEST_FAIL_STOP_CONFIRMATION = $(if ($FailStopConfirmation) { "1" } else { "0" })
            L12_TEST_FAIL_SANDBOX_FENCE_CLEANUP = $(if ($FailSandboxFenceCleanup) { "1" } else { "0" })
            L12_TEST_DRIFT_SANDBOX_FENCE_OWNERSHIP = $(if ($DriftSandboxFenceOwnership) { "1" } else { "0" })
            L12_TEST_SANDBOX_FENCE = "$rootPosix/opt/legion12-runtime/.maintenance-sandbox-drain"
            L12_TEST_SERVICE_ENABLED = $(if ($DisabledService) { "0" } else { "1" })
            L12_DEPLOY_TEST_SYSTEM_AVAILABLE_BYTES = $(if ($SystemAvailableBytes -gt 0) { [string]$SystemAvailableBytes } else { "" })
            L12_DEPLOY_TEST_EXTERNAL_MOUNT_TARGET = $(if ([string]::IsNullOrEmpty($ExternalMountTarget)) { $externalMountPosix } else { $ExternalMountTarget })
            L12_DEPLOY_TEST_EXTERNAL_MOUNT_SOURCE = $(if ([string]::IsNullOrEmpty($ExternalMountSource)) { "test-external-device" } else { $ExternalMountSource })
            L12_DEPLOY_TEST_EXTERNAL_MOUNT_OPTIONS = $(if ([string]::IsNullOrEmpty($ExternalMountOptions)) { "rw,relatime" } else { $ExternalMountOptions })
            L12_DEPLOY_TEST_EXTERNAL_FSTAB_TARGET = $(if ([string]::IsNullOrEmpty($ExternalFstabTarget)) { $externalMountPosix } else { $ExternalFstabTarget })
            L12_DEPLOY_TEST_EXTERNAL_AVAILABLE_BYTES = $(if ($ExternalAvailableBytes -gt 0) { [string]$ExternalAvailableBytes } else { "" })
            L12_DEPLOY_TEST_BACKUP_MAX_BYTES = $(if ($BackupMaxBytes -gt 0) { [string]$BackupMaxBytes } else { "" })
            L12_DEPLOY_TEST_TIMESTAMP = $fixtureTimestamp
            L12_DEPLOY_TEST_SKIP_CARD_ASSET_CONTENT_VALIDATION = $(if ($CardAssetsScenario -eq "none") { "0" } else { "1" })
        }
        $savedEnvironment = @{}
        foreach ($entry in $environment.GetEnumerator()) {
            $savedEnvironment[$entry.Key] = [Environment]::GetEnvironmentVariable($entry.Key, "Process")
            [Environment]::SetEnvironmentVariable($entry.Key, [string]$entry.Value, "Process")
        }
        try {
            $launcher = 'export PATH="$L12_TEST_FAKE_BIN:/usr/bin:/bin:$L12_TEST_NODE_DIR"; /usr/bin/sh "$L12_TEST_SERVER_SCRIPT" "$@"'
            $serverArguments = @(
                "-c", $launcher, "l12-test", $Mode, $commitB, $archiveSha, $archivePosix,
                "-", "-", "-", $(if ($CardAssetsScenario -eq "none") { "-" } else { $cardAssetsHash }),
                $cardAssetsSha, $cardAssetsArgument
            )
            if (-not $OmitArtifactRootArgument) { $serverArguments += $ArtifactRoot }
            if (-not $OmitArtifactRootArgument) {
                $serverArguments += [string]([DateTimeOffset]::UtcNow.AddSeconds($DeadlineOffsetSeconds).ToUnixTimeSeconds())
            }
            $standardInput = if ($Mode -eq "dry-run") { "" } else { ("1" * 64) + "`n" }
            $result = Invoke-NativeCapture -Executable $bashPath -Arguments $serverArguments -StandardInput $standardInput
        }
        finally {
            foreach ($entry in $savedEnvironment.GetEnumerator()) {
                [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value, "Process")
            }
        }
        Write-Utf8NoBom (Join-Path $root "scenario-output.log") $result.Output
        [pscustomobject]@{
            Name = $Name
            Root = $root
            ExitCode = $result.ExitCode
            Output = $result.Output
            Commands = $(if (Test-Path -LiteralPath $commandLog) { Get-Content -LiteralPath $commandLog -Raw } else { "" })
            ExpectedBackup = $expectedBackup
            IncomingPackage = $archive
            IncomingHash = $archiveSha
            ExistingTargetPath = $existingTargetPath
            ExistingTargetMarker = $existingTargetMarker
            ExistingStagePath = $existingStagePath
            ExistingStageMarker = $existingStageMarker
            ExistingReleasePath = $(if ($ExistingReleaseTarget) { $existingReleasePath } else { "" })
            ExternalCardTarget = $externalCardTarget
            ExternalCardTargetMarker = $externalCardTargetMarker
            ExternalArtifactRoot = $externalArtifactRoot
            ManagedReleasesDirectory = $managedReleasesDirectory
            ExpectedRelease = (Join-Path $managedReleasesDirectory "$commitB-$fixtureTimestamp")
            CardAssetsHash = $cardAssetsHash
            CardAssetsFixture = $cardAssetsFixture
            RootBackupSentinels = $rootBackupSentinels
            StaticWebAssets = $staticWebAssets
            SeededRetainedRelease = $seededRetainedRelease
            SeededRemovedRelease = $seededRemovedRelease
            SeededRuntimeBackup = $seededRuntimeBackup
            SeededConsumedIncoming = $seededConsumedIncoming
            SeededUnprovenIncoming = $seededUnprovenIncoming
            SeededStaging = $seededStaging
            SeededOrphanCardAssets = $seededOrphanCardAssets
        }
    }

    function Assert-BaseStatePreserved {
        param(
            [Parameter(Mandatory = $true)]$Scenario,
            [switch]$AllowNewRuntimeFact
        )
        $activePath = Join-Path $Scenario.Root "opt\legion12-test"
        $runtimePath = Join-Path $Scenario.Root "opt\legion12-runtime"
        Assert-True ((Get-Content -LiteralPath (Join-Path $activePath ".deployment-commit") -Raw).Trim() -eq $commitA) `
            "$($Scenario.Name)：拒绝/恢复后活动版本发生变化。"
        Assert-True ((Get-Content -LiteralPath (Join-Path $runtimePath "authoritative-before.txt") -Raw) -eq "preserve") `
            "$($Scenario.Name)：拒绝/恢复后原有 runtime 事实发生变化。"
        if (-not $AllowNewRuntimeFact) {
            Assert-True (-not (Test-Path -LiteralPath (Join-Path $runtimePath "post-launch-write.txt"))) `
                "$($Scenario.Name)：新服务启动前错误产生了 runtime 事实。"
        }
    }

    function Assert-RootBackupsPreserved {
        param([Parameter(Mandatory = $true)]$Scenario)
        foreach ($sentinel in $Scenario.RootBackupSentinels) {
            Assert-True (Test-Path -LiteralPath $sentinel -PathType Leaf) "$($Scenario.Name)：根盘旧备份被删除。"
            Assert-True ((Get-Content -LiteralPath $sentinel -Raw) -eq "preserve-root-backup") `
                "$($Scenario.Name)：根盘旧备份被改写。"
        }
    }

    function Assert-BackupReceipt {
        param([Parameter(Mandatory = $true)]$Scenario)
        $backup = $Scenario.ExpectedBackup
        $sidecar = "$backup.sha256"
        Assert-True (Test-Path -LiteralPath $backup -PathType Leaf) "$($Scenario.Name)：缺少最终 runtime 备份。"
        Assert-True (-not ((Get-Item -LiteralPath $backup).Attributes -band [IO.FileAttributes]::ReparsePoint)) `
            "$($Scenario.Name)：最终 runtime 备份不是普通文件。"
        Assert-True (Test-Path -LiteralPath $sidecar -PathType Leaf) "$($Scenario.Name)：缺少 runtime 备份 SHA256 sidecar。"
        Assert-True (-not (Test-Path -LiteralPath "$backup.partial")) "$($Scenario.Name)：遗留 runtime 备份 partial。"
        Assert-True (-not (Test-Path -LiteralPath "$sidecar.partial")) "$($Scenario.Name)：遗留 SHA256 sidecar partial。"
        $actualSha = (Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash.ToLowerInvariant()
        $expectedSidecar = "$actualSha  $([IO.Path]::GetFileName($backup))`n"
        Assert-True ((Get-Content -LiteralPath $sidecar -Raw).Replace("`r`n", "`n") -eq $expectedSidecar) `
            "$($Scenario.Name)：runtime 备份 SHA256 sidecar 与最终文件不一致。"
        return $actualSha
    }

    function Assert-NoOwnedBackupResidue {
        param([Parameter(Mandatory = $true)]$Scenario)
        foreach ($path in @(
            $Scenario.ExpectedBackup,
            "$($Scenario.ExpectedBackup).partial",
            "$($Scenario.ExpectedBackup).sha256",
            "$($Scenario.ExpectedBackup).sha256.partial"
        )) {
            Assert-True (-not (Test-Path -LiteralPath $path)) "$($Scenario.Name)：失败后遗留本次未完成备份：$path"
        }
    }

    function Get-FailureReceipt {
        param([Parameter(Mandatory = $true)]$Scenario)
        $failureDirectory = Join-Path $Scenario.Root "opt\legion12-deployment\failures"
        $records = @(Get-ChildItem -LiteralPath $failureDirectory -Filter "deploy-*.txt" -ErrorAction SilentlyContinue)
        Assert-True ($records.Count -eq 1) "$($Scenario.Name)：失败现场文件数量不是精确 1。"
        return Get-Content -LiteralPath $records[0].FullName -Raw
    }

    function Assert-EarlyExternalRejection {
        param([Parameter(Mandatory = $true)]$Scenario)
        Assert-True ($Scenario.ExitCode -ne 0) "$($Scenario.Name)：外置前置门禁错误放行。"
        Assert-True (-not $Scenario.Commands.Contains("systemctl stop")) "$($Scenario.Name)：前置拒绝后仍停止服务。"
        Assert-True (-not $Scenario.Commands.Contains("systemctl start")) "$($Scenario.Name)：前置拒绝后仍启动服务。"
        Assert-BaseStatePreserved $Scenario
        Assert-RootBackupsPreserved $Scenario
    }

    function Assert-CollisionTargetPreserved {
        param(
            [Parameter(Mandatory = $true)]$Scenario,
            [Parameter(Mandatory = $true)][string]$Path,
            [Parameter(Mandatory = $true)][string]$Marker,
            [Parameter(Mandatory = $true)][string]$ExpectedMarker
        )
        Assert-True ($Scenario.ExitCode -ne 0) "$($Scenario.Name)：既有目标碰撞错误放行。"
        Assert-True (Test-Path -LiteralPath $Path) "$($Scenario.Name)：既有目标被清理。"
        Assert-True (Test-Path -LiteralPath $Marker -PathType Leaf) "$($Scenario.Name)：既有目标标记被清理。"
        Assert-True ((Get-Content -LiteralPath $Marker -Raw) -eq $ExpectedMarker) "$($Scenario.Name)：既有目标字节被改写。"
    }

    $windowsDeployText = Get-Content -LiteralPath $windowsDeploy -Raw
    Assert-True ($windowsDeployText.Contains('$maxAttempts = if ($Executable -in @("ssh", "scp")) { 3 } else { 1 }') -and
        $windowsDeployText.Contains('SSH 连接暂时不可用') -and
        $windowsDeployText.Contains('卡图缓存探测连接暂时不可用')) `
        "Windows 正式部署入口没有为短时 SSH 限流提供有边界退避重试。"
    Assert-True ($windowsDeployText.Contains('Invoke-External tar -cf $toolBundle') -and
        $windowsDeployText.Contains('Invoke-External scp @sshOptions $toolBundle') -and
        -not $windowsDeployText.Contains('Invoke-External scp @sshOptions $serverScript') -and
        $windowsDeployText.Contains('Remove-Item -LiteralPath $toolBundle -Force')) `
        "Windows 正式部署入口没有把前置工具合并为单次上传并清理本地临时包。"
    $webRouteActivationIndex = $windowsDeployText.IndexOf('''$remoteWebAssetsActivator'' ''$remoteWebAssetsSnippet''', [StringComparison]::Ordinal)
    $prepareStorageIndex = $windowsDeployText.IndexOf('/usr/local/sbin/deploy-legion12-release prepare-storage ''$ServerArtifactRoot''', [StringComparison]::Ordinal)
    $releaseUploadIndex = $windowsDeployText.IndexOf('Invoke-External scp @sshOptions $releaseArchive', [StringComparison]::Ordinal)
    Assert-True ($webRouteActivationIndex -ge 0 -and $webRouteActivationIndex -lt $prepareStorageIndex) `
        "Windows 正式部署入口没有在存储预检前激活严格前端资源路由。"
    Assert-True ($prepareStorageIndex -ge 0 -and $prepareStorageIndex -lt $releaseUploadIndex) `
        "Windows 发布入口没有在大运行包上传前完成外置挂载/容量预检。"
    Assert-True ($windowsDeployText.Contains('"ops/server/nginx-l12-upstream-keepalive.conf"') -and
        $windowsDeployText.Contains('"ops/server/activate-l12-upstream-keepalive.sh"') -and
        $windowsDeployText.Contains('"ops/server/nginx-l12-gzip.conf"') -and
        $windowsDeployText.Contains('"ops/server/activate-l12-gzip.sh"')) `
        "Windows 发布工具随包清单没有包含文本资产 gzip 与 upstream keepalive 片段及其激活器。"
    $keepaliveActivationIndex = $windowsDeployText.IndexOf('''$remoteUpstreamKeepaliveActivator'' ''$remoteUpstreamKeepaliveSnippet''', [StringComparison]::Ordinal)
    $gzipActivationIndex = $windowsDeployText.IndexOf('''$remoteGzipActivator'' ''$remoteGzipSnippet''', [StringComparison]::Ordinal)
    Assert-True ($keepaliveActivationIndex -ge 0 -and $keepaliveActivationIndex -lt $gzipActivationIndex -and $gzipActivationIndex -lt $prepareStorageIndex) `
        "Windows 发布入口未按先 keepalive、后 gzip 的顺序激活：keepalive 会把站点裸 proxy_pass 换成 upstream，顺序颠倒时 nginx -t 会失败。"
    Assert-True ($windowsDeployText.Contains('[switch]$PruneRuntimeBackups') -and
        $windowsDeployText.Contains('if ($PruneRuntimeBackups -and -not $Rollback) { $forcePrefix = ''L12_PRUNE_RUNTIME_BACKUPS=1 '' + $forcePrefix }')) `
        "Windows 发布入口缺少显式的 runtime 快照轮转开关，或该开关会在 rollback 时启用。"
    Assert-True ($windowsDeployText.Contains('''$remoteSharePageActivator'' ''$remoteSharePageSnippet''') -and
        $windowsDeployText.Contains('rmdir ''$remoteToolDir/ops/server'' ''$remoteToolDir/ops'' ''$remoteToolDir''') -and
        $windowsDeployText.Contains("grep -Fq 'og:title'")) `
        "Windows 正式部署入口没有在最终发布连接内激活分享路由并清理远端工具目录。"
    Assert-True ($windowsDeployText.Contains('''$ServerArtifactRoot''')) `
        "Windows 发布入口没有把固定制品根传给最终服务器发布命令。"
    Assert-True ($windowsDeployText.Contains('[Security.SecureString]$DeploymentControlSessionToken') -and
        $windowsDeployText.Contains('[Security.SecureString]$SecureStandardInput') -and
        $windowsDeployText.Contains('Invoke-External -NoRetry -SecureStandardInput $DeploymentControlSessionToken ssh') -and
        -not $windowsDeployText.Contains('$env:L12_DEPLOYMENT_DRAIN_TOKEN')) `
        "Windows 发布入口没有把排空会话限制为 SecureString 到标准输入。"
    Assert-True ($windowsDeployText.Contains('ops/server/l12-deployment-drain-consumer.py') -and
        $windowsDeployText.Contains('/usr/local/libexec/l12-deployment-drain-consumer.py')) `
        "Windows 工具包没有安装与服务器脚本同源的排空消费者。"
    Assert-True ($deployCommand.Parameters.ContainsKey("Rollback") -and
        $deployCommand.Parameters.ContainsKey("DeploymentControlSessionToken")) `
        "Windows 标准入口缺少 rollback 或排空会话参数。"
    Assert-True ($windowsDeployText.Contains('Read-RemoteActiveRuntimeSourceCompatibility') -and
        $windowsDeployText.Contains('$manifest.runtimeSourceCompatibility -cne $activeRuntimeSourceCompatibility')) `
        "Windows rollback 入口没有在上传/停服前比对当前活动包与目标包的 runtime 源兼容指纹。"
    $executorDefinitions = @($deployCommand.ScriptBlock.Ast.FindAll({
        param($node)
        $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Invoke-External'
    }, $true))
    Assert-True ($executorDefinitions.Count -eq 1) "Windows 发布入口没有唯一的真实外部执行器。"
    $finalSecureCalls = @($deployCommand.ScriptBlock.Ast.FindAll({
        param($node)
        if ($node -isnot [Management.Automation.Language.CommandAst] -or $node.GetCommandName() -ne 'Invoke-External') { return $false }
        $parameters = @($node.CommandElements | Where-Object { $_ -is [Management.Automation.Language.CommandParameterAst] } |
            ForEach-Object ParameterName)
        return $parameters -contains 'NoRetry' -and $parameters -contains 'SecureStandardInput' -and
            $node.Extent.Text.Contains('deploy-legion12-release $mode')
    }, $true))
    Assert-True ($finalSecureCalls.Count -eq 1) `
        "正式 cutover 没有通过唯一执行器的 SecureString stdin 且显式单次调用。"

    $secureProbeRoot = Join-Path $fixtureRoot 'secure-stdin-probe'
    New-Item -ItemType Directory -Path $secureProbeRoot -Force | Out-Null
    $secureProbeScript = Join-Path $secureProbeRoot 'probe.ps1'
    $secureProbeCount = Join-Path $secureProbeRoot 'calls.txt'
    $secureProbeProof = Join-Path $secureProbeRoot 'proof.json'
    Write-Utf8NoBom $secureProbeScript @'
param([string]$CountPath,[string]$ProofPath,[string]$ExpectedTokenSha256)
$raw = [Console]::In.ReadToEnd()
$normalized = $raw.TrimEnd("`r", "`n")
$algorithm = [Security.Cryptography.SHA256]::Create()
try {
    $inputHash = (($algorithm.ComputeHash([Text.Encoding]::UTF8.GetBytes($normalized)) | ForEach-Object { $_.ToString('x2') }) -join '')
    $leaked = $false
    foreach ($candidate in @([Environment]::GetCommandLineArgs()) + @([Environment]::GetEnvironmentVariables().Values)) {
        $candidateText = [string]$candidate
        $candidateHash = (($algorithm.ComputeHash([Text.Encoding]::UTF8.GetBytes($candidateText)) | ForEach-Object { $_.ToString('x2') }) -join '')
        if ($candidateHash -ceq $ExpectedTokenSha256) { $leaked = $true }
    }
    [IO.File]::AppendAllText($CountPath, "call`n", [Text.UTF8Encoding]::new($false))
    [ordered]@{
        inputSha256 = $inputHash
        endedWithNewline = $raw.EndsWith("`n", [StringComparison]::Ordinal)
        tokenFoundInArgumentOrEnvironment = $leaked
    } | ConvertTo-Json -Compress | Set-Content -LiteralPath $ProofPath -Encoding utf8
}
finally { $algorithm.Dispose() }
exit 255
'@
    $syntheticToken = 'c' * 64
    $syntheticTokenHash = Get-TextSha256 $syntheticToken
    $secureToken = ConvertTo-SecureString $syntheticToken -AsPlainText -Force
    $secureProbeResult = & {
        param($Definition, $Deadline, $SecureToken, $HostPath, $ProbeScript, $CountPath, $ProofPath, $TokenHash)
        . ([scriptblock]::Create($Definition))
        $DeploymentDeadline = $Deadline
        $threw = $false
        $message = ''
        try {
            Invoke-External -NoRetry -SecureStandardInput $SecureToken $HostPath `
                '-NoLogo' '-NoProfile' '-File' $ProbeScript $CountPath $ProofPath $TokenHash
        }
        catch { $threw = $true; $message = $_.Exception.Message }
        [pscustomobject]@{ Threw = $threw; Message = $message }
    } $executorDefinitions[0].Extent.Text ([DateTimeOffset]::UtcNow.AddMinutes(1)) $secureToken `
        $powerShellPath.Source $secureProbeScript $secureProbeCount $secureProbeProof $syntheticTokenHash
    $secureToken = $null
    $secureProof = Get-Content -LiteralPath $secureProbeProof -Raw | ConvertFrom-Json
    Assert-True ($secureProbeResult.Threw -and @(Get-Content -LiteralPath $secureProbeCount).Count -eq 1) `
        "未知 cutover 返回没有在第一次调用后失败关闭。"
    Assert-True ($secureProof.inputSha256 -ceq $syntheticTokenHash -and $secureProof.endedWithNewline) `
        "SecureString 会话没有精确通过一次标准输入交给远端事务。"
    Assert-True (-not $secureProof.tokenFoundInArgumentOrEnvironment -and
        -not $secureProbeResult.Message.Contains($syntheticToken) -and
        -not $windowsDeployText.Contains('$env:L12_DEPLOYMENT_DRAIN_TOKEN')) `
        "排空会话泄漏到 argv、环境、错误或产品日志路径。"
    $artifactRootAst = $deployCommand.ScriptBlock.Ast.ParamBlock.Parameters |
        Where-Object { $_.Name.VariablePath.UserPath -eq "ServerArtifactRoot" }
    Assert-True ($artifactRootAst.DefaultValue.Extent.Text -eq '"/opt"') `
        "Windows 发布入口默认制品根不是稳定 /opt 目录。"
    $invalidArtifactRootEntrypoint = Invoke-NativeCapture -Executable $powerShellPath.Source -Arguments @(
        "-NoProfile", "-File", $windowsDeploy, "-ServerArtifactRoot", "/tmp", "-DryRun"
    )
    Assert-True ($invalidArtifactRootEntrypoint.ExitCode -ne 0) "Windows 发布入口接受了任意服务器制品根。"
    Assert-True (-not $invalidArtifactRootEntrypoint.Output.Contains("同步并核对 GitHub main")) `
        "非法服务器制品根在参数绑定拒绝前已进入发布流程。"

    $success = Invoke-ServerScenario -Name "success" -SeedStorageCleanup
    $successFailureDetails = if ($success.ExitCode -eq 0) {
        ""
    }
    else {
        $successFailureRecord = Get-ChildItem -LiteralPath (Join-Path $success.Root "opt\legion12-deployment\failures") `
            -Filter "deploy-*.txt" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -eq $successFailureRecord) { "（无失败现场文件）" }
        else { Get-Content -LiteralPath $successFailureRecord.FullName -Raw }
    }
    Assert-True ($success.ExitCode -eq 0) "精确版本部署行为夹具失败：$($success.Output)`n失败现场：$successFailureDetails`n命令轨迹：$($success.Commands)"
    $acquireIndex = $success.Commands.IndexOf("drain-consumer acquire-stop deploy", [StringComparison]::Ordinal)
    $stopIndex = $success.Commands.IndexOf("systemctl stop", [StringComparison]::Ordinal)
    $startIndex = $success.Commands.IndexOf("systemctl start", [StringComparison]::Ordinal)
    $observeIndex = $success.Commands.IndexOf("drain-consumer observe-restart deploy", [StringComparison]::Ordinal)
    $cancelIndex = $success.Commands.IndexOf("drain-consumer cancel-open deploy", [StringComparison]::Ordinal)
    Assert-True ($acquireIndex -ge 0 -and $acquireIndex -lt $stopIndex -and $stopIndex -lt $startIndex -and
        $startIndex -lt $observeIndex -and $observeIndex -lt $cancelIndex) `
        "成功发布没有按 consume -> stop -> new PID/epoch observe -> exact cancel 顺序执行。"
    Assert-True (-not ($success.Output + $success.Commands).Contains(("1" * 64))) `
        "排空会话泄漏到发布输出或命令轨迹。"
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $success.Root "opt\legion12-runtime\.maintenance-sandbox-drain"))) "成功发布后没有仅解除临时沙盒围栏。"
    Assert-True ($success.Commands.Contains("curl http://127.0.0.1:8083/health")) "成功路径没有核验目标机本地健康身份。"
    Assert-True ($success.Commands.Contains("curl https://legion-12.com/health")) "成功路径没有核验公网健康身份。"
    Assert-True ($success.Commands.Contains("ws://127.0.0.1:8083/ws")) "成功路径没有执行本机 WebSocket 探针。"
    Assert-True ($success.Commands.Contains("wss://legion-12.com/ws")) "成功路径没有执行公网 WebSocket 探针。"
    $successInfo = Get-Content -LiteralPath (Join-Path $success.Root "opt\legion12-deployment\deployment-info.txt") -Raw
    Assert-True ($successInfo.StartsWith("Legion12 正式服`n") -or $successInfo.StartsWith("Legion12 正式服`r`n")) `
        "成功元数据标题未标识正式服。"
    Assert-True ($successInfo.Contains($commitB)) "成功元数据未绑定目标提交。"
    Assert-True ($successInfo.Contains("部署动作：deploy") -and
        $successInfo.Contains("v1 consumer-level binding（非服务端原子 package binding）") -and
        $successInfo.Contains("部署事务绑定SHA256：")) `
        "成功元数据冒称服务端原子绑定或缺少 consumer-level action/package 绑定。"
    Assert-True ($successInfo.Contains("服务器制品根：/opt")) "默认发布元数据未记录兼容的 /opt 制品根。"
    Assert-True (Test-Path -LiteralPath $success.ExpectedRelease -PathType Container) "默认发布没有落入既有 /opt release 布局。"
    $successBackupSha = Assert-BackupReceipt $success
    Assert-True ($successInfo.Contains("部署前运行数据快照SHA256：$successBackupSha")) "默认发布元数据与最终备份 SHA256 不一致。"
    Assert-True ((Get-Content -LiteralPath (Join-Path $success.StaticWebAssets "assets\Page-old.js") -Raw) -eq "export const release = 'old'") `
        "上一版 JS 未进入兼容资源池或内容被改写。"
    Assert-True ((Get-Content -LiteralPath (Join-Path $success.StaticWebAssets "assets\Page-old.css") -Raw) -eq ".old{display:block}") `
        "上一版 CSS 未进入兼容资源池或内容被改写。"
    Assert-True ((Get-Content -LiteralPath (Join-Path $success.StaticWebAssets "assets\Page-new.js") -Raw) -eq "export const release = 'new'") `
        "当前版 JS 未进入兼容资源池。"
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $success.StaticWebAssets "assets\expired-orphan.js"))) `
        "超过 48 小时且不属于 current/previous 的资源未清理。"
    Assert-True (Test-Path -LiteralPath (Join-Path $success.StaticWebAssets "assets\recent-orphan.js") -PathType Leaf) `
        "未满 24 小时的资源被提前清理。"
    Assert-True (Test-Path -LiteralPath $success.SeededRetainedRelease -PathType Container) `
        "最近第二个可回滚 release 被误删。"
    Assert-True (-not (Test-Path -LiteralPath $success.SeededRemovedRelease)) `
        "超出 current + 两个回滚版本边界的旧 release 未清理。"
    Assert-True (Test-Path -LiteralPath $success.SeededRuntimeBackup -PathType Leaf) `
        "默认关闭的 runtime 快照删除策略误删旧快照。"
    Assert-True (Test-Path -LiteralPath "$($success.SeededRuntimeBackup).sha256" -PathType Leaf) `
        "runtime 快照保留时误删对应 SHA256 sidecar。"
    Assert-True (-not (Test-Path -LiteralPath $success.SeededConsumedIncoming)) `
        "可证明已消费的 incoming 制品未清理。"
    Assert-True (Test-Path -LiteralPath $success.SeededUnprovenIncoming -PathType Leaf) `
        "无法证明已消费的 incoming 制品被误删。"
    Assert-True (-not (Test-Path -LiteralPath $success.SeededStaging)) `
        "废弃受管 staging 目录未清理。"
    Assert-True (-not (Test-Path -LiteralPath $success.SeededOrphanCardAssets)) `
        "无 retained release 引用的内容寻址卡图版本未清理。"
    Assert-True ($success.Output.Contains("runtime 快照默认仅统计不删除")) `
        "成功部署没有明确报告 runtime 快照默认不删除。"
    Assert-True ($success.Output.Contains("部署后存储收口：清理前=") -and $success.Output.Contains("释放=")) `
        "成功部署没有报告收口前后空间统计。"

    $legacyDefaultRoot = Invoke-ServerScenario -Name "legacy-default-root" -Mode "dry-run" -OmitArtifactRootArgument
    Assert-True ($legacyDefaultRoot.ExitCode -eq 0) "省略新增位置参数的旧服务器调用不再默认使用 /opt：$($legacyDefaultRoot.Output)"
    Assert-True (-not $legacyDefaultRoot.Commands.Contains("systemctl stop")) "兼容调用的 dry-run 错误停止服务。"
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $legacyDefaultRoot.Root "www\legion12"))) "省略位置参数时错误启用了外置布局。"

    $serverInvalidRoot = Invoke-ServerScenario -Name "server-invalid-root" -ArtifactRoot "/tmp"
    Assert-True ($serverInvalidRoot.ExitCode -ne 0) "服务器入口接受了任意制品根。"
    Assert-True ($serverInvalidRoot.Output.Contains("只允许 /opt 或 /www/legion12")) "服务器制品根拒绝没有明确固定白名单。"
    Assert-True ([string]::IsNullOrEmpty($serverInvalidRoot.Commands)) "非法服务器制品根在拒绝前执行了系统命令。"

    $lowSystemCapacity = Invoke-ServerScenario -Name "system-below-10gib-fail-closed" `
        -ArtifactRoot "/www/legion12" -SystemAvailableBytes ([long](10GB - 1))
    Assert-True ($lowSystemCapacity.ExitCode -ne 0) "系统盘低于 10 GiB 时发布意外成功。"
    Assert-True ($lowSystemCapacity.Output.Contains("不足 10 GiB")) "系统盘容量拒绝原因不明确。"
    Assert-True (-not $lowSystemCapacity.Commands.Contains("systemctl stop")) "系统盘容量拒绝发生在停服之后。"
    Assert-True ((Get-Content -LiteralPath (Join-Path $lowSystemCapacity.Root "opt\legion12-runtime\authoritative-before.txt") -Raw) -eq "preserve") `
        "系统盘容量拒绝改动了权威 runtime。"
    Assert-RootBackupsPreserved $lowSystemCapacity
    Assert-True ($lowSystemCapacity.Output.Contains("release=") -and $lowSystemCapacity.Output.Contains("runtime=") -and `
        $lowSystemCapacity.Output.Contains("systemMinimumBytes=10737418240")) "系统盘固定路径容量报告缺失。"

    $externalSuccess = Invoke-ServerScenario -Name "external-success" -ArtifactRoot "/www/legion12"
    Assert-True ($externalSuccess.ExitCode -eq 0) "外置制品路径发布失败：$($externalSuccess.Output)"
    Assert-True (Test-Path -LiteralPath $externalSuccess.ExpectedRelease -PathType Container) "外置 release 未落到固定独立盘目录。"
    Assert-True ((Get-Content -LiteralPath (Join-Path $externalSuccess.ExpectedRelease ".deployment-commit") -Raw).Trim() -eq $commitB) `
        "外置 release 提交标记错误。"
    $externalInfo = Get-Content -LiteralPath (Join-Path $externalSuccess.Root "opt\legion12-deployment\deployment-info.txt") -Raw
    Assert-True ($externalInfo.Contains("服务器制品根：/www/legion12")) "外置发布元数据没有固定制品根。"
    Assert-True ($externalInfo.Contains("活动版本：$(ConvertTo-MsysPath $externalSuccess.ExpectedRelease)")) `
        "外置发布元数据没有绑定外盘 release。"
    $externalBackupSha = Assert-BackupReceipt $externalSuccess
    Assert-True ($externalInfo.Contains("部署前运行数据快照SHA256：$externalBackupSha")) "外置发布元数据与最终备份 SHA256 不一致。"
    Assert-RootBackupsPreserved $externalSuccess
    Assert-True ($externalSuccess.Output.Contains("policyFloorBytes=4294967296") -and `
        $externalSuccess.Output.Contains("uploadPrepareBytes=15032385536") -and $externalSuccess.Output.Contains("postPlanReserveBytes=8589934592")) `
        "数据盘报告没有同时保留 4 GiB 政策下限、14 GiB 上传门和 8 GiB 余量。"
    $externalRootPosix = ConvertTo-MsysPath $externalSuccess.ExternalArtifactRoot
    $externalStageParentPosix = "$externalRootPosix/staging"
    $externalReleaseParentPosix = "$externalRootPosix/releases"
    $externalCardParentPosix = "$externalRootPosix/card-assets"
    $externalWebParentPosix = "$externalRootPosix/web-assets"
    Assert-True ($externalSuccess.Commands.Contains("chmod 0755 $externalRootPosix $externalCardParentPosix $externalWebParentPosix $externalWebParentPosix/assets $externalStageParentPosix $externalReleaseParentPosix")) `
        "外置 staging/release/card/web-assets 根没有以 0755 建立真实账号穿越边界。"
    Assert-True ($externalSuccess.Commands.Contains("chmod 0700 $externalRootPosix/incoming $externalRootPosix/runtime-backups")) `
        "外置 incoming/runtime-backups 没有保持 0700。"
    Assert-True ($externalSuccess.Commands.Contains("runuser -u legion12 -- test -x $externalRootPosix -a -x $externalStageParentPosix -a -x $externalReleaseParentPosix")) `
        "发布前没有以服务账号验证外置 staging/release 穿越权限。"
    Assert-True ($externalSuccess.Commands.Contains("runuser -u www-data -- test -x $externalRootPosix -a -x $externalStageParentPosix -a -x $externalCardParentPosix -a -x $externalWebParentPosix")) `
        "发布前没有以 Nginx 账号验证外置 staging/card/web-assets 权限。"
    Assert-True ($externalSuccess.Commands.Contains("runuser -u legion12 -- test -r $externalStageParentPosix/legion12-staging-")) `
        "解包后没有以服务账号验证外置 staging 文件读取。"
    Assert-True ($externalSuccess.Commands.Contains("runuser -u www-data -- test -r $externalStageParentPosix/legion12-staging-")) `
        "解包后没有以 Nginx 账号验证外置 staging 文件读取。"

    $maintenanceSuccess = Invoke-ServerScenario -Name "maintenance-success" -HealthStatus "maintenance"
    Assert-True ($maintenanceSuccess.ExitCode -eq 0) "维护门禁下精确版本部署被错误判定失败：$($maintenanceSuccess.Output)"

    $rollbackSuccess = Invoke-ServerScenario -Name "rollback-success" -Mode "rollback"
    Assert-True ($rollbackSuccess.ExitCode -eq 0) "标准 rollback 未复用同一排空消费者安全时序：$($rollbackSuccess.Output)"
    Assert-True ($rollbackSuccess.Commands.Contains("drain-consumer acquire-stop rollback") -and
        $rollbackSuccess.Commands.Contains("drain-consumer observe-restart rollback") -and
        $rollbackSuccess.Commands.Contains("drain-consumer cancel-open rollback")) `
        "rollback action 未绑定到 consumer-level operation/package 事务。"
    $rollbackInfo = Get-Content -LiteralPath (Join-Path $rollbackSuccess.Root "opt\legion12-deployment\deployment-info.txt") -Raw
    Assert-True ($rollbackInfo.Contains("部署动作：rollback")) "rollback 成功元数据没有记录精确动作。"

    $rollbackCompatibilityRejected = Invoke-ServerScenario -Name "rollback-runtime-source-mismatch" `
        -Mode "rollback" -RuntimeCompatibilityMismatch
    Assert-True ($rollbackCompatibilityRejected.ExitCode -ne 0) `
        "runtime 源指纹不同的祖先 rollback 被错误接受。"
    Assert-True (-not $rollbackCompatibilityRejected.Commands.Contains("drain-consumer") -and
        -not $rollbackCompatibilityRejected.Commands.Contains("systemctl stop")) `
        "runtime 源不兼容 rollback 在拒绝前已消费许可或停服。"
    Assert-BaseStatePreserved $rollbackCompatibilityRejected

    foreach ($capabilityFault in @("missing", "bad-protocol", "wrong-commit", "missing-runtime-fingerprint", "bad-runtime-fingerprint")) {
        $capabilityRejected = Invoke-ServerScenario -Name "capability-$capabilityFault" -CapabilityFault $capabilityFault
        Assert-True ($capabilityRejected.ExitCode -ne 0) "运行包能力标记错误被接受：$capabilityFault"
        Assert-True (-not $capabilityRejected.Commands.Contains("drain-consumer") -and
            -not $capabilityRejected.Commands.Contains("systemctl stop")) `
            "运行包能力标记拒绝发生在消费许可或停服之后：$capabilityFault"
        Assert-BaseStatePreserved $capabilityRejected
    }

    foreach ($drainFault in @("unavailable", "blocker", "duplicate-private-stage")) {
        $drainRejected = Invoke-ServerScenario -Name "drain-$drainFault" -DrainFault $drainFault
        Assert-True ($drainRejected.ExitCode -ne 0) "排空控制面拒绝被旧停服流程绕过：$drainFault"
        Assert-True ($drainRejected.Commands.Contains("drain-consumer acquire-stop") -and
            -not $drainRejected.Commands.Contains("systemctl stop")) `
            "排空控制面不可用/有历史 blocker 时仍停止服务：$drainFault"
        Assert-True (-not (Test-Path -LiteralPath (Join-Path $drainRejected.Root "opt\legion12-deployment\deployment-blocked.txt"))) `
            "消费者已证明 open/unchanged 时被错误固化为未知围栏：$drainFault"
        # Proven open/unchanged refusal intentionally does not create a blocked
        # incident. Its existing scenario log is the durable evidence location.
        $refusalLogPath = Join-Path $drainRejected.Root 'scenario-output.log'
        Assert-True (Test-Path -LiteralPath $refusalLogPath -PathType Leaf) 'Consumer refusal did not leave its existing scenario log.'
        $refusalLog = Get-Content -LiteralPath $refusalLogPath -Raw
        $jsonLine = [regex]::Match($refusalLog, '(?m)validatedFailureJson=(\{[^\r\n]+\})')
        Assert-True ($jsonLine.Success) 'Consumer refusal JSON was discarded before the scenario log.'
        $refusal = $jsonLine.Groups[1].Value | ConvertFrom-Json
        Assert-True ($refusal.schema -eq 1 -and $refusal.ok -eq $false -and $refusal.failedStage -eq 'seal' -and
            $refusal.reasonCode -eq $(if ($drainFault -eq 'unavailable') { 'PROTOCOL_UNAVAILABLE' } else { 'DRAIN_TIMEOUT' })) `
            'Persisted consumer refusal changed the actual fixed-contract fields.'
        Assert-True ($drainRejected.Output.Contains('validatedFailureJson=') -and
            -not ($drainRejected.Output + $refusalLog).Contains('PRIVATE_SENTINEL_') -and
            -not ($drainRejected.Output + $refusalLog).Contains(('1' * 64))) 'Consumer refusal evidence leaked untrusted content or the stdin token.'
        Assert-BaseStatePreserved $drainRejected
    }

    foreach ($drainFault in @("invalid-receipt", "closed", "private-stage", "private-key", "invalid-json")) {
        $drainUnknown = Invoke-ServerScenario -Name "drain-$drainFault" -DrainFault $drainFault
        Assert-True ($drainUnknown.ExitCode -ne 0) "未知/closed 排空状态被继续执行：$drainFault"
        Assert-True (-not $drainUnknown.Commands.Contains("systemctl stop")) `
            "未知/closed 排空状态触发了未经证明的停服：$drainFault"
        Assert-True (Test-Path -LiteralPath (Join-Path $drainUnknown.Root "opt\legion12-deployment\deployment-blocked.txt") -PathType Leaf) `
            "未知/closed 排空状态没有留下人工对账阻断：$drainFault"
        $blockedText = Get-Content -LiteralPath (Join-Path $drainUnknown.Root 'opt\legion12-deployment\deployment-blocked.txt') -Raw
        Assert-True (-not ($drainUnknown.Output + $blockedText).Contains('PRIVATE_SENTINEL_') -and
            -not ($drainUnknown.Output + $blockedText).Contains(('1' * 64))) 'Untrusted consumer refusal leaked private content.'
        if ($drainFault -in @('private-stage', 'private-key', 'invalid-json')) {
            Assert-True ($blockedText.Contains('drainFailureCode=CONSUMER_REJECTED') -and
                -not $drainUnknown.Output.Contains('validatedFailureJson=')) 'An untrusted failure body was accepted as evidence.'
        }
        Assert-BaseStatePreserved $drainUnknown
    }

    $deadlineRejected = Invoke-ServerScenario -Name "drain-deadline-reserve" -DeadlineOffsetSeconds 899
    Assert-True ($deadlineRejected.ExitCode -ne 0) "不足取消/恢复预算的截止时间仍进入排空。"
    Assert-True (-not $deadlineRejected.Commands.Contains("drain-consumer") -and
        -not $deadlineRejected.Commands.Contains("systemctl stop")) `
        "截止时间在 helper/stop 前没有再次失败关闭。"
    Assert-BaseStatePreserved $deadlineRejected

    $stopUnknown = Invoke-ServerScenario -Name "drain-stop-unconfirmed" -FailStopConfirmation
    Assert-True ($stopUnknown.ExitCode -ne 0 -and $stopUnknown.Commands.Contains("drain-consumer acquire-stop")) `
        "停服不确认夹具没有到达许可消费边界。"
    Assert-True (Test-Path -LiteralPath (Join-Path $stopUnknown.Root "opt\legion12-deployment\deployment-blocked.txt") -PathType Leaf) `
        "停服不确认没有保留最新 runtime 与人工对账阻断。"
    Assert-True (-not $stopUnknown.Commands.Contains("systemctl start")) `
        "停服不确认时错误启动了新旧程序。"

    $preexistingFence = Invoke-ServerScenario -Name "sandbox-fence-preexisting" -PreexistingSandboxFence
    $preexistingFencePath = Join-Path $preexistingFence.Root "opt\legion12-runtime\.maintenance-sandbox-drain"
    Assert-True ($preexistingFence.ExitCode -ne 0 -and
        -not $preexistingFence.Commands.Contains("drain-consumer") -and
        -not $preexistingFence.Commands.Contains("systemctl stop")) `
        "常规消费者在既有沙盒围栏存在时仍消费许可或停服。"
    Assert-True ((Get-Content -LiteralPath $preexistingFencePath -Raw) -ceq "foreign-preexisting-fence`n") `
        "常规消费者改写或删除了未知既有沙盒围栏。"

    $racingFence = Invoke-ServerScenario -Name "sandbox-fence-race-after-consume" -DrainFault "sandbox-fence-race"
    $racingFencePath = Join-Path $racingFence.Root "opt\legion12-runtime\.maintenance-sandbox-drain"
    Assert-True ($racingFence.ExitCode -ne 0 -and
        $racingFence.Commands.Contains("drain-consumer acquire-stop") -and
        -not $racingFence.Commands.Contains("drain-consumer cancel-open")) `
        "许可消费后围栏竞态没有失败关闭。"
    Assert-True ((Get-Content -LiteralPath $racingFencePath -Raw) -ceq "foreign-race-fence`n") `
        "原子创建失败后改写或删除了竞态产生的未知围栏。"
    Assert-True (Test-Path -LiteralPath (Join-Path $racingFence.Root "opt\legion12-deployment\deployment-blocked.txt") -PathType Leaf) `
        "许可消费后围栏竞态没有留下人工对账阻断。"

    $driftedFence = Invoke-ServerScenario -Name "sandbox-fence-content-drift" `
        -DriftSandboxFenceOwnership -WriteOnStart
    $driftedFencePath = Join-Path $driftedFence.Root "opt\legion12-runtime\.maintenance-sandbox-drain"
    Assert-True ($driftedFence.ExitCode -ne 0 -and
        $driftedFence.Commands.Contains("systemctl start") -and
        -not $driftedFence.Commands.Contains("drain-consumer cancel-open")) `
        "最终清理前围栏内容漂移仍被删除或开放。"
    Assert-True ((Get-Content -LiteralPath $driftedFencePath -Raw) -ceq "foreign-drift-fence`n") `
        "最终清理错误删除或改写了内容已漂移的围栏。"
    Assert-True (Test-Path -LiteralPath (Join-Path $driftedFence.Root "opt\legion12-runtime\post-launch-write.txt") -PathType Leaf) `
        "围栏归属漂移后没有保留目标程序写入的最新 runtime。"
    Assert-True (Test-Path -LiteralPath (Join-Path $driftedFence.Root "opt\legion12-deployment\deployment-blocked.txt") -PathType Leaf) `
        "围栏归属漂移没有留下人工对账阻断。"

    $fenceCleanupRejected = Invoke-ServerScenario -Name "sandbox-fence-cleanup-failure" `
        -FailSandboxFenceCleanup -WriteOnStart
    Assert-True ($fenceCleanupRejected.ExitCode -ne 0 -and
        -not $fenceCleanupRejected.Commands.Contains("drain-consumer cancel-open")) `
        "沙盒围栏无法严格清除时仍执行 exact cancel/Open 或报告成功。"
    Assert-True (Test-Path -LiteralPath (Join-Path $fenceCleanupRejected.Root "opt\legion12-deployment\deployment-blocked.txt") -PathType Leaf) `
        "沙盒围栏清理失败没有保留排空状态并写入人工对账阻断。"
    Assert-True (Test-Path -LiteralPath (Join-Path $fenceCleanupRejected.Root "opt\legion12-runtime\post-launch-write.txt") -PathType Leaf) `
        "沙盒围栏清理失败丢失目标程序已经写入的最新 runtime。"

    foreach ($postStartFault in @("observe-failure", "cancel-failure")) {
        $closedTarget = Invoke-ServerScenario -Name "drain-$postStartFault" -DrainFault $postStartFault -WriteOnStart
        Assert-True ($closedTarget.ExitCode -ne 0 -and $closedTarget.Commands.Contains("systemctl start")) `
            "重启后排空故障没有到达目标进程边界：$postStartFault"
        Assert-True (([regex]::Matches($closedTarget.Commands, 'systemctl start')).Count -eq 1 -and
            ([regex]::Matches($closedTarget.Commands, 'systemctl stop')).Count -ge 2) `
            "重启后排空故障错误恢复旧程序或未停止目标程序：$postStartFault"
        Assert-True (Test-Path -LiteralPath (Join-Path $closedTarget.Root "opt\legion12-runtime\post-launch-write.txt") -PathType Leaf) `
            "重启后排空故障丢失了目标程序最新 runtime：$postStartFault"
        $rawProofFiles = @(Get-ChildItem -LiteralPath (Join-Path $closedTarget.Root 'opt\legion12-deployment\runtime-backups') -Filter '*.proof.json' -File)
        Assert-True ($rawProofFiles.Count -eq 1) "重启后失败没有保留真实停服证明：$postStartFault"
        $rawProof = Get-Content -LiteralPath $rawProofFiles[0].FullName -Raw | ConvertFrom-Json
        Assert-True ($rawProof.verified -eq $true -and $rawProof.latestDatabaseAndWalEqualBackup -eq $true) `
            "重启后保留的停服证明并非实际成功验证结果：$postStartFault"
        Assert-True ([IO.File]::ReadAllBytes($rawProofFiles[0].FullName)[-1] -eq 10) `
            "停服证明丢失校验器实际stdout末尾换行：$postStartFault"
        $sandboxFencePath = Join-Path $closedTarget.Root "opt\legion12-runtime\.maintenance-sandbox-drain"
        if ($postStartFault -eq "observe-failure") {
            Assert-True (Test-Path -LiteralPath $sandboxFencePath -PathType Leaf) `
                "observe 失败在最终清理前错误清除了沙盒围栏。"
        }
        else {
            Assert-True (-not (Test-Path -LiteralPath $sandboxFencePath)) `
                "cancel 失败发生在已确认清除沙盒围栏之后，却重新制造了未绑定围栏。"
        }
    }

    $wrongMountTarget = Invoke-ServerScenario -Name "external-wrong-mount-target" -ArtifactRoot "/www/legion12" `
        -ExternalMountTarget "/unexpected-mount"
    Assert-EarlyExternalRejection $wrongMountTarget
    Assert-True ($wrongMountTarget.Output.Contains("不在独立精确挂载点")) "外置挂载点拒绝原因不明确。"

    $sameMountSource = Invoke-ServerScenario -Name "external-same-root-source" -ArtifactRoot "/www/legion12" `
        -ExternalMountSource "test-root-device"
    Assert-EarlyExternalRejection $sameMountSource
    Assert-True ($sameMountSource.Output.Contains("不是独立文件系统")) "外置盘与根盘同源没有明确拒绝。"

    $readOnlyMount = Invoke-ServerScenario -Name "external-readonly-mount" -ArtifactRoot "/www/legion12" `
        -ExternalMountOptions "ro,relatime"
    Assert-EarlyExternalRejection $readOnlyMount
    Assert-True ($readOnlyMount.Output.Contains("不是发布流程所需的 rw 挂载")) "只读外置挂载没有明确拒绝。"

    $missingPersistentMount = Invoke-ServerScenario -Name "external-missing-fstab" -ArtifactRoot "/www/legion12" `
        -ExternalFstabTarget "/unexpected-mount"
    Assert-EarlyExternalRejection $missingPersistentMount
    Assert-True ($missingPersistentMount.Output.Contains("缺少持久挂载配置")) "缺少持久挂载配置没有明确拒绝。"

    $symlinkMount = Invoke-ServerScenario -Name "external-symlink-mount" -ArtifactRoot "/www/legion12" -ExternalMountSymlink
    Assert-EarlyExternalRejection $symlinkMount
    Assert-True ($symlinkMount.Output.Contains("符号链接或越界") -or $symlinkMount.Output.Contains("受管目录")) `
        "外置挂载软链/越界没有明确拒绝：$($symlinkMount.Output)"

    $lowExternalCapacity = Invoke-ServerScenario -Name "external-low-capacity" -ArtifactRoot "/www/legion12" `
        -ExternalAvailableBytes ([long](13GB))
    Assert-EarlyExternalRejection $lowExternalCapacity
    Assert-True ($lowExternalCapacity.Output.Contains("不足 14 GiB")) "外置盘 14 GiB 前置容量门槛没有明确拒绝。"
    Assert-True (-not $lowExternalCapacity.Output.Contains("自动删除")) "外置容量不足路径错误尝试自动清理。"

    $externalDryRun = Invoke-ServerScenario -Name "external-dry-run" -ArtifactRoot "/www/legion12" -Mode "dry-run"
    Assert-True ($externalDryRun.ExitCode -eq 0) "外置 dry-run 失败：$($externalDryRun.Output)"
    Assert-True (-not $externalDryRun.Commands.Contains("systemctl stop")) "外置 dry-run 错误停止服务。"
    Assert-True (-not (Test-Path -LiteralPath $externalDryRun.ExpectedRelease)) "外置 dry-run 错误发布了最终 release。"
    Assert-True (-not (Test-Path -LiteralPath $externalDryRun.ExpectedBackup)) "外置 dry-run 错误创建了 runtime 备份。"
    Assert-True (-not (Test-Path -LiteralPath $externalDryRun.ExistingStagePath)) "外置 dry-run 遗留 staging。"
    Assert-RootBackupsPreserved $externalDryRun
    Assert-True (!(Test-Path $externalDryRun.IncomingPackage)) "默认演练不应保留运行包"
    $prepared = Invoke-ServerScenario -Name "prepared-release" -Mode "dry-run" -StageRelease
    Assert-True ($prepared.ExitCode -eq 0 -and (Test-Path $prepared.IncomingPackage) -and
        (Get-FileHash $prepared.IncomingPackage).Hash -eq $prepared.IncomingHash -and
        !(Test-Path $prepared.ExpectedBackup) -and !(Test-Path $prepared.ExpectedRelease)) "候选归档保留或演练隔离失败"

    $externalOptCardReuse = Invoke-ServerScenario -Name "external-opt-card-reuse" -ArtifactRoot "/www/legion12" `
        -Mode "dry-run" -CardAssetsScenario "opt-cache"
    Assert-True ($externalOptCardReuse.ExitCode -eq 0) "外置发布无法复用现有 /opt 卡图缓存：$($externalOptCardReuse.Output)"
    $optCardManifestPosix = "$(ConvertTo-MsysPath $externalOptCardReuse.CardAssetsFixture)/card-assets.manifest.json"
    Assert-True ($externalOptCardReuse.Commands.Contains("runuser -u www-data -- test -r $optCardManifestPosix")) `
        "外置发布没有以 Nginx 账号核验复用的 /opt 卡图。"
    Assert-True (-not (Test-Path -LiteralPath $externalOptCardReuse.ExternalCardTarget)) `
        "复用 /opt 卡图时错误复制到外置盘。"
    Assert-RootBackupsPreserved $externalOptCardReuse

    $externalNewCard = Invoke-ServerScenario -Name "external-new-card" -ArtifactRoot "/www/legion12" `
        -Mode "dry-run" -CardAssetsScenario "external-archive"
    Assert-True ($externalNewCard.ExitCode -eq 0) "新增卡图包无法在外置 staging 完整验证：$($externalNewCard.Output)"
    $externalCardStage = Join-Path (Join-Path $externalNewCard.ExternalArtifactRoot "staging") `
        "legion12-card-assets-staging-$($externalNewCard.CardAssetsHash)-20260909T000000Z"
    Assert-True (-not (Test-Path -LiteralPath $externalCardStage)) "外置新增卡图 dry-run 后遗留 staging。"
    Assert-True (-not (Test-Path -LiteralPath $externalNewCard.ExternalCardTarget)) "外置新增卡图 dry-run 错误发布最终缓存。"
    Assert-True ($externalNewCard.Commands.Contains("runuser -u www-data -- test -r $(ConvertTo-MsysPath $externalCardStage)/card-assets.manifest.json")) `
        "外置新增卡图没有在 staging 以 Nginx 账号验证读取权限。"
    Assert-RootBackupsPreserved $externalNewCard

    $retiredNode = Invoke-ServerScenario -Name "retired-node" -DisabledService
    Assert-True ($retiredNode.ExitCode -ne 0) "已禁用服务的退役节点通过了服务器发布自检。"
    Assert-True (-not $retiredNode.Commands.Contains("systemctl stop")) "退役节点拒绝前已停止或改动服务。"

    foreach ($blockedMode in @("deploy", "dry-run")) {
        $blockedRetry = Invoke-ServerScenario -Name "preexisting-block-$blockedMode" -Mode $blockedMode -PreexistingBlock
        $blockedMarker = Join-Path $blockedRetry.Root "opt\legion12-deployment\deployment-blocked.txt"
        $blockedActive = Join-Path $blockedRetry.Root "opt\legion12-test"
        $blockedRuntime = Join-Path $blockedRetry.Root "opt\legion12-runtime"
        Assert-True ($blockedRetry.ExitCode -ne 0) "已有人工对账阻断时仍允许 $blockedMode。"
        Assert-True ($blockedRetry.Output.Contains("人工对账")) "已有阻断的拒绝没有给出人工对账指引。"
        Assert-True (-not $blockedRetry.Commands.Contains("systemctl stop")) "已有阻断时 $blockedMode 仍执行了停服。"
        Assert-True (-not $blockedRetry.Commands.Contains("systemctl start")) "已有阻断时 $blockedMode 仍执行了启动。"
        Assert-True ((Get-Content -LiteralPath (Join-Path $blockedActive ".deployment-commit") -Raw).Trim() -eq $commitA) "已有阻断时活动版本发生变化。"
        Assert-True (-not ((Get-Item -LiteralPath $blockedActive).Attributes -band [IO.FileAttributes]::ReparsePoint)) "已有阻断时活动入口被替换。"
        Assert-True ((Get-Content -LiteralPath (Join-Path $blockedRuntime "authoritative-before.txt") -Raw) -eq "preserve") "已有阻断时 runtime 发生变化。"
        Assert-True ((Get-Content -LiteralPath $blockedMarker -Raw) -eq "manual-reconciliation-required`n") "已有阻断标记被改写或删除。"
        $blockedReleaseMarkers = @(Get-ChildItem -LiteralPath (Join-Path $blockedRetry.Root "opt\legion12-releases") -Recurse -Filter ".deployment-commit" -File -ErrorAction SilentlyContinue)
        Assert-True ($blockedReleaseMarkers.Count -eq 0) "已有阻断时仍创建了可切换 release。"
    }

    $sameCandidateBlock = Invoke-ServerScenario -Name "same-candidate-stale-block" -SameCandidateStaleBlock
    $sameCandidateMarker = Join-Path $sameCandidateBlock.Root "opt\legion12-deployment\deployment-blocked.txt"
    $sameCandidateReceipts = @(Get-ChildItem -LiteralPath (Join-Path $sameCandidateBlock.Root "opt\legion12-deployment\reconciled-failures") -Filter "*-reconciled.json" -File -ErrorAction SilentlyContinue)
    Assert-True ($sameCandidateBlock.ExitCode -eq 0) "同候选、服务已 open/zero-lease 的陈旧阻断标记没有自动收口：$($sameCandidateBlock.Output)"
    Assert-True (-not (Test-Path -LiteralPath $sameCandidateMarker)) "已验证可收口的同候选阻断标记仍被保留。"
    Assert-True ($sameCandidateReceipts.Count -eq 1) "同候选阻断标记没有写入唯一 reconciliation 回执。"

    $localStale = Invoke-ServerScenario -Name "local-stale" -LocalCommitOverride $commitA -WriteOnStart
    Assert-True ($localStale.ExitCode -ne 0) "本机仍运行旧提交时部署被错误判定成功。"
    Assert-True (Test-Path -LiteralPath (Join-Path $localStale.Root "opt\legion12-runtime\.maintenance-sandbox-drain")) "验证失败后错误解除沙盒发布围栏。"
    Assert-True ((Test-Path -LiteralPath (Join-Path $localStale.Root "opt\legion12-runtime\post-launch-write.txt"))) "失败处理覆盖了新服务启动后产生的 runtime 事实。"
    Assert-True ((Test-Path -LiteralPath (Join-Path $localStale.Root "opt\legion12-deployment\deployment-blocked.txt"))) "新服务启动后失败没有写 fail-closed 说明。"
    Assert-True (([regex]::Matches($localStale.Commands, 'systemctl start')).Count -eq 1) "新服务启动后失败错误重启了旧版本。"

    $publicStale = Invoke-ServerScenario -Name "public-stale" -PublicCommitOverride $commitA -WriteOnStart
    Assert-True ($publicStale.ExitCode -ne 0) "公网仍返回旧提交时部署被错误判定成功。"
    Assert-True ((Test-Path -LiteralPath (Join-Path $publicStale.Root "opt\legion12-runtime\post-launch-write.txt"))) "公网版本失败后丢失新 runtime 事实。"
    Assert-True ($publicStale.Output.Contains("拒绝自动恢复旧 runtime")) "公网版本失败没有明确进入人工对账边界。"

    $degradedHealth = Invoke-ServerScenario -Name "degraded-health" -HealthStatus "degraded" -WriteOnStart
    Assert-True ($degradedHealth.ExitCode -ne 0) "版本正确但 status 非 ok 时部署被错误判定成功。"
    Assert-True ((Test-Path -LiteralPath (Join-Path $degradedHealth.Root "opt\legion12-runtime\post-launch-write.txt"))) "非 ok 健康响应后的失败处理覆盖了新 runtime 事实。"
    Assert-True ((Test-Path -LiteralPath (Join-Path $degradedHealth.Root "opt\legion12-deployment\deployment-blocked.txt"))) "非 ok 健康响应没有进入 fail-closed 边界。"

    $inconsistentMaintenance = Invoke-ServerScenario -Name "inconsistent-maintenance" `
        -HealthStatus "maintenance" -HealthMaintenance "false" -WriteOnStart
    Assert-True ($inconsistentMaintenance.ExitCode -ne 0) "maintenance=false 与 status=maintenance 不一致时部署被错误判定成功。"

    foreach ($stageKind in @("directory", "symlink")) {
        $stageCollision = Invoke-ServerScenario -Name "external-stage-collision-$stageKind" `
            -ArtifactRoot "/www/legion12" -ExistingStageTarget $stageKind
        Assert-CollisionTargetPreserved $stageCollision $stageCollision.ExistingStagePath `
            $stageCollision.ExistingStageMarker "preserve-stage"
        Assert-True (-not $stageCollision.Commands.Contains("systemctl stop")) `
            "$($stageCollision.Name)：stage 碰撞拒绝后仍停止服务。"
        if ($stageKind -eq "symlink") {
            Assert-True (((Get-Item -LiteralPath $stageCollision.ExistingStagePath).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) `
                "$($stageCollision.Name)：既有 stage 软链被替换。"
        }
        Assert-BaseStatePreserved $stageCollision
        Assert-RootBackupsPreserved $stageCollision
    }

    $releaseCollision = Invoke-ServerScenario -Name "external-release-collision" -ArtifactRoot "/www/legion12" `
        -ExistingReleaseTarget
    $releaseCollisionMarker = Join-Path $releaseCollision.ExistingReleasePath "marker.txt"
    Assert-CollisionTargetPreserved $releaseCollision $releaseCollision.ExistingReleasePath $releaseCollisionMarker "preserve-release"
    Assert-True (-not $releaseCollision.Commands.Contains("systemctl stop")) "既有 release 拒绝后仍停止服务。"
    Assert-BaseStatePreserved $releaseCollision
    Assert-RootBackupsPreserved $releaseCollision

    $cardTargetCollision = Invoke-ServerScenario -Name "external-card-target-symlink" -ArtifactRoot "/www/legion12" `
        -CardAssetsScenario "external-archive" -ExternalCardTargetSymlink
    Assert-CollisionTargetPreserved $cardTargetCollision $cardTargetCollision.ExternalCardTarget `
        $cardTargetCollision.ExternalCardTargetMarker "preserve-card-target"
    Assert-True (((Get-Item -LiteralPath $cardTargetCollision.ExternalCardTarget).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) `
        "既有外置卡图目标软链被替换。"
    Assert-True (-not $cardTargetCollision.Commands.Contains("systemctl stop")) "外置卡图目标软链拒绝后仍停止服务。"
    Assert-BaseStatePreserved $cardTargetCollision
    Assert-RootBackupsPreserved $cardTargetCollision

    foreach ($backupTarget in @("final", "partial", "sha", "sha-partial")) {
        foreach ($targetKind in @("file", "symlink")) {
            $backupCollision = Invoke-ServerScenario -Name "external-backup-$backupTarget-$targetKind" `
                -ArtifactRoot "/www/legion12" -ExistingBackupTarget $backupTarget -ExistingBackupTargetKind $targetKind
            Assert-CollisionTargetPreserved $backupCollision $backupCollision.ExistingTargetPath `
                $backupCollision.ExistingTargetMarker "do-not-overwrite"
            if ($targetKind -eq "symlink") {
                Assert-True (((Get-Item -LiteralPath $backupCollision.ExistingTargetPath).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) `
                    "$($backupCollision.Name)：既有备份目标软链被替换。"
            }
            foreach ($managedPath in @(
                $backupCollision.ExpectedBackup,
                "$($backupCollision.ExpectedBackup).partial",
                "$($backupCollision.ExpectedBackup).sha256",
                "$($backupCollision.ExpectedBackup).sha256.partial"
            )) {
                if ($managedPath -ne $backupCollision.ExistingTargetPath) {
                    Assert-True (-not (Test-Path -LiteralPath $managedPath)) `
                        "$($backupCollision.Name)：碰撞拒绝前创建了非自有备份目标：$managedPath"
                }
            }
            Assert-True ($backupCollision.Commands.Contains("systemctl stop")) `
                "$($backupCollision.Name)：备份碰撞夹具没有到达快照边界。"
            Assert-True ($backupCollision.Output.Contains("上一版本已恢复并通过")) `
                "$($backupCollision.Name)：备份碰撞后没有验证父服务恢复。"
            Assert-BaseStatePreserved $backupCollision
            Assert-RootBackupsPreserved $backupCollision
        }
    }

    $backupFailures = @(
        (Invoke-ServerScenario -Name "external-backup-create-failure" -ArtifactRoot "/www/legion12" -FailBackup),
        (Invoke-ServerScenario -Name "external-backup-validation-failure" -ArtifactRoot "/www/legion12" -FailBackupValidation),
        (Invoke-ServerScenario -Name "external-backup-sha-failure" -ArtifactRoot "/www/legion12" -FailBackupSha),
        (Invoke-ServerScenario -Name "external-backup-size-limit" -ArtifactRoot "/www/legion12" -BackupMaxBytes 32)
    )
    foreach ($backupFailure in $backupFailures) {
        Assert-True ($backupFailure.ExitCode -ne 0) "$($backupFailure.Name)：备份失败夹具意外成功。"
        Assert-True ($backupFailure.Commands.Contains("systemctl stop")) "$($backupFailure.Name)：未到达快照边界。"
        Assert-True ($backupFailure.Output.Contains("上一版本已恢复并通过")) `
            "$($backupFailure.Name)：新服务启动前备份失败没有验证父服务恢复。"
        Assert-NoOwnedBackupResidue $backupFailure
        Assert-BaseStatePreserved $backupFailure
        Assert-RootBackupsPreserved $backupFailure
    }
    Assert-True ($backupFailures[3].Output.Contains("超过 6 GiB 硬上限")) "外置备份超上限没有明确 fail-closed。"

    $proofFailureReasons = [ordered]@{
        "rejected" = "PROOF_REJECTED"
        "timeout" = "EXTERNAL_TIMEOUT"
        "known-reason" = "SNAPSHOT_NOT_LATEST"
        "private-unknown-reason" = "PROOF_REJECTED"
    }
    foreach ($proofFault in $proofFailureReasons.Keys) {
        $proofFailure = Invoke-ServerScenario -Name "stopped-runtime-proof-$proofFault" -ArtifactRoot "/www/legion12" -RuntimeProofFault $proofFault
        Assert-True ($proofFailure.ExitCode -ne 0) "停服数据库证明错误被接受：$proofFault"
        Assert-True ($proofFailure.Commands.Contains("systemctl stop") -and $proofFailure.Commands.Contains("timeout 900 python3 -B")) "证明拒绝没有到达停服备份后边界。"
        Assert-True ($proofFailure.Output.Contains("上一版本已恢复并通过")) "证明失败后原服务未经过身份核验。"
        $expectedReason = $proofFailureReasons[$proofFault]
        Assert-True ($proofFailure.Output.Contains("停服校验拒绝原因：$expectedReason")) `
            "证明失败没有只输出固定原因码：$proofFault / $expectedReason"
        $proofFailureReceipt = Get-FailureReceipt $proofFailure
        Assert-True ($proofFailureReceipt.Contains("failureStage=verify-stopped-runtime-backup")) `
            "证明失败现场没有绑定停服证明阶段：$proofFault"
        Assert-True ($proofFailureReceipt.Contains("runtimeProofFailureCode=$expectedReason")) `
            "证明失败现场原因码错误：$proofFault / $expectedReason"
        Assert-True (-not ($proofFailure.Output + $proofFailureReceipt).Contains("PRIVATE_SENTINEL")) `
            "证明失败输出或现场泄漏了非固定私密错误内容：$proofFault"
        Assert-True (-not (Test-Path -LiteralPath $proofFailure.ExpectedRelease)) "证明失败后仍安装候选版本。"
        Assert-True (([regex]::Matches($proofFailure.Commands, 'systemctl start')).Count -eq 1) "证明失败后服务启动次数错误。"
        Assert-BaseStatePreserved $proofFailure
        Assert-RootBackupsPreserved $proofFailure
        $null = Assert-BackupReceipt $proofFailure
    }

    foreach ($proofFault in @("invalid-json", "wrong-sha", "missing-stage-timings", "missing-empty-wal-transitions", "bad-stage-order", "negative-empty-wal-transitions", "invalid-stage-duration")) {
        $proofFailure = Invoke-ServerScenario -Name "stopped-runtime-proof-contract-$proofFault" `
            -ArtifactRoot "/www/legion12" -RuntimeProofFault $proofFault
        Assert-True ($proofFailure.ExitCode -ne 0) "停服数据库成功合同错误被接受：$proofFault"
        Assert-True ($proofFailure.Commands.Contains("systemctl stop") -and $proofFailure.Commands.Contains("timeout 900 python3 -B")) `
            "成功合同拒绝没有到达停服备份后边界：$proofFault"
        Assert-True ($proofFailure.Output.Contains("上一版本已恢复并通过")) `
            "成功合同拒绝后原服务未经过身份核验：$proofFault"
        $proofFailureReceipt = Get-FailureReceipt $proofFailure
        Assert-True ($proofFailureReceipt.Contains("failureStage=verify-stopped-runtime-backup")) `
            "成功合同拒绝现场没有绑定停服证明阶段：$proofFault"
        Assert-True ($proofFailureReceipt.Contains("runtimeProofFailureCode=PROOF_REJECTED")) `
            "成功合同拒绝没有归一为 PROOF_REJECTED：$proofFault"
        Assert-True (-not ($proofFailure.Output + $proofFailureReceipt).Contains("PRIVATE_SENTINEL")) `
            "成功合同拒绝泄漏了非法阶段内容：$proofFault"
        Assert-True (-not (Test-Path -LiteralPath $proofFailure.ExpectedRelease)) `
            "成功合同拒绝后仍安装候选版本：$proofFault"
        Assert-True (([regex]::Matches($proofFailure.Commands, 'systemctl start')).Count -eq 1) `
            "成功合同拒绝后服务启动次数错误：$proofFault"
        Assert-BaseStatePreserved $proofFailure
        Assert-RootBackupsPreserved $proofFailure
        $null = Assert-BackupReceipt $proofFailure
    }

    $externalPostLaunchFailure = Invoke-ServerScenario -Name "external-post-launch-failure" `
        -ArtifactRoot "/www/legion12" -LocalCommitOverride $commitA -WriteOnStart
    Assert-True ($externalPostLaunchFailure.ExitCode -ne 0) "外置发布后身份错误被判定成功。"
    Assert-True (Test-Path -LiteralPath (Join-Path $externalPostLaunchFailure.Root "opt\legion12-runtime\post-launch-write.txt") -PathType Leaf) `
        "外置发布后失败丢失新服务写入的 runtime 事实。"
    Assert-True ((Get-Content -LiteralPath (Join-Path $externalPostLaunchFailure.Root "opt\legion12-runtime\authoritative-before.txt") -Raw) -eq "preserve") `
        "外置发布后失败覆盖了原 runtime 事实。"
    Assert-True ((Get-Content -LiteralPath (Join-Path $externalPostLaunchFailure.Root "opt\legion12-test\.deployment-commit") -Raw).Trim() -eq $commitB) `
        "外置发布后失败错误切回旧程序并可能触发 runtime 恢复。"
    Assert-True (([regex]::Matches($externalPostLaunchFailure.Commands, 'systemctl start')).Count -eq 1) `
        "外置发布后失败错误重启了旧服务。"
    Assert-True ($externalPostLaunchFailure.Output.Contains("拒绝自动恢复旧 runtime")) `
        "外置发布后失败没有进入禁止自动恢复边界。"
    $postLaunchBackupSha = Assert-BackupReceipt $externalPostLaunchFailure
    $postLaunchFailureRecord = Get-ChildItem -LiteralPath (Join-Path $externalPostLaunchFailure.Root "opt\legion12-deployment\failures") `
        -Filter "deploy-*.txt" | Select-Object -First 1
    Assert-True ($null -ne $postLaunchFailureRecord) "外置发布后失败没有保存失败现场。"
    $postLaunchFailureText = Get-Content -LiteralPath $postLaunchFailureRecord.FullName -Raw
    Assert-True ($postLaunchFailureText.Contains("runtimeBackup=$(ConvertTo-MsysPath $externalPostLaunchFailure.ExpectedBackup)")) `
        "外置发布后失败现场没有指向最终备份。"
    Assert-True ($postLaunchFailureText.Contains("runtimeBackupSha256=$postLaunchBackupSha")) `
        "外置发布后失败现场 SHA256 与最终备份不一致。"
    Assert-True (@(Get-ChildItem -LiteralPath (Join-Path $externalPostLaunchFailure.Root "opt") `
        -Directory -Filter "legion12-runtime-restore-*").Count -eq 0) "外置发布后失败仍创建了 runtime 恢复目录。"
    Assert-RootBackupsPreserved $externalPostLaunchFailure

    $preLaunchFailure = Invoke-ServerScenario -Name "prelaunch-recovery" -FailBackup
    Assert-True ($preLaunchFailure.ExitCode -ne 0) "备份失败夹具意外成功。"
    Assert-True ($preLaunchFailure.Output.Contains("上一版本已恢复并通过本机、公网提交身份及 WebSocket 核验")) "新服务启动前失败没有验证旧版本恢复。"
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $preLaunchFailure.Root "opt\legion12-deployment\deployment-blocked.txt"))) "已验证的启动前恢复被错误标记为阻断。"

    $unverifiedRecovery = Invoke-ServerScenario -Name "unverified-recovery" -FailBackup -PublicCommitOverride $commitB
    Assert-True ($unverifiedRecovery.ExitCode -ne 0) "旧版本公网身份错误时恢复被错误判定成功。"
    Assert-True ((Test-Path -LiteralPath (Join-Path $unverifiedRecovery.Root "opt\legion12-deployment\deployment-blocked.txt"))) "无法核验的旧版本恢复没有保持停服并记录。"
    Assert-True (-not $unverifiedRecovery.Output.Contains("上一版本已恢复并通过")) "仅凭 systemctl start 误报了回滚成功。"
    Assert-True (([regex]::Matches($unverifiedRecovery.Commands, 'systemctl stop')).Count -ge 2) "旧版本身份无法核验后没有再次停服。"

    $unverifiedLocalRecovery = Invoke-ServerScenario -Name "unverified-local-recovery" -FailBackup -LocalCommitOverride $commitB
    Assert-True ($unverifiedLocalRecovery.ExitCode -ne 0) "旧版本本机身份错误时恢复被错误判定成功。"
    Assert-True ((Test-Path -LiteralPath (Join-Path $unverifiedLocalRecovery.Root "opt\legion12-deployment\deployment-blocked.txt"))) "本机身份错误被公网成功响应掩盖。"
    Assert-True (-not $unverifiedLocalRecovery.Output.Contains("上一版本已恢复并通过")) "本机身份失败后仍误报回滚成功。"

    # ---- 正式部署包装入口：取令牌失败必须在调用任何外部命令前停止 ----
    $productionWrapper = Join-Path $repoRoot 'ops\windows\deploy-l12-production.ps1'
    Assert-True (Test-Path -LiteralPath $productionWrapper -PathType Leaf) '正式部署包装入口 deploy-l12-production.ps1 缺失。'
    $wrapperText = Get-Content -LiteralPath $productionWrapper -Raw -Encoding utf8
    Assert-True ($wrapperText.Contains('-DeploymentControlSessionToken') -and $wrapperText.Contains('ConvertTo-SecureString') -and $wrapperText.Contains('deploy-l12.ps1')) '正式部署包装入口没有把令牌以 SecureString 交给 deploy-l12.ps1。'
    $wrapperRoot = Join-Path $fixtureRoot 'production-wrapper'
    New-Item -ItemType Directory -Path (Join-Path $wrapperRoot 'bin') -Force | Out-Null
    $wrapperSshMarker = Join-Path $wrapperRoot 'ssh-calls.txt'
    Write-Utf8NoBom (Join-Path $wrapperRoot 'bin\ssh.cmd') ("@echo off" + [Environment]::NewLine + '>>"' + $wrapperSshMarker + '" echo ssh-called' + [Environment]::NewLine + 'exit /b 1' + [Environment]::NewLine)
    $previousWrapperPath = $env:PATH
    $previousWrapperUser = $env:L12_DEPLOY_ADMIN_USERNAME
    $previousWrapperPassword = $env:L12_DEPLOY_ADMIN_PASSWORD
    try {
        $env:PATH = (Join-Path $wrapperRoot 'bin') + ';' + $previousWrapperPath
        $env:L12_DEPLOY_ADMIN_USERNAME = ''
        $env:L12_DEPLOY_ADMIN_PASSWORD = ''
        $missingCredential = Invoke-NativeCapture -Executable 'pwsh' -Arguments @('-NoProfile','-File',$productionWrapper,'-ArtifactManifest',(Join-Path $wrapperRoot 'absent-manifest.json'),'-CredentialFile',(Join-Path $wrapperRoot 'absent-credentials.json'))
        Assert-True ($missingCredential.ExitCode -ne 0) '包装入口缺少凭据时仍然成功退出。'
        Assert-True ($missingCredential.Output.Contains('deploy_credentials_missing')) '包装入口缺少凭据时没有给出明确失败原因。'
        Assert-True (-not (Test-Path -LiteralPath $wrapperSshMarker)) '包装入口缺少凭据时仍然调用了外部命令。'
        $badTokenFile = Join-Path $wrapperRoot 'bad-token.json'
        Write-Utf8NoBom $badTokenFile '{"token":"not-a-64-hex-token"}'
        $badToken = Invoke-NativeCapture -Executable 'pwsh' -Arguments @('-NoProfile','-File',$productionWrapper,'-ArtifactManifest',(Join-Path $wrapperRoot 'absent-manifest.json'),'-CredentialFile',$badTokenFile)
        Assert-True ($badToken.ExitCode -ne 0) '包装入口在令牌格式错误时仍然成功退出。'
        Assert-True ($badToken.Output.Contains('deploy_control_token_invalid')) '包装入口在令牌格式错误时没有给出明确失败原因。'
        Assert-True (-not $badToken.Output.Contains('not-a-64-hex-token')) '包装入口回显了令牌内容。'
        Assert-True (-not (Test-Path -LiteralPath $wrapperSshMarker)) '包装入口在令牌格式错误时仍然调用了外部命令。'
    }
    finally {
        $env:PATH = $previousWrapperPath
        $env:L12_DEPLOY_ADMIN_USERNAME = $previousWrapperUser
        $env:L12_DEPLOY_ADMIN_PASSWORD = $previousWrapperPassword
    }
    Write-Host "[L12 deploy behavior] $serverScenarioCount isolated server scenarios passed: default/external paths, mount and capacity gates, atomic backup ownership, exact identity, and fail-closed recovery."
    $suitePassed = $true
}
finally {
    if ($suitePassed -and (Test-Path -LiteralPath $fixtureRoot)) {
        $resolvedFixture = [IO.Path]::GetFullPath((Resolve-Path -LiteralPath $fixtureRoot).Path)
        if (-not $resolvedFixture.StartsWith($fixtureBasePath, [StringComparison]::OrdinalIgnoreCase) -or
            -not (Split-Path $resolvedFixture -Leaf).StartsWith("l12-deploy-behavior-", [StringComparison]::Ordinal)) {
            throw "拒绝清理受管临时目录以外的发布夹具：$resolvedFixture"
        }
        Remove-Item -LiteralPath $resolvedFixture -Recurse -Force
    }
    elseif (Test-Path -LiteralPath $fixtureRoot) { Write-Host "[L12 deploy behavior] Failed synthetic evidence retained: $fixtureRoot" }
}
