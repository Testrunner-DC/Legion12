[CmdletBinding()]
param([string]$PythonPath='', [switch]$Portable)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$repo=[IO.Path]::GetFullPath("$PSScriptRoot/..")
if (!$PythonPath) { $PythonPath=if ([IO.Path]::DirectorySeparatorChar -eq '\') {'python'} else {'python3'} }
foreach ($path in @("$PSScriptRoot/Invoke-L12NativeCopies.ps1","$PSScriptRoot/lib/l12-native-copies.ps1",$PSCommandPath)) {
    $tokens=$null;$errors=$null
    $null=[Management.Automation.Language.Parser]::ParseFile($path,[ref]$tokens,[ref]$errors)
    if ($errors.Count) { throw ($errors|Out-String) }
}
& $PythonPath -B "$PSScriptRoot/test-l12-native-policy.py"
if ($LASTEXITCODE) { throw 'Native portable policy checks failed' }
$mapped=(& "$PSScriptRoot/verify-l12-change.ps1" -Level Focused -DryRun -ChangedPaths @('scripts/lib/l12-native-copies.py') 6>&1 | Out-String)
if ($mapped -notmatch 'STORE-02H native copy policy' -or $mapped -match 'dotnet test') { throw 'Native change mapping failed' }
if ($Portable -or [IO.Path]::DirectorySeparatorChar -ne '\') {
    Write-Host 'STORE-02H: portable AST/policy only; Windows handle fixtures intentionally not run on this host.'
    return
}
. "$repo/ops/windows/L12GeneratedStorage.ps1"
. "$repo/ops/windows/Initialize-L12BuildEnvironment.ps1"
$cache=Assert-L12GeneratedPath 'D:/GPT/Legion12/cache/primary/native-copies-fixtures'
$evidence=Assert-L12GeneratedPath ("D:/GPT/Legion12/artifacts/store02h-native-1228/test-{0:N}" -f [guid]::NewGuid())
$null=New-Item -ItemType Directory -Path $cache,$evidence -Force
. "$PSScriptRoot/lib/l12-package-retirement.ps1"
. "$PSScriptRoot/lib/l12-native-copies.ps1"
# Controller tests isolate fixed discovery/protection functions; no real policy,
# build index, native output, server or package archive is touched.
$controllerRoot=Join-Path $cache ("native-fixture-{0:N}" -f [guid]::NewGuid())
$null=New-Item -ItemType Directory -Path $controllerRoot
$receipt=Join-Path $controllerRoot 'receipt.json'
$value=@{schema=1;status='success';exitCode=0;startedAtUtc='2026-01-01T00:00:00Z';completedAtUtc='2026-01-01T00:01:00Z';counters=@{total=2;passed=2;executed=2;failed=0;skipped=0}}
Write-L12NativeJson $receipt $value
$sha=(Get-FileHash -LiteralPath $receipt).Hash
$null=Get-L12NativeReceipt $receipt $sha
$value.status='failed';$value.counters.failed=1
$failed=Join-Path $controllerRoot 'failed.json';Write-L12NativeJson $failed $value
$rejected=$false
try { $null=Get-L12NativeReceipt $failed ((Get-FileHash -LiteralPath $failed).Hash) } catch { $rejected=$true }
if (!$rejected) { throw 'Failure receipt accepted' }
$badHash=$false
try { $null=Get-L12NativeReceipt $receipt ('0'*64) } catch { $badHash=$true }
if (!$badHash) { throw 'Changed receipt accepted' }
# New owner evidence is discovered on every protection calculation, even when
# no new success index was registered. All fixture files are receipt metadata.
function New-NativeFailureRow([string]$Name,[string]$Evidence) {
    $owner=Join-Path $controllerRoot $Name
    $null=New-Item -ItemType Directory -Path $owner -Force
    return @{bin=(Join-Path $owner 'build/bin');owner=$owner;validBuild=$true;reviewedNoKnownFailures=$true;evidencePaths=@($Evidence)}
}
function Write-NativeFailureReceipt([string]$Root,[string]$Name,$Value) {
    $run=Join-Path $Root $Name
    $null=New-Item -ItemType Directory -Path $run -Force
    $path=Join-Path $run 'receipt.json';Write-L12NativeJson $path $Value
    return $path
}
$good=@{schema=1;status='success';exitCode=0;counters=@{total=1;passed=1;executed=1;failed=0;skipped=0}}
$knownRoot=Join-Path $controllerRoot 'registered-evidence'
$known=Write-NativeFailureReceipt $knownRoot 'test-old' $good
$ownerA=New-NativeFailureRow 'owner-a' $known
if ((Get-L12NativeFailureProtection @($ownerA)).Count) { throw 'Successful legacy fixture blocked' }
$bad=@{schema=1;status='failed';exitCode=1;independentBuild=(Split-Path $ownerA.bin -Parent);counters=@{total=1;passed=0;executed=1;failed=1;skipped=0}}
$null=Write-NativeFailureReceipt $knownRoot 'test-new-after-registration' $bad
$failures=Get-L12NativeFailureProtection @($ownerA)
if (!$failures.ContainsKey($ownerA.bin)) { throw 'New unindexed failure did not override old success/review' }
$legacyOwner=Join-Path $controllerRoot 'legacy-no-success'
$null=New-Item -ItemType Directory -Path $legacyOwner
$legacyRow=@{bin=(Join-Path $legacyOwner 'build/bin');owner=$legacyOwner;validBuild=$false;reviewedNoKnownFailures=$true;evidencePaths=@()}
$null=Write-NativeFailureReceipt (Join-Path $legacyOwner 'test-evidence') 'test-started' @{schema=1;status='started';exitCode=$null;counters=$null}
$failures=Get-L12NativeFailureProtection @($legacyRow)
if (!$failures.ContainsKey($legacyRow.bin) -or $failures[$legacyRow.bin] -cne 'unbound-failed-or-started-receipt') { throw 'Unbound started receipt did not protect native-only legacy owner' }
$sharedRoot=Join-Path $controllerRoot 'shared-evidence'
$shared=Write-NativeFailureReceipt $sharedRoot 'test-old' $good
$left=New-NativeFailureRow 'left-owner' $shared
$right=New-NativeFailureRow 'right-owner' $shared
$other=@{schema=1;status='failed';exitCode=1;independentBuild=(Split-Path $right.bin -Parent);counters=@{total=1;passed=0;executed=1;failed=1;skipped=0}}
$null=Write-NativeFailureReceipt $sharedRoot 'test-right-failure' $other
$failures=Get-L12NativeFailureProtection @($left,$right)
if ($failures.ContainsKey($left.bin) -or !$failures.ContainsKey($right.bin)) { throw 'Bound other-owner failure protection leaked across owners' }
Write-L12NativeJson (Join-Path $evidence 'failure-discovery-tests.json') @{passed=3;cases=@('new-failure-after-registration','unbound-started-native-only-owner','other-owner-not-affected')}
# Exercise the latest-two/worktree/baseline decision using fake metadata only.
function Get-L12PackageIndex { param($Root) return @() }
function Get-L12RetentionProtection { param($Root,$Rows,$Required,$Pending) return ,[Collections.Generic.HashSet[string]]::new([string[]]($Required+$Pending)) }
function Get-L12NativeCandidates {
    return @{blocked=@{};rows=@(
        @{bin=$controllerRoot;validBuild=$true;utc=[DateTime]::UtcNow},
        @{bin=$cache;validBuild=$true;utc=[DateTime]::UtcNow.AddHours(-1)},
        @{bin=$evidence;validBuild=$true;utc=[DateTime]::UtcNow.AddDays(-2)},
        @{bin=$repo;validBuild=$false;utc=[DateTime]::UtcNow.AddHours(1)})}
}
$head=(git -C $repo rev-parse HEAD).Trim()
$pins=Get-L12NativeProtection $repo @(('1'*40),('2'*40),('3'*40)) @(('4'*40))
if (!$pins.pins.Contains($head) -or !$pins.pins.Contains('4'*40) -or !$pins.recent.Contains($cache) -or $pins.recent.Contains($evidence) -or $pins.recent.Contains($repo)) { throw 'Recent/worktree protection failed' }
Write-L12NativeJson (Join-Path $evidence 'controller-tests.json') @{passed=4;cases=@('valid-receipt','failed-receipt','changed-receipt','latest-two-and-worktree-protection')}
Assert-L12NativeRestoreCapacity 1KB 1GB
$capacityRejected=$false
try { Assert-L12NativeRestoreCapacity 1GB 1GB } catch { $capacityRejected=$true }
if (!$capacityRejected) { throw 'Restore capacity guard failed' }
Write-L12NativeJson (Join-Path $evidence 'capacity-tests.json') @{passed=2;cases=@('enough-with-margin','insufficient-margin')}
$selected=@(Select-L12NativeGroups @(@{bin=$cache;bytes=1},@{bin=$evidence;bytes=2}) @($cache))
if ($selected.Count -ne 1 -or $selected[0].Name -ine $cache) { throw 'Restore subset selector failed' }
$unknownRejected=$false
try { $null=Select-L12NativeGroups @(@{bin=$cache}) @($controllerRoot) } catch { $unknownRejected=$true }
if (!$unknownRejected) { throw 'Unknown restore subset accepted' }
Write-L12NativeJson (Join-Path $evidence 'subset-tests.json') @{passed=2;cases=@('explicit-bin-subset','unknown-bin-rejected')}
# Final controller defenses: explicit owner ancestry, insufficient known builds,
# and Python launchers at the first cache-owner root (not just build/).
$boundBin=Join-Path $controllerRoot 'child/bin'
Assert-L12NativeOwnerBinding $boundBin $controllerRoot
$peerRejected=$false
try { Assert-L12NativeOwnerBinding $boundBin $ownerA.owner } catch { $peerRejected=$true }
if (!$peerRejected) { throw 'Unrelated legacy sourceOwner accepted' }
$outsideRejected=$false
try { Assert-L12NativeOwnerBinding $boundBin $evidence } catch { $outsideRejected=$true }
if (!$outsideRejected) { throw 'Outside-cache legacy sourceOwner accepted' }
$candidateFunction=(Get-Command Get-L12NativeCandidates).ScriptBlock
function Get-L12NativeCandidates { return @{blocked=@{};rows=@(@{bin=$controllerRoot;validBuild=$true;utc=[DateTime]::UtcNow})} }
$recentRejected=$false
try { $null=Get-L12NativeProtection $repo @(('1'*40),('2'*40),('3'*40)) @() } catch { $recentRejected=$true }
Set-Item Function:Get-L12NativeCandidates -Value $candidateFunction
if (!$recentRejected) { throw 'Insufficient latest-two evidence accepted' }
$script:nativeFixtureProcesses=@([pscustomobject]@{ProcessId=($PID+100000);Name='pythonw.exe';CommandLine="pythonw $(Get-L12NativeOwnerRoot $boundBin)\probe.py"})
function Get-CimInstance { [CmdletBinding()]param([string]$ClassName) return $script:nativeFixtureProcesses }
$pythonRejected=$false
try { Assert-L12NativeIdle $boundBin (Split-Path $boundBin -Parent) } catch { $pythonRejected=$true }
if (!$pythonRejected) { throw 'Python owner-root launcher not protected' }
$script:nativeFixtureProcesses=@([pscustomobject]@{ProcessId=($PID+100000);Name='python.exe';CommandLine='python D:\GPT\Legion12\cache\primary\other-owner\probe.py'})
Assert-L12NativeIdle $boundBin (Split-Path $boundBin -Parent)
Remove-Item Function:Get-CimInstance
Write-L12NativeJson (Join-Path $evidence 'controller-owner-tests.json') @{passed=6;cases=@('owner-ancestor','peer-owner-rejected','outside-cache-owner-rejected','fewer-than-two-builds','python-owner-root','unrelated-python-owner')}
& $PythonPath -B "$PSScriptRoot/test-l12-native-copies.py" --worker "$PSScriptRoot/lib/l12-native-copies.py" --root $cache --evidence $evidence
if ($LASTEXITCODE) { throw 'Native copy fixtures failed' }
@{state='passed';evidence=$evidence}
