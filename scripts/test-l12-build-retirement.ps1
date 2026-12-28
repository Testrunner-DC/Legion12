[CmdletBinding()]
param([string]$FixtureParent='D:\GPT\Legion12\cache\primary\store02b')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/../ops/windows/L12GeneratedStorage.ps1"
. "$PSScriptRoot/lib/l12-build-retirement.ps1"
$base = [IO.Path]::GetFullPath($FixtureParent)
$fixture = Join-Path $base ('build-fixture-'+[guid]::NewGuid().ToString('N'))
$null = Assert-L12GeneratedPath $fixture
$index = Get-L12BuildIndex $fixture
$cache = Join-Path $fixture 'cache/primary/batch'
function Assert-Case([bool]$ok,[string]$reason) { if (!$ok) { throw $reason } }
$sdk=(Get-Command dotnet.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
Assert-Case ((Test-L12DotnetHost $sdk) -and (Test-L12DotnetHost $sdk.Replace('\','/')) -and
    !(Test-L12DotnetHost (Join-Path $base 'other/dotnet.exe')) -and !(Test-L12DotnetHost './dotnet.exe')) 'resolved SDK path'
function New-FixtureBuild([string]$name,[int]$age) {
    $path = Join-Path $cache $name
    $started = Initialize-L12BuildTracking $fixture $path
    Assert-Case ($started -eq $path) 'new build not tracked'
    $timestamp = [datetimeoffset]::UtcNow.AddDays(-$age)
    $runId = 'test-'+[guid]::NewGuid().ToString('N')
    $proof = Join-Path $fixture "artifacts/evidence/$runId"
    $null = New-Item -ItemType Directory -Path "$path/bin","$path/obj",$proof
    $dll = Join-Path $path 'bin/TwelveLegions.Tests.dll'
    Set-Content -LiteralPath $dll -Value 'synthetic'
    Set-Content -LiteralPath "$path/obj/TwelveLegions.Tests.csproj.FileListAbsolute.txt" -Value $dll
    [IO.File]::SetLastWriteTimeUtc($dll,$timestamp.UtcDateTime)
    if ($name -like 'native-*') {
        $nativePath=Join-Path $path 'bin/runtimes/linux-x64/native'
        $null=New-Item -ItemType Directory -Path $nativePath
        $copy=Join-Path $nativePath 'libSkiaSharp.so'
        Set-Content -LiteralPath $copy 'synthetic copy'
        Add-Content -LiteralPath "$path/obj/TwelveLegions.Tests.csproj.FileListAbsolute.txt" $copy
        [IO.File]::SetLastWriteTimeUtc($copy,$timestamp.UtcDateTime)
        foreach ($directory in Get-ChildItem -LiteralPath "$path/bin" -Directory -Recurse) {
            [IO.Directory]::SetLastWriteTimeUtc($directory.FullName,$timestamp.UtcDateTime)
        }
    }
    if ($name -in 'clean','cardchanged') {
        $cardCopies = Join-Path $path 'bin/TwelveLegions.Tests/release/TwelveLegions/Data'
        $null = New-Item -ItemType Directory -Path $cardCopies
        $manifest = "$path/obj/TwelveLegions.Tests.csproj.FileListAbsolute.txt"
        foreach ($file in 'cards.s3.json','cards.ex02.json') {
            $copy = Join-Path $cardCopies $file
            Set-Content -LiteralPath $copy -Value '{}'
            [IO.File]::SetLastWriteTimeUtc($copy,$timestamp.UtcDateTime)
            if ($name -eq 'clean') {
                $reason = ''
                try { $null = Get-L12BuildSnapshot $fixture $path } catch { $reason = $_.Exception.Message }
                Assert-Case ($reason -eq 'unknown-file') 'unlisted card copy must block registration'
            }
            Add-Content -LiteralPath $manifest -Value $copy
        }
        if ($name -eq 'clean') {
            $misplaced = Join-Path $path 'bin/cards.s3.json'
            Set-Content -LiteralPath $misplaced -Value '{}'
            Add-Content -LiteralPath $manifest -Value $misplaced
            $reason = ''
            try { $null = Get-L12BuildSnapshot $fixture $path } catch { $reason = $_.Exception.Message }
            Assert-Case ($reason -eq 'unknown-file') 'misplaced card copy must block registration'
            Remove-Item -LiteralPath $misplaced
            # Only the rules suite links these same files directly into Data.
            foreach ($suite in 'TwelveLegions.Platform.Tests','TwelveLegions.Tests') {
                $linked = Join-Path $path "bin/$suite/release/Data"
                $null = New-Item -ItemType Directory -Path $linked
                foreach ($file in 'cards.s3.json','cards.ex02.json') {
                    $copy = Join-Path $linked $file
                    Set-Content -LiteralPath $copy -Value '{}'
                    [IO.File]::SetLastWriteTimeUtc($copy,$timestamp.UtcDateTime)
                    $reason = ''
                    try { $null = Get-L12BuildSnapshot $fixture $path } catch { $reason = $_.Exception.Message }
                    Assert-Case ($reason -eq 'unknown-file') 'unlisted linked copy must block registration'
                    Add-Content -LiteralPath $manifest -Value $copy
                    if ($suite -eq 'TwelveLegions.Platform.Tests') {
                        $reason = ''
                        try { $null = Get-L12BuildSnapshot $fixture $path } catch { $reason = $_.Exception.Message }
                        Assert-Case ($reason -eq 'unknown-file') 'wrong linked suite must block registration'
                        Remove-Item -LiteralPath $copy
                    }
                }
            }
        }
        foreach ($directory in Get-ChildItem -LiteralPath "$path/bin" -Directory -Recurse) {
            [IO.Directory]::SetLastWriteTimeUtc($directory.FullName,$timestamp.UtcDateTime)
        }
    }
    $receipt = Join-Path $proof 'receipt.json'
    [ordered]@{
        schema=1;runId=$runId;independentBuild=$path;startedAtUtc=$timestamp.AddHours(-1);completedAtUtc=$timestamp
        status='success';exitCode=0;counters=@{total=1;passed=1;executed=1;failed=0;skipped=0}
    } | ConvertTo-Json | Set-Content -LiteralPath $receipt
    Register-L12SuccessfulBuild -Root $fixture -ArtifactsPath $path -ReceiptPath $receipt
    [IO.File]::SetLastWriteTimeUtc("$index/$runId.json",$timestamp.UtcDateTime)
    $receipt
}
function Get-CimInstance { [pscustomobject]@{ProcessId=-1;Name=$script:processName;CommandLine='fixture'} }
$script:available=10GB
function Get-L12BuildFreeBytes {
    if ($script:available -eq 'unknown') { throw 'unreadable' }
    if ($script:available -eq 'recover') { $script:available=10GB; return 9GB }
    $script:available
}
$script:processName='dotnet.exe'
foreach ($case in 'clean','cardchanged','tainted','guarded','linked','marked','changed','reused','locked','unknown') {
    $proof = New-FixtureBuild $case 16
    if ($case -eq 'clean') {
        # NTFS can return an older directory timestamp during enumeration.
        # Model this without changing any content or the recorded manifest.
        & {
            $buildPath = Join-Path $cache 'clean'
            $folder = Join-Path $buildPath 'bin/TwelveLegions.Tests'
            $original = [IO.Directory]::GetLastWriteTimeUtc($folder)
            $initial = Get-L12BuildSnapshot $fixture $buildPath
            try {
                [IO.Directory]::SetLastWriteTimeUtc($folder,$original.AddSeconds(2))
                $changedStamp = Get-L12BuildSnapshot $fixture $buildPath
                Assert-Case ($changedStamp.digest -cne $initial.digest) 'directory change must remain detectable'
                $stale = Get-Item -LiteralPath $folder
                $stale.Refresh()
            } finally {
                [IO.Directory]::SetLastWriteTimeUtc($folder,$original)
            }
            Assert-Case ($stale.LastWriteTimeUtc -ne $original) 'expected stale directory metadata'
            $enumerate = (Get-Command Get-L12PlainTestTree).ScriptBlock
            function Get-L12PlainTestTree([string]$Path) {
                foreach ($child in & $enumerate $Path) {
                    if ($child.FullName -eq $folder) { $stale } else { $child }
                }
            }
            $actual = Get-L12BuildSnapshot $fixture $buildPath
            Assert-Case ($actual.digest -ceq $initial.digest) 'stale directory metadata changed digest'
        }
    }
    if ($case -eq 'cardchanged') {
        $copy = "$cache/cardchanged/bin/TwelveLegions.Tests/release/TwelveLegions/Data/cards.s3.json"
        $originalTime = [IO.File]::GetLastWriteTimeUtc($copy)
        Set-Content -LiteralPath $copy -Value '[]'
        [IO.File]::SetLastWriteTimeUtc($copy,$originalTime)
    }
    if ($case -eq 'tainted') { (Get-Content $proof -Raw).Replace('success','retained') | Set-Content $proof }
}
$null = New-FixtureBuild 'older' 12
$null = New-FixtureBuild 'latest' 10
$null = New-Item -ItemType File -Path "$cache/marked/PINNED","$cache/guarded/.keep","$cache/unknown/bin/unknown.db"
$null = Initialize-L12BuildTracking $fixture "$cache/reused"
$changed = "$cache/changed/bin/TwelveLegions.Tests.dll"
$mtime = [IO.File]::GetLastWriteTimeUtc($changed)
Set-Content $changed 'alteration'
[IO.File]::SetLastWriteTimeUtc($changed,$mtime)
$outside = New-Item -ItemType Directory -Path "$fixture/outside"
Set-Content "$fixture/outside/keep.txt" 'safe'
$link = New-Item -ItemType Junction -Path "$cache/linked/bin/redirect" -Target $outside.FullName
$lock = [IO.File]::Open("$cache/locked/bin/TwelveLegions.Tests.dll",'Open','Read','None')
try {
    $blocked = @(Invoke-L12BuildRetirement -Root $fixture -Apply)
    Assert-Case ($blocked.Count -eq 12 -and 'retired' -notin $blocked.status) 'busy protection'
    $script:processName='idle.exe'
    $preview = @(Invoke-L12BuildRetirement -Root $fixture)
    Assert-Case (@($preview | Where-Object status -eq 'eligible').Count -eq 1 -and
        (Test-Path "$cache/clean/bin")) 'read-only inventory or recent pair'
    $held = @($preview | Where-Object reason -eq 'reused')
    Assert-Case ($held.Count -eq 1 -and $held[0].status -eq 'protected' -and
        $held[0].bytes -eq 0 -and (Test-Path "$($held[0].path).reused")) 'reused marker must not count as reclaimable'
    $removed = @(Invoke-L12BuildRetirement -Root $fixture -Apply | Where-Object status -eq 'retired')
    Assert-Case ($removed.Count -eq 1 -and !(Test-Path "$cache/clean/bin") -and
        (Test-Path "$cache/clean/obj") -and (Test-Path "$fixture/outside/keep.txt")) 'incorrect scope'
    $missingReceipt = New-FixtureBuild 'missing-bin' 16
    Rename-Item -LiteralPath "$cache/missing-bin/bin" -NewName 'missing-output'
    $missing = @(Invoke-L12BuildRetirement -Root $fixture | Where-Object reason -eq 'missing-bin')
    Assert-Case ($missing.Count -eq 1 -and $missing[0].status -eq 'protected' -and $missing[0].bytes -eq 0 -and
        (Get-Content -LiteralPath $missing[0].path -Raw | ConvertFrom-Json).receipt -eq $missingReceipt) 'missing output must stay protected'
    $null = New-FixtureBuild 'oldest-fresh' 2
    $null = New-FixtureBuild 'newer-fresh' 1
    $null = New-FixtureBuild 'newest-fresh' 0
    $second = @(Invoke-L12BuildRetirement -Root $fixture -Apply | Where-Object status -eq 'retired')
    Assert-Case ($second.Count -eq 2 -and (Test-Path "$cache/oldest-fresh/bin")) 'minimum age or retirement count'
    Assert-Case (@(Invoke-L12BuildRetirement -Root $fixture -Apply | Where-Object status -eq 'retired').Count -eq 0) 'repeat retirement'
    foreach ($size in @(-1L, 'unknown', '0')) {
        $script:available=$size
        Assert-Case ((Get-L12BuildRetentionHours) -eq 168) 'normal or uncertain capacity'
    }
    foreach ($size in @(10GB, (10GB + 1))) {
        $script:available=$size
        Assert-Case ((Get-L12BuildRetentionHours) -eq 72) 'normal capacity three days'
    }
    $script:available=10GB - 1
    $low=@(Invoke-L12BuildRetirement -Root $fixture | Where-Object status -eq 'eligible')
    Assert-Case ($low.Count -eq 1 -and $low[0].path -eq (Join-Path $cache 'oldest-fresh/bin') -and
        $low[0].retentionHours -eq 24) 'low-space preview and latest two'
    $script:available='recover'
    Assert-Case (@(Invoke-L12BuildRetirement -Root $fixture -Apply | Where-Object status -eq 'retired').Count -eq 0) 'capacity recovered before removal'
    $script:available=0L
    $null=New-FixtureBuild 'under-a-day' 0
    $null=New-FixtureBuild 'hot-one' 0
    $null=New-FixtureBuild 'hot-two' 0
    $low=@(Invoke-L12BuildRetirement -Root $fixture -Apply | Where-Object status -eq 'retired')
    Assert-Case ($low.Count -eq 2 -and $low[0].path -eq (Join-Path $cache 'oldest-fresh/bin') -and
        (Test-Path "$cache/under-a-day/bin") -and (Test-Path "$cache/oldest-fresh/obj")) 'low-space oldest-first scope'
    Assert-Case (@(Invoke-L12BuildRetirement -Root $fixture | Where-Object status -eq 'eligible').Count -eq 0) 'repeat after low space'
    Write-Host '[STORE-02F] Low space, capacity recovery, hot builds, newest two, oldest-first and repeat passed.'
} finally {
    $lock.Dispose()
    if ($link.FullName -eq (Join-Path $cache 'linked/bin/redirect') -and $link.LinkType -eq 'Junction') { $link.Delete() }
}

# A complete, receipt-bound native retirement is reconstructible. Missing
# receipt, altered sibling, altered log and new content must remain protected.
$script:available=20GB
$runFolder=Join-Path $fixture ("artifacts/local-retirement/native-copies/runs/"+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory $runFolder
foreach ($case in 'native-ok','native-nolog','native-edited','native-extra','native-incomplete') {
    $receipt=New-FixtureBuild $case 4
    $bin=Join-Path $cache "$case/bin"
    $copy=Join-Path $bin 'runtimes/linux-x64/native/libSkiaSharp.so'
    $sha=(Get-FileHash -LiteralPath $copy).Hash
    $len=(Get-Item -LiteralPath $copy).Length
    $token='1'*64
    $resultLog=Join-Path $runFolder ([guid]::NewGuid().ToString('N')+'.files.jsonl')
    $escaped=$false
    try { $null=New-L12NativeBuildProof $fixture $receipt $bin @(@{target=$receipt;bytes=$len;sha256=$sha}) }
    catch { $escaped=$_.Exception.Message -eq 'native-copy-scope' }
    Assert-Case $escaped 'native proof must not open arbitrary indexed paths'
    $bridge=New-L12NativeBuildProof $fixture $receipt $bin @(@{target=$copy;bytes=$len;sha256=$sha})
    Assert-Case ($null -ne $bridge) 'missing preimage'
    Remove-Item -LiteralPath $copy
    $nativeParent=Split-Path $copy -Parent
    [IO.Directory]::SetLastWriteTimeUtc($nativeParent,[DateTime]::UtcNow.AddDays(-4).AddMinutes(5))
    @(@{event='session';bin=$bin;index=$token;apply=$true},
      @{event='intent';target=$copy;bytes=$len;sha256=$sha},
      @{event='removed';target=$copy;bytes=$len},
      @{event='complete';removed=1;restored=0})|ForEach-Object {$_|ConvertTo-Json -Compress}|Set-Content -LiteralPath $resultLog
    if ($case -ne 'native-incomplete') {
        Save-L12NativeBuildProof $fixture $bridge @{status='complete';bin=$bin;removed=1;restored=0;log=$resultLog} $token
    }
    if ($case -eq 'native-nolog') { Add-Content -LiteralPath $resultLog 'altered' }
    if ($case -eq 'native-edited') { Set-Content -LiteralPath "$bin/TwelveLegions.Tests.dll" 'changed' }
    if ($case -eq 'native-extra') { Set-Content -LiteralPath "$bin/extra.dll" 'unknown' }
}
$nativePreview=@(Invoke-L12BuildRetirement -Root $fixture|Where-Object {$_.path -like '*\native-*\bin' -and $_.status -eq 'eligible'})
Assert-Case ($nativePreview.Count -eq 1 -and $nativePreview[0].path -eq (Join-Path $cache 'native-ok/bin') -and
    $nativePreview[0].bytes -eq (Get-Item "$cache/native-ok/bin/TwelveLegions.Tests.dll").Length) 'native proof bridge preview'
$nativeApply=@(Invoke-L12BuildRetirement -Root $fixture -Apply|Where-Object {$_.path -like '*\native-*\bin' -and $_.status -eq 'retired'})
Assert-Case ($nativeApply.Count -eq 1 -and !(Test-Path "$cache/native-ok/bin") -and (Test-Path "$cache/native-ok/obj")) 'native proof bridge apply'
Write-Host '[ST-04] whole bin follows complete native proofs only'
# Drive the existing TRX supervisor, keeping both tracking hooks scoped to this
# fixture. The deeply nested build is outside the production depth allowlist.
function Invoke-FixtureTest {
    param([Parameter(ValueFromRemainingArguments)][string[]]$TestArgs)
    $dest=$TestArgs[[array]::IndexOf($TestArgs,'--artifacts-path')+1]
    $output=$TestArgs[[array]::IndexOf($TestArgs,'--results-directory')+1]
    $null=New-Item -ItemType Directory -Path "$dest/bin","$dest/obj"
    $file=Join-Path $dest 'bin/TwelveLegions.Tests.dll'
    Set-Content -LiteralPath $file -Value 'synthetic'
    Set-Content -LiteralPath "$dest/obj/TwelveLegions.Tests.csproj.FileListAbsolute.txt" -Value $file
    "<TestRun><ResultSummary><Counters total='1' passed='1' executed='1' failed='0' notExecuted='0'/></ResultSummary></TestRun>" |
        Set-Content -LiteralPath "$output/pass-proof.trx"
    $global:LASTEXITCODE=0
}
& {
    $PSDefaultParameterValues=@{'Initialize-L12BuildTracking:Root'=$fixture;'Register-L12SuccessfulBuild:Root'=$fixture}
    $dest=Join-Path $cache 'scope/first/sub/run1'
    Invoke-L12TestRun -Executable 'Invoke-FixtureTest' -Arguments @('test','fixture.csproj','--artifacts-path',$dest) -TemporaryBase "$fixture/test-temp" -EvidenceBase "$fixture/artifacts/supervised"
    $registration=@(Get-ChildItem -LiteralPath $index -Filter 'test-*.json' | ForEach-Object {Get-Content $_.FullName -Raw | ConvertFrom-Json} | Where-Object build -eq $dest)
    Assert-Case ($registration.Count -eq 1) 'automatic registration'
    $null=Initialize-L12BuildTracking -ArtifactsPath $dest
    Assert-Case ((Get-ChildItem -LiteralPath $index -Filter '*.reused').Count -eq 2) 'reuse protection'
    # Capture the supervisor's real CLI without invoking the SDK, the real
    # registration index or an external runner.
    function dotnet {
        $received = @($args)
        $flags = @($received -like '-p:L12WindowsTestArtifacts=*')
        if ($expectBound) {
            $flag = "-p:L12WindowsTestArtifacts=$dest"
            Assert-Case ($flags.Count -eq 1 -and $flags[0] -ceq $flag -and
                [array]::IndexOf($received,$flag) -lt [array]::IndexOf($received,'--')) 'missing or misplaced test asset flag'
        } else {
            Assert-Case (@($flags -ne '-p:L12WindowsTestArtifacts=').Count -eq 0) 'leaked test asset flag'
        }
        $x64 = @($received -like '-p:L12WindowsX64TestArtifacts=*')
        $expectX64 = $case -in 'rules','platform' -and
            [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'X64' -and
            [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -eq 'X64'
        if ($expectX64) {
            Assert-Case ($x64.Count -eq 1 -and $x64[0] -ceq "-p:L12WindowsX64TestArtifacts=$dest" -and
                [array]::IndexOf($received,$x64[0]) -lt [array]::IndexOf($received,'--')) 'x64 binding'
        } else { Assert-Case ($x64.Count -eq 0) 'x64 scope' }
        Invoke-FixtureTest -TestArgs $received
    }
    foreach ($case in 'rules','platform','unrelated','no-build','runtime','output','override','shared','settings','arch-property','inline') {
        $dest = Join-Path $cache "scope/first/sub/$case"
        $suite = 'TwelveLegions.Tests.csproj'
        $extra = @()
        switch ($case) {
            'platform' { $suite = 'dir/TwelveLegions.Platform.Tests.csproj' }
            'unrelated' { $suite = 'Other.Tests.csproj' }
            'no-build' { $extra = @('--no-build') }
            'runtime' { $extra = @('--runtime','linux-x64') }
            'output' { $extra = @('-o','elsewhere') }
            'override' { $extra = @('-p:L12WindowsTestArtifacts=') }
            'settings' { $extra = @('--settings','other.runsettings') }
            'arch-property' { $extra = @('-p:PlatformTarget=x86') }
            'shared' { $dest = Join-Path $cache 'q/123456abcdef' }
        }
        $expectBound = $case -in 'rules','platform','settings','arch-property','inline'
        $cli = @('test',$suite,'--artifacts-path',$dest) + $extra + @('--','xUnit.ParallelizeTestCollections=false')
        if ($case -eq 'inline') { $cli += 'RunConfiguration.TargetPlatform=x86' }
        Invoke-L12TestRun -Executable dotnet -Arguments $cli -TemporaryBase "$fixture/test-temp" -EvidenceBase "$fixture/artifacts/supervised"
    }
}
Assert-Case ((Resolve-Path -LiteralPath $fixture).Path -eq $fixture -and
    (Split-Path $fixture -Parent) -eq $base -and (Split-Path $fixture -Leaf) -match '^build-fixture-[0-9a-f]{32}$') 'cleanup scope'
$null = @(Get-L12PlainTestTree $fixture)
Remove-Item -LiteralPath $fixture -Recurse -Force
Write-Host '[STORE-02B] 16 retention fixtures + linked card paths + supervisor registration and test asset scope passed. Success, retention, altered receipts, unknown data, process, junction, exclusive handle, reuse, repeat.'
