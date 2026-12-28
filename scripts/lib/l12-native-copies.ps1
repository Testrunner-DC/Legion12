# STORE-02H is deliberately independent from whole-bin retirement.
. (Join-Path $PSScriptRoot 'l12-build-retirement.ps1')
function Get-L12NativeStateRoot {
    $path='D:\GPT\Legion12\artifacts\local-retirement\native-copies'
    $null=Assert-L12GeneratedPath $path
    return $path
}
function Read-L12NativeJson([string]$Path,[long]$Limit=32MB) {
    $null=Assert-L12GeneratedPath $Path
    Assert-L12RetentionPath 'D:\GPT\Legion12' $Path
    $file=Get-Item -LiteralPath $Path -Force
    if ($file.PSIsContainer -or $file.Length -gt $Limit) { throw 'Native record size/type' }
    return Get-Content -LiteralPath $Path -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
}
function Write-L12NativeJson([string]$Path,$Value) {
    $null=Assert-L12GeneratedPath $Path
    $bytes=[Text.Encoding]::UTF8.GetBytes(($Value|ConvertTo-Json -Depth 20))
    $stream=[IO.File]::Open($Path,'CreateNew','Write','None')
    try { $stream.Write($bytes);$stream.Flush($true) } finally { $stream.Dispose() }
}
function Assert-L12NativePolicy {
    $p=Read-L12NativeJson (Join-Path (Get-L12NativeStateRoot) 'active-policy.json') 64KB
    if ($p.schema -ne 1 -or $p.rule -cne 'STORE-02H' -or $p.enabled -isnot [bool] -or !$p.enabled -or
        $p.minimumAgeHours -ne 24 -or $p.maxRoundBytes -ne 20GB -or $p.includeWindows -isnot [bool] -or $p.includeWindows) { throw 'Inactive STORE-02H policy' }
}
function Assert-L12NativeRestoreCapacity([long]$Bytes,[long]$FreeBytes=-1) {
    if ($FreeBytes -lt 0) { $FreeBytes=([IO.DriveInfo]::new('D')).AvailableFreeSpace }
    if ($Bytes -lt 0 -or $FreeBytes -lt $Bytes+256MB) { throw 'Restore requires missing bytes plus 256 MiB free' }
}
function Select-L12NativeGroups($Files,[string[]]$OnlyBins) {
    $groups=@($Files|Group-Object bin)
    if ($OnlyBins.Count) {
        $requested=@($OnlyBins|ForEach-Object {[IO.Path]::GetFullPath($_)})
        foreach ($bin in $requested) { if ($bin -notin $groups.Name) { throw 'OnlyBins is not in frozen index' } }
        $groups=@($groups|Where-Object Name -In $requested)
    }
    return $groups
}
function Get-L12NativeReceipt([string]$Receipt,[string]$ExpectedHash,[string]$Build='') {
    $r=Read-L12NativeJson $Receipt
    if ($ExpectedHash -cnotmatch '^[A-F0-9]{64}$' -or (Get-FileHash -LiteralPath $Receipt).Hash -cne $ExpectedHash) { throw 'Receipt hash' }
    $c=$r.counters
    if ($r.schema -ne 1 -or $r.status -cne 'success' -or $r.exitCode -ne 0 -or
        $c.total -lt 1 -or $c.total -ne $c.executed -or $c.total -ne $c.passed -or $c.failed -ne 0 -or $c.skipped -ne 0) { throw 'Failed/incomplete receipt' }
    if ($Build -and $r.independentBuild -ine $Build) { throw 'Receipt build ownership' }
    $utc=([DateTimeOffset]$r.completedAtUtc).UtcDateTime
    if ($utc -gt [DateTime]::UtcNow -or $utc -lt ([DateTimeOffset]$r.startedAtUtc).UtcDateTime) { throw 'Receipt time' }
    return $utc
}
function Get-L12NativeOwnerRoot([string]$Bin) {
    $cache='D:\GPT\Legion12\cache\primary'
    $full=[IO.Path]::GetFullPath($Bin)
    if (!$full.StartsWith("$cache\",[StringComparison]::OrdinalIgnoreCase)) { throw 'Native owner outside cache' }
    $parts=[IO.Path]::GetRelativePath($cache,$full) -split '[\\/]'
    if ($parts.Count -lt 2 -or $parts[0] -in '.', '..', '') { throw 'Native owner root' }
    return Join-Path $cache $parts[0]
}
function Assert-L12NativeOwnerBinding([string]$Bin,[string]$Owner) {
    $cache='D:\GPT\Legion12\cache\primary'
    $actual=[IO.Path]::GetFullPath($Owner).TrimEnd('\')
    $full=[IO.Path]::GetFullPath($Bin)
    if (!$actual.StartsWith("$cache\",[StringComparison]::OrdinalIgnoreCase) -or
        !$full.StartsWith("$actual\",[StringComparison]::OrdinalIgnoreCase)) { throw 'Legacy owner is not cache-bin ancestor' }
    Assert-L12RetentionPath 'D:\GPT\Legion12' $actual
}
function Get-L12NativeFailureProtection($Rows) {
    # Only owner roots and the already known evidence parents. No cache-wide
    # search, recursive output traversal, TRX body or database inspection.
    $all=@($Rows);$blocked=@{};$cache=@{};$inspected=0
    foreach ($row in $all) {
        $roots=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        try { $top=Get-L12NativeOwnerRoot $row.bin }
        catch { $blocked[$row.bin]='unbound-cache-owner';continue }
        $owners=@($row.owner,$top)
        if ($row.ContainsKey('evidenceOwners')) { $owners+=@($row.evidenceOwners) }
        foreach ($owner in $owners) {
            [void]$roots.Add([IO.Path]::GetFullPath($owner))
            [void]$roots.Add([IO.Path]::GetFullPath((Join-Path $owner 'test-evidence')))
        }
        if ($row.ContainsKey('evidencePaths')) {
            foreach ($path in $row.evidencePaths) {
                $parent=Split-Path ([IO.Path]::GetFullPath($path)) -Parent
                if ((Split-Path $parent -Leaf) -like 'test-*') { $parent=Split-Path $parent -Parent }
                [void]$roots.Add($parent)
            }
        }
        if ($roots.Count -gt 32) { $blocked[$row.bin]='failure-evidence-root-limit';continue }
        foreach ($root in $roots) {
            try {
                if (!$cache.ContainsKey($root)) {
                    $receipts=@()
                    if (Test-Path -LiteralPath $root) {
                        Assert-L12RetentionPath 'D:\GPT\Legion12' $root
                        # Materialize at most 513 directory metadata records; stop
                        # closed if an owner exceeds the bounded discovery budget.
                        $runs=@(Get-ChildItem -LiteralPath $root -Directory -Force -Filter 'test-*' | Select-Object -First 513)
                        if ($runs.Count -gt 512) { throw 'failure-evidence-run-limit' }
                        foreach ($run in $runs) {
                            if ($run.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'linked-failure-evidence' }
                            $path=Join-Path $run.FullName 'receipt.json'
                            if (Test-Path -LiteralPath $path) {
                                $inspected++
                                if ($inspected -gt 4096) { throw 'failure-evidence-total-limit' }
                                $receipts+=Read-L12NativeJson $path 64KB
                            }
                        }
                    }
                    $cache[$root]=$receipts
                }
                foreach ($receipt in $cache[$root]) {
                    $c=$receipt['counters']
                    $success=$receipt['schema'] -eq 1 -and $receipt['status'] -ceq 'success' -and $receipt['exitCode'] -eq 0 -and
                        $c -and $c.total -gt 0 -and $c.total -eq $c.executed -and $c.total -eq $c.passed -and
                        $c.failed -eq 0 -and $c.skipped -eq 0
                    if ($success) { continue }
                    $binding=$receipt['independentBuild']
                    if ($binding -isnot [string] -or ![IO.Path]::IsPathFullyQualified($binding)) {
                        $blocked[$row.bin]='unbound-failed-or-started-receipt';continue
                    }
                    $build=[IO.Path]::GetFullPath($binding)
                    $bins=@($build,[IO.Path]::GetFullPath((Join-Path $build 'bin')))
                    $matched=@($all|Where-Object { $_.bin -in $bins })
                    if (!$matched.Count) { $blocked[$row.bin]='unbound-failed-or-started-receipt';continue }
                    foreach ($hit in $matched) { $blocked[$hit.bin]='current-failed-or-started-receipt' }
                }
            } catch { $blocked[$row.bin]='unreadable-or-unbounded-failure-evidence' }
        }
    }
    return $blocked
}
function Get-L12NativeCandidates {
    # Read known indexes, never recursively discover cache owners.
    $root='D:\GPT\Legion12';$rows=@{};$blocked=@{}
    $index="$root\artifacts\build-retirement"
    if (Test-Path -LiteralPath $index) {
        Assert-L12RetentionPath $root $index
        foreach ($file in Get-ChildItem -LiteralPath $index -File -Filter 'test-*.json') {
            $entry=$null
            try {
                $entry=Read-L12NativeJson $file.FullName
                $bin=[IO.Path]::GetFullPath((Join-Path $entry.build 'bin'))
                if (Test-Path -LiteralPath "$($file.FullName).retired") { $blocked[$bin]='whole-bin-retired';continue }
                $utc=Get-L12NativeReceipt $entry.receipt $entry.hash $entry.build
                if ($entry.schema -ne 1 -or $entry.digest -cnotmatch '^[A-F0-9]{64}$') { throw 'Build index' }
                $paths=@($entry.receipt);$owners=@($entry.build)
                if ($rows.ContainsKey($bin)) { $paths+=@($rows[$bin].evidencePaths);$owners+=@($rows[$bin].evidenceOwners) }
                if (!$rows.ContainsKey($bin) -or $utc -gt $rows[$bin].utc) {
                    $rows[$bin]=@{bin=$bin;owner=$entry.build;utc=$utc;validBuild=$true;receipt=$entry.receipt;receiptSha256=$entry.hash;evidencePaths=@($paths|Sort-Object -Unique);evidenceOwners=@($owners|Sort-Object -Unique)}
                } else {
                    $rows[$bin].evidencePaths=@($paths|Sort-Object -Unique);$rows[$bin].evidenceOwners=@($owners|Sort-Object -Unique)
                }
            } catch {
                if ($entry -and $entry.ContainsKey('build')) { $blocked[[IO.Path]::GetFullPath((Join-Path $entry.build 'bin'))]='invalid-index-or-receipt' }
            }
        }
    }
    $legacy=Join-Path (Get-L12NativeStateRoot) 'legacy-candidates.json'
    if (Test-Path -LiteralPath $legacy) {
        $doc=Read-L12NativeJson $legacy
        if ($doc.schema -ne 1) { throw 'Legacy candidate schema' }
        foreach ($r in $doc.candidates) {
            $bin=[IO.Path]::GetFullPath($r.bin)
            try {
                if (!$r.sourceOwner -or ![IO.Path]::IsPathFullyQualified($r.sourceOwner)) { throw 'Legacy source owner' }
                Assert-L12NativeOwnerBinding $bin $r.sourceOwner
                if ($r.ContainsKey('nativeIndex')) {
                    # A prior exact native proof establishes ownership, never test success.
                    if ($r.nativeIndexSha256 -cnotmatch '^[A-F0-9]{64}$' -or
                        (Get-FileHash -LiteralPath $r.nativeIndex).Hash -cne $r.nativeIndexSha256) { throw 'Legacy native proof SHA' }
                    $proof=Read-L12NativeJson $r.nativeIndex
                    $members=@($proof.files|Where-Object bin -IEQ $bin)
                    if ($proof.schema -ne 1 -or !$members.Count -or $r.reviewedNoKnownFailures -isnot [bool] -or !$r.reviewedNoKnownFailures -or !$r.ContainsKey('failureEvidencePaths')) { throw 'Legacy native ownership/failure review' }
                    foreach ($path in $r.failureEvidencePaths) {
                        $null=Read-L12NativeJson $path 64KB
                    }
                    $versions=@($members|ForEach-Object buildVersions|Sort-Object -Unique)
                    foreach ($v in $versions) { if ($v -cnotmatch '^[a-f0-9]{40}$') { throw 'Legacy native version binding' } }
                    if (!$versions.Count) { throw 'Legacy native version missing' }
                    $paths=@($r.failureEvidencePaths)
                    $owners=@($r.sourceOwner)
                    if ($rows.ContainsKey($bin) -and $rows[$bin].ContainsKey('evidencePaths')) { $paths+=@($rows[$bin].evidencePaths) }
                    if ($rows.ContainsKey($bin) -and $rows[$bin].ContainsKey('evidenceOwners')) { $owners+=@($rows[$bin].evidenceOwners) }
                    $next=@{bin=$bin;owner=$r.sourceOwner;utc=[DateTime]::MinValue;validBuild=$false;versions=$versions;nativeIndex=$r.nativeIndex;nativeIndexSha256=$r.nativeIndexSha256;evidencePaths=@($paths|Sort-Object -Unique);evidenceOwners=@($owners|Sort-Object -Unique)}
                    if ($rows.ContainsKey($bin) -and $rows[$bin].validBuild) { $next.utc=$rows[$bin].utc;$next.validBuild=$true }
                    $rows[$bin]=$next
                } else {
                    $utc=Get-L12NativeReceipt $r.receipt $r.receiptSha256 (Split-Path $bin -Parent)
                    if ($rows.ContainsKey($bin) -and $rows[$bin].validBuild -and $rows[$bin].utc -gt $utc) { $utc=$rows[$bin].utc }
                    $paths=@($r.receipt)
                    $owners=@($r.sourceOwner)
                    if ($rows.ContainsKey($bin) -and $rows[$bin].ContainsKey('evidencePaths')) { $paths+=@($rows[$bin].evidencePaths) }
                    if ($rows.ContainsKey($bin) -and $rows[$bin].ContainsKey('evidenceOwners')) { $owners+=@($rows[$bin].evidenceOwners) }
                    $rows[$bin]=@{bin=$bin;owner=$r.sourceOwner;utc=$utc;validBuild=$true;receipt=$r.receipt;receiptSha256=$r.receiptSha256;evidencePaths=@($paths|Sort-Object -Unique);evidenceOwners=@($owners|Sort-Object -Unique)}
                }
            } catch { $blocked[$bin]='invalid-legacy-binding' }
        }
    }
    $currentFailures=Get-L12NativeFailureProtection @($rows.Values)
    foreach ($bin in $currentFailures.Keys) { $blocked[$bin]=$currentFailures[$bin] }
    # Any conflicting failure/unknown entry wins over a later success.
    foreach ($bin in $blocked.Keys) { [void]$rows.Remove($bin) }
    return @{rows=@($rows.Values);blocked=$blocked}
}
function Assert-L12NativeBin([string]$Bin,[switch]$Restore) {
    $cache='D:\GPT\Legion12\cache\primary'
    $full=[IO.Path]::GetFullPath($Bin)
    if ($full -ine $Bin -or !$full.StartsWith("$cache\",[StringComparison]::OrdinalIgnoreCase) -or
        (Split-Path $full -Leaf) -cne 'bin') { throw 'Native bin scope' }
    $relative=[IO.Path]::GetRelativePath($cache,$full)
    if ($relative -match '(^|\\)(obj|q|release|nuget|npm|artifacts|temp|test-temp|test-evidence|t|node_modules|tools|dependencies)(\\|$)') { throw 'Native bin bypass' }
    $null=Assert-L12GeneratedPath $full
    Assert-L12RetentionPath 'D:\GPT\Legion12' $full
    for ($d=$full; $d -ine $cache; $d=Split-Path $d -Parent) {
        foreach ($f in Get-ChildItem -LiteralPath $d -Force) {
            if ($Restore -and $f.FullName -ieq "$(Split-Path $full -Parent)\.l12-native-retirement.lock") { continue }
            if ($f.Name -match '^(\.?PINNED|\.?FAILED|\.?FAILURE|\.?ACTIVE|\.?LEASE|\.keep|\.git|owner\.json|inuse)(\.|$)|\.(lock|lease|pid)$') { throw 'Protected native owner' }
        }
    }
    $deps=@(Get-ChildItem -LiteralPath $full -Recurse -File -Filter '*.deps.json')
    if (!$deps.Count) { throw 'Unknown runtime layout' }
    foreach ($f in $deps) {
        $rt=(Read-L12NativeJson $f.FullName 2MB).runtimeTarget.name
        if (!$rt -or ($rt.Contains('/') -and !$rt.Split('/')[-1].StartsWith('win-'))) { throw 'Non-Windows runtime output' }
    }
}
function Get-L12NativeVersions([string]$Bin) {
    $versions=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $dlls=@(Get-ChildItem -LiteralPath $Bin -File -Recurse -Filter 'GrandUMIServer.dll')
    if (!$dlls.Count) { throw 'No product assembly' }
    foreach ($dll in $dlls) {
        Assert-L12RetentionPath 'D:\GPT\Legion12' $dll.FullName
        $value=[Diagnostics.FileVersionInfo]::GetVersionInfo($dll.FullName).ProductVersion
        if ($value -notmatch '(?<commit>[a-f0-9]{40})(?:$|[^a-f0-9])') { throw 'Unbound product version' }
        [void]$versions.Add($Matches.commit)
    }
    return ,$versions
}
function Assert-L12NativeIdle([string]$Bin,[string]$Owner) {
    # Conservative existing global .NET exclusion plus owner-specific launchers.
    $top=Get-L12NativeOwnerRoot $Bin
    foreach ($proc in Get-CimInstance Win32_Process -ErrorAction Stop) {
        if ($proc.ProcessId -eq $PID) { continue }
        if ($proc.Name -match '^(dotnet|testhost|MSBuild|GrandUMIServer|vstest\.console)\.exe$') { throw 'Build/test active' }
        if ($proc.Name -match '^(powershell|pwsh|node|cmd|tar|7z|robocopy|python(?:w|[0-9.]+)?|py)\.exe$') {
            if (!$proc.CommandLine) { throw 'Unknown launcher ownership' }
            $command=$proc.CommandLine.Replace('/','\')
            foreach ($path in @($Bin,$Owner,$top)) {
                if ($path -and $command.IndexOf($path,[StringComparison]::OrdinalIgnoreCase) -ge 0) { throw 'Owner process active' }
            }
        }
    }
}
function Get-L12NativeProtection([string]$Repository,[string[]]$Required,[string[]]$Pending) {
    $rows=@(Get-L12PackageIndex 'D:\GPT\Legion12')
    $pins=Get-L12RetentionProtection 'D:\GPT\Legion12' $rows $Required $Pending
    foreach ($line in @(git -C $Repository worktree list --porcelain)) {
        if ($line -cmatch '^HEAD ([a-f0-9]{40})$') { [void]$pins.Add($Matches[1]) }
    }
    if ($LASTEXITCODE) { throw 'Worktree inventory unavailable' }
    $known=Get-L12NativeCandidates
    $recent=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($r in @($known.rows|Where-Object validBuild|Sort-Object utc -Descending)) {
        if (Test-Path -LiteralPath $r.bin -PathType Container) { [void]$recent.Add($r.bin) }
        if ($recent.Count -eq 2) { break }
    }
    if ($recent.Count -lt 2) { throw 'Fewer than two known effective builds; preserve native copies' }
    return @{pins=$pins;recent=$recent;known=$known}
}
function Invoke-L12NativeCopies {
    [CmdletBinding()]
    param([string]$Mode='Preview',[string]$IndexPath,[string]$ExpectedSha256,[string]$ProductionCommit,[string]$TestCommit,[string]$RollbackCommit,[string[]]$PendingCommits=@(),[string[]]$OnlyBins=@(),[string]$PythonPath='python',[string]$Repository)
    $root='D:\GPT\Legion12';$state=Get-L12NativeStateRoot
    $worker=Join-Path $PSScriptRoot 'l12-native-copies.py'
    if ($Mode -eq 'Apply') { Assert-L12NativePolicy }
    if ($OnlyBins.Count -and $Mode -ne 'Restore') { throw 'OnlyBins is a Restore-only selector' }
    foreach ($path in @($state,"$state\indexes","$state\runs")) {
        $null=Assert-L12GeneratedPath $path
        $null=New-Item -ItemType Directory -Path $path -Force
        Assert-L12RetentionPath $root $path
    }
    # Serialize with existing whole-bin/package retirement, without expanding All.
    $lockPath='D:\GPT\Legion12\artifacts\local-retirement\run.lock'
    if (Test-Path -LiteralPath $lockPath) { Assert-L12RetentionPath $root $lockPath }
    $lock=[IO.File]::Open($lockPath,'OpenOrCreate','ReadWrite','None')
    try {
        if ($Mode -ne 'Restore') {
            if (!$ProductionCommit -and !$TestCommit -and !$RollbackCommit) { $ProductionCommit,$TestCommit,$RollbackCommit=Get-L12AutomaticPins $root }
            $required=@($ProductionCommit,$TestCommit,$RollbackCommit)
            foreach ($id in ($required+$PendingCommits)) { if ($id -cnotmatch '^[a-f0-9]{40}$') { throw 'Full protection commits required' } }
            if ($Mode -eq 'Apply') { Assert-L12LivePins $required }
            $protection=Get-L12NativeProtection $Repository $required $PendingCommits
        }
        $run=Join-Path "$state\runs" ([guid]::NewGuid().ToString('N'))
        $null=Assert-L12GeneratedPath $run
        $null=New-Item -ItemType Directory -Path $run
        if ($Mode -eq 'Preview') {
            $eligible=@();$held=@()
            foreach ($r in $protection.known.rows) {
                try {
                    Assert-L12NativeBin $r.bin
                    if ($protection.recent.Contains($r.bin) -or $r.utc -ge [DateTime]::UtcNow.AddHours(-24)) { throw 'Recent valid build' }
                    Assert-L12NativeIdle $r.bin $r.owner
                    $versions=Get-L12NativeVersions $r.bin
                    if ($r.ContainsKey('versions') -and (@($r.versions|Sort-Object) -join ',') -cne (@($versions|Sort-Object) -join ',')) { throw 'Legacy version changed' }
                    foreach ($id in $versions) { if ($protection.pins.Contains($id)) { throw 'Protected version' } }
                    $eligible+=@{bin=$r.bin;versions=@($versions)}
                } catch { $held+=@{bin=$r.bin;reason=$_.Exception.Message} }
            }
            $config=Join-Path $run 'candidates.json'
            Write-L12NativeJson $config @{candidates=$eligible;protection=@{versions=@($protection.pins);recent=@($protection.recent);held=$held;blocked=$protection.known.blocked}}
            $index=Join-Path "$state\indexes" ("native-{0:N}.json" -f [guid]::NewGuid())
            & $PythonPath -B $worker --preview-config $config --output $index
            if ($LASTEXITCODE) { throw 'Native preview failed' }
            return
        }
        if ($ExpectedSha256 -cnotmatch '^[A-Fa-f0-9]{64}$' -or (Get-FileHash -LiteralPath $IndexPath).Hash -ine $ExpectedSha256) { throw 'Frozen index mismatch' }
        $doc=Read-L12NativeJson $IndexPath
        if ($doc.schema -ne 1 -or $doc.files.Count -gt 10000 -or $doc.bytes -gt 20GB -or ($doc.files|Measure-Object bytes -Sum).Sum -ne $doc.bytes) { throw 'Frozen index budget/schema' }
        $groups=@(Select-L12NativeGroups $doc.files $OnlyBins)
        if ($Mode -eq 'Restore') {
            $needed=0L
            foreach ($g in $groups) { foreach ($r in $g.Group) { if (!(Test-Path -LiteralPath $r.target)) { $needed+=[long]$r.bytes } } }
            Assert-L12NativeRestoreCapacity $needed
        }
        # Keep original bytes (including the 2026-12-28 schema-1 index) and a durable
        # master-reference obligation before invoking any destructive worker.
        $registered=Join-Path "$state\indexes" ("$($ExpectedSha256.ToUpperInvariant()).json")
        if (!(Test-Path -LiteralPath $registered)) {
            $stream=[IO.File]::Open($registered,'CreateNew','Write','None')
            try { $stream.Write([IO.File]::ReadAllBytes($IndexPath));$stream.Flush($true) } finally { $stream.Dispose() }
        }
        if ((Get-FileHash -LiteralPath $registered).Hash -ine $ExpectedSha256) { throw 'Registered index conflict' }
        $obligation="$registered.masters.json"
        if (!(Test-Path -LiteralPath $obligation)) { Write-L12NativeJson $obligation @{schema=1;indexSha256=$ExpectedSha256;index=$registered;masters=@($doc.masters.Keys);state='retain-until-explicitly-released'} }
        $results=@()
        foreach ($group in $groups) {
            $bin=$group.Name
            try {
                Assert-L12NativeBin $bin -Restore:($Mode -eq 'Restore')
                $bridge=$null
                $guard=@{indexSha256=$ExpectedSha256;bin=$bin;blocked=$false;at=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()/1000.0}
                if ($Mode -eq 'Apply') {
                    Assert-L12LivePins $required
                    $fresh=Get-L12NativeProtection $Repository $required $PendingCommits
                    $owners=@($fresh.known.rows|Where-Object bin -IEQ $bin)
                    if ($owners.Count -ne 1 -or $fresh.recent.Contains($bin)) { throw 'Unbound/recent build' }
                    Assert-L12NativeIdle $bin $owners[0].owner
                    # Only a full, still verifiable original build can produce a bridge.
                    # Legacy or reused native groups retain the stricter whole-bin hold.
                    $bridge=New-L12NativeBuildProof $root $owners[0].receipt $bin $group.Group
                    $versions=Get-L12NativeVersions $bin
                    if ($owners[0].ContainsKey('versions') -and (@($owners[0].versions|Sort-Object) -join ',') -cne (@($versions|Sort-Object) -join ',')) { throw 'Fresh legacy version changed' }
                    foreach ($id in $versions) { if ($fresh.pins.Contains($id)) { throw 'Fresh protected version' } }
                    foreach ($r in $group.Group) {
                        $expected=@($r.buildVersions|Sort-Object -Unique) -join ','
                        $actual=@($versions|Sort-Object) -join ','
                        if ($expected -cne $actual) { throw 'Version changed since preview' }
                    }
                } else {
                    Assert-L12NativeIdle $bin (Split-Path $bin -Parent)
                    $versions=Get-L12NativeVersions $bin
                    $expected=@($group.Group|ForEach-Object buildVersions|Sort-Object -Unique) -join ','
                    if ($expected -cne (@($versions|Sort-Object) -join ',')) { throw 'Restore product version differs from frozen index' }
                    $missing=@($group.Group|Where-Object {!(Test-Path -LiteralPath $_.target)}|ForEach-Object target)
                    if (!$missing.Count) { $results+=@{bin=$bin;state='nothing-missing'};continue }
                    $guard.restoreTargets=$missing
                }
                $guard.at=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()/1000.0
                $id=[guid]::NewGuid().ToString('N');$guardPath=Join-Path $run "$id.guard.json"
                Write-L12NativeJson $guardPath $guard
                $args=@('-B',$worker,'--index',$registered,'--sha',$ExpectedSha256,'--bin',$bin,'--log',(Join-Path $run "$id.files.jsonl"),'--guard',$guardPath)
                if ($Mode -eq 'Apply') { $args+='--apply' } else { $args+='--restore' }
                $output=& $PythonPath @args
                if ($LASTEXITCODE) { throw "Native worker blocked: $output" }
                $result=$output|ConvertFrom-Json -AsHashtable
                $results+=$result
                if ($null -ne $bridge) {
                    try { Save-L12NativeBuildProof $root $bridge $result $ExpectedSha256 }
                    catch { $result['wholeBinHold']='native-proof-write-failed' }
                }
            } catch { $results+=@{bin=$bin;state='protected-or-blocked';reason=$_.Exception.Message} }
        }
        $summary=@{schema=1;mode=$Mode;index=$registered;indexSha256=$ExpectedSha256;groups=$results;run=$run}
        Write-L12NativeJson (Join-Path $run 'summary.json') $summary
        return $summary
    } finally { $lock.Dispose() }
}
