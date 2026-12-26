# STORE-02B. Only new, independent MSBuild outputs attested by a successful
# supervised run. Neither checkout bin directories nor arbitrary cache scans.
. (Join-Path $PSScriptRoot 'l12-test-storage.ps1')

function Get-L12BuildIndex {
    param([string]$Root)
    $basePath = [IO.Path]::GetFullPath($Root).TrimEnd('\')
    if ($basePath -notmatch '^D:\\GPT\\Legion12(?:\\cache\\primary\\[a-z0-9_-]+\\build-fixture-[0-9a-f]{32})?$') { throw 'root' }
    $index = Join-Path $basePath 'artifacts/build-retirement'
    Assert-L12PlainTestPath $index
    $null = Assert-L12GeneratedPath $index
    return $index
}

function Assert-L12BuildLocation {
    param([string]$Root,[string]$Build)
    $cache = [IO.Path]::GetFullPath((Join-Path $Root 'cache/primary'))
    $relative = [IO.Path]::GetRelativePath($cache,$Build)
    if ($Build -ne (Join-Path $cache $relative) -or
        $relative -notmatch '^[a-z0-9_-]+(?:\\[a-z0-9_-]+){1,6}$' -or
        $relative -match '(^|\\)(q|bin|obj|artifacts|release|dependencies|nuget|npm|tools|test-temp|temp|t|node_modules|test-evidence)(\\|$)') {
        throw 'scope'
    }
    $null = Assert-L12GeneratedPath $Build
    Assert-L12PlainTestPath $Build
    for ($dir=$Build; $dir -ne $cache; $dir=Split-Path $dir -Parent) {
        if ($dir.Length -le $cache.Length) { throw 'scope' }
        if ((Test-Path -LiteralPath $dir) -and @(Get-ChildItem -LiteralPath $dir -Force -ErrorAction Stop |
             Where-Object Name -Match '^(PINNED|FAILED|FAILURE|ACTIVE|LEASE|\.keep|\.git|\.l12-reused)(\.|$)|\.lock$').Count) { throw 'protected' }
    }
}

function Get-L12BuildProof {
    param([string]$Root,[string]$Build,[string]$Receipt)
    Assert-L12PlainTestPath $Receipt
    $relative = [IO.Path]::GetRelativePath([IO.Path]::GetFullPath($Root),$Receipt)
    if ($relative -notmatch '^(artifacts|cache\\primary)\\.+\\(test-[a-f0-9]{32})\\receipt\.json$') { throw 'receipt-path' }
    $run = $Matches[2]
    $doc = Get-Content -LiteralPath $Receipt -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
    $counts = $doc.counters
    foreach ($n in @($doc.schema,$doc.exitCode,$counts.total,$counts.passed,$counts.executed,$counts.failed,$counts.skipped)) {
        if ($n -isnot [int] -and $n -isnot [long]) { throw 'receipt-types' }
    }
    if ($doc.schema -ne 1 -or $doc.runId -cne $run -or $doc.status -cne 'success' -or $doc.exitCode -ne 0 -or
        $doc.independentBuild -cne $Build -or $counts.total -lt 1 -or $counts.total -ne $counts.passed -or
        $counts.total -ne $counts.executed -or $counts.failed -or $counts.skipped) { throw 'receipt' }
    $utc = ([DateTimeOffset]$doc.completedAtUtc).UtcDateTime
    if ($utc -lt ([DateTimeOffset]$doc.startedAtUtc).UtcDateTime -or $utc -gt [DateTime]::UtcNow) { throw 'receipt-time' }
    return [pscustomobject]@{ run=$run; utc=$utc; hash=(Get-FileHash -LiteralPath $Receipt -ErrorAction Stop).Hash }
}

function Get-L12BuildSnapshot {
    param([string]$Root,[string]$Build)
    Assert-L12BuildLocation $Root $Build
    $bin = Join-Path $Build 'bin'
    $obj = Join-Path $Build 'obj'
    $children = @(Get-ChildItem -LiteralPath $Build -Force -ErrorAction Stop)
    if ($children.Count -ne 2 -or $children.Name -notcontains 'obj' -or $children.Name -notcontains 'bin') { throw 'unexpected-layout' }
    $owned = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $signature = [Text.StringBuilder]::new()
    $lists = @(Get-L12PlainTestTree $obj | Where-Object Name -Match '^(GrandUMIServer|TwelveLegions(\.Platform)?\.Tests)\.csproj\.FileListAbsolute\.txt$' | Sort-Object FullName)
    if (!$lists.Count) { throw 'msbuild-list' }
    foreach ($list in $lists) {
        [void]$signature.AppendLine((Get-FileHash -LiteralPath $list.FullName -ErrorAction Stop).Hash)
        foreach ($line in [IO.File]::ReadLines($list.FullName)) { [void]$owned.Add($line) }
    }
    $tree = @(Get-L12PlainTestTree $bin | Sort-Object FullName)
    $bytes = 0L
    $hasSuite = $false
    foreach ($item in $tree) {
        if ($item.Name -match '^(PINNED|FAILED|FAILURE|ACTIVE|LEASE|\.keep|\.git)(\.|$)|\.lock$') { throw 'protected' }
        if ($item.PSIsContainer) {
            # Enumeration can cache the directory stamp from before its last
            # child was created. Keep the stamp in the digest, but read it fresh.
            $item.Refresh()
            if (!$item.Exists -or !($item.Attributes -band [IO.FileAttributes]::Directory) -or
                ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'changed-directory' }
        }
        [void]$signature.AppendLine("$($item.FullName) $($item.CreationTimeUtc.Ticks) $($item.LastWriteTimeUtc.Ticks)")
        if ($item.PSIsContainer) { continue }
        # Only the two shipped data files in their MSBuild output locations.
        # Manifest ownership, link checks and the binary digest still apply.
        $knownCardCopy = [IO.Path]::GetRelativePath($bin,$item.FullName) -match
            '^(?:(?:GrandUMIServer|TwelveLegions(?:\.Platform)?\.Tests)\\(?:debug|release)\\TwelveLegions|TwelveLegions\.Tests\\(?:debug|release))\\Data\\cards\.(s3|ex02)\.json$'
        if (!$owned.Contains($item.FullName) -or $item.LinkType -or
            (!$knownCardCopy -and $item.Name -notmatch '(\.(dll|exe|pdb|so|dylib|a)$|^(cards\.(st|s1|s2)|preset-decks\.s[12]|tutorial-decks\.v1|card-(archive-assets|product-inclusions)|morale-identities|atoms\.schema|architecture-p1-contracts(-prior-owner-protocols)?)\.json$|\.(deps|runtimeconfig|staticwebassets\.endpoints)\.json$|^README\.md$|^\.msCoverageSourceRootsMapping_TwelveLegions(\.Platform)?\.Tests$)')) { throw 'unknown-file' }
        if ($item.Name -match '^TwelveLegions(\.Platform)?\.Tests\.dll$') { $hasSuite=$true }
        $stream = [IO.File]::Open($item.FullName,'Open','Read','None')
        try { [void]$signature.AppendLine([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))) }
        finally { $stream.Dispose() }
        $bytes += $item.Length
    }
    if (!$hasSuite -or !$bytes) { throw 'missing-suite' }
    [pscustomobject]@{ digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($signature.ToString())))
        bytes=$bytes; tree=$tree }
}

function Initialize-L12BuildTracking {
    [CmdletBinding()]
    param([string]$Root='D:\GPT\Legion12',[string]$ArtifactsPath)
    $build = [IO.Path]::GetFullPath($ArtifactsPath)
    Assert-L12BuildLocation $Root $build
    if (!(Test-Path -LiteralPath $build)) { return $build }
    # A previously owned output that is being reused is no longer disposable,
    # even if the rerun fails before writing a new assembly.
    $index = Get-L12BuildIndex $Root
    if (!(Test-Path -LiteralPath $index)) { return }
    foreach ($file in Get-ChildItem -LiteralPath $index -Filter 'test-*.json' -File -Force) {
        Assert-L12PlainTestPath $file.FullName
        if ((Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json).build -eq $build -and
            !(Test-Path -LiteralPath "$($file.FullName).reused")) {
            $null = New-Item -ItemType File -Path "$($file.FullName).reused"
        }
    }
}

function Register-L12SuccessfulBuild {
    [CmdletBinding()]
    param([string]$Root='D:\GPT\Legion12',[Parameter(Mandatory)][string]$ArtifactsPath,[Parameter(Mandatory)][string]$ReceiptPath)
    $ErrorActionPreference = 'Stop'
    $index = Get-L12BuildIndex $Root
    $build = [IO.Path]::GetFullPath($ArtifactsPath)
    $receipt = [IO.Path]::GetFullPath($ReceiptPath)
    $proof = Get-L12BuildProof $Root $build $receipt
    $snapshot = Get-L12BuildSnapshot $Root $build
    $null = New-Item -ItemType Directory -Force -Path $index
    $path = Join-Path $index "$($proof.run).json"
    $entry = [ordered]@{schema=1;build=$build;receipt=$receipt;hash=$proof.hash;digest=$snapshot.digest;bytes=$snapshot.bytes}
    $stream = [IO.File]::Open($path,'CreateNew','Write','None')
    try {
        $buffer = [Text.Encoding]::UTF8.GetBytes(($entry|ConvertTo-Json -Compress))
        $stream.Write($buffer,0,$buffer.Length)
    } finally { $stream.Dispose() }
}

function Assert-L12BuildIdle {
    param([string]$Build)
    foreach ($proc in Get-CimInstance Win32_Process -ErrorAction Stop) {
        if ($proc.ProcessId -eq $PID) { continue }
        if ($proc.Name -match '^(dotnet|testhost|MSBuild|GrandUMIServer|vstest\.console)\.exe$') { throw 'build-active' }
        if ($proc.Name -match '^(powershell|pwsh|node|tar|7z|robocopy)\.exe$' -and
            (!$proc.CommandLine -or $proc.CommandLine.Replace('/','\').IndexOf($Build,[StringComparison]::OrdinalIgnoreCase) -ge 0)) { throw 'busy-or-unknown' }
    }
}

function Get-L12BuildFreeBytes {
    [IO.DriveInfo]::new('D').AvailableFreeSpace
}

function Get-L12BuildRetentionHours {
    # Unreadable or malformed capacity must never shorten retention.
    try {
        $free = Get-L12BuildFreeBytes
        if (($free -is [long] -or $free -is [int]) -and $free -ge 0 -and $free -lt 10GB) { return 24 }
    } catch { return 168 }
    return 168
}

function Invoke-L12BuildRetirement {
    [CmdletBinding()]
    param([string]$Root='D:\GPT\Legion12',[switch]$Apply)
    $ErrorActionPreference = 'Stop'
    $index = Get-L12BuildIndex $Root
    if (!(Test-Path -LiteralPath $index)) { return }
    $asOf = [DateTime]::UtcNow
    $hours = Get-L12BuildRetentionHours
    $cutoff = $asOf.AddHours(-$hours)
    $eligible = foreach ($file in Get-ChildItem -LiteralPath $index -Filter 'test-*.json' -File -Force) {
        if ($file.BaseName -cnotmatch '^test-[a-f0-9]{32}$' -or (Test-Path -LiteralPath "$($file.FullName).retired")) { continue }
        try {
            Assert-L12PlainTestPath $file.FullName
            if (Test-Path -LiteralPath "$($file.FullName).reused") {
                [pscustomobject]@{file=$file;entry=$null;reason='reused'}
                continue
            }
            $entry = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
            if ($entry.schema -ne 1 -or $entry.build -isnot [string] -or $entry.receipt -isnot [string] -or
                $entry.digest -cnotmatch '^[A-F0-9]{64}$') { throw 'index' }
            Assert-L12BuildLocation $Root $entry.build
            $proof = Get-L12BuildProof $Root $entry.build $entry.receipt
            if ($file.BaseName -cne $proof.run -or $entry.hash -cne $proof.hash) { throw 'binding' }
            $bin = Join-Path $entry.build 'bin'
            Assert-L12PlainTestPath $bin
            if (!(Test-Path -LiteralPath $bin -PathType Container)) {
                [pscustomobject]@{file=$file;entry=$null;reason='missing-bin'}
                continue
            }
            [pscustomobject]@{file=$file;entry=$entry;utc=$proof.utc;bin=$bin}
        } catch {
            [pscustomobject]@{file=$file;entry=$null;reason='invalid-or-missing'}
        }
    }
    $protected = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $valid = @($eligible | Where-Object { $null -ne $_.entry } | Sort-Object utc -Descending)
    foreach ($item in $eligible) {
        if ($null -eq $item.entry) { [pscustomobject]@{path=$item.file.FullName;status='protected';reason=$item.reason;bytes=0L} }
    }
    # Protect the two newest distinct builds before visiting older ones.
    foreach ($item in $valid) {
        [void]$protected.Add($item.bin)
        if ($protected.Count -eq 2) { break }
    }
    foreach ($item in ($valid | Sort-Object utc)) {
        $entry = $item.entry
        $file = $item.file
        $bin = $item.bin
        $row = [ordered]@{path=$bin;status='protected';reason='recent';bytes=0L}
        try {
            $row['retentionHours'] = $hours
            if ($protected.Contains($bin) -or $item.utc -ge $cutoff -or $file.LastWriteTimeUtc -ge $cutoff) { continue }
            if (@($valid | Where-Object bin -eq $bin).Count -ne 1) { $row.reason='duplicate'; continue }
            $row.reason='busy-or-unknown'
            Assert-L12BuildIdle $entry.build
            $row.reason='changed-or-unknown'
            $snapshot = Get-L12BuildSnapshot $Root $entry.build
            if ($entry.digest -cne $snapshot.digest -or $entry.bytes -ne $snapshot.bytes -or
                @($snapshot.tree | Where-Object LastWriteTimeUtc -GE $cutoff).Count) { continue }
            $row.bytes = $snapshot.bytes
            $row.reason = 'verified'
            $row.status = 'eligible'
            if (!$Apply) { continue }
            Assert-L12BuildIdle $entry.build
            Assert-L12BuildLocation $Root $entry.build
            Assert-L12PlainTestPath $bin
            Assert-L12PlainTestPath $file.FullName
            $proof = Get-L12BuildProof $Root $entry.build $entry.receipt
            if ((Test-Path -LiteralPath "$($file.FullName).reused") -or $proof.hash -cne $entry.hash -or (Resolve-Path -LiteralPath $bin).Path -ine $bin -or
                (Get-Item -LiteralPath $file.FullName).LastWriteTimeUtc -ne $file.LastWriteTimeUtc) { throw 'changed' }
            # A run can tighten its cutoff, never expand its deletion scope.
            if ($hours -eq 24 -and (Get-L12BuildRetentionHours) -ne 24) {
                $hours = 168
                $cutoff = $asOf.AddHours(-$hours)
                $row.retentionHours = $hours
                if ($item.utc -ge $cutoff -or $file.LastWriteTimeUtc -ge $cutoff -or
                    @($snapshot.tree | Where-Object LastWriteTimeUtc -GE $cutoff).Count) {
                    $row.status='protected'
                    $row.reason='recent'
                    $row.bytes=0L
                    continue
                }
            }
            # Never recursively remove a directory. A late addition must survive.
            $row.status='retiring'
            foreach ($node in $snapshot.tree | Sort-Object { $_.FullName.Length } -Descending) {
                if (!$node.FullName.StartsWith("$bin\",[StringComparison]::OrdinalIgnoreCase)) { throw 'scope' }
                Assert-L12PlainTestPath $node.FullName
                if ($node.PSIsContainer) { [IO.Directory]::Delete($node.FullName,$false); continue }
                $now = Get-Item -LiteralPath $node.FullName -Force
                if (($now.Attributes -band 1024) -or $now.LastWriteTimeUtc -ne $node.LastWriteTimeUtc -or
                    $now.Length -ne $node.Length) { throw 'changed' }
                Remove-Item -LiteralPath $node.FullName -ErrorAction Stop
            }
            [IO.Directory]::Delete($bin,$false)
            $null = New-Item -ItemType File -Path "$($file.FullName).retired" -Value ([DateTimeOffset]::UtcNow.ToString('O'))
            $row.status='retired'
        } catch {
            if ($row.status -eq 'retiring') { throw }
            $row.status='protected'
            $row.bytes=0L
            if ($row.reason -eq 'verified') { $row.reason='changed' }
        } finally { [pscustomobject]$row }
    }
}
