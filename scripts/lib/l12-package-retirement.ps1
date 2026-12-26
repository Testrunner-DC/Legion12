# Local schema-3 archives only. Paths for deletion are derived from the directory,
# never from JSON. A manifest or a preview is not a deletion ticket.
function Assert-L12RetentionPath([string]$Root,[string]$Path) {
    $full = [IO.Path]::GetFullPath($Path)
    if (!$full.StartsWith("$Root\",[StringComparison]::OrdinalIgnoreCase)) { throw "Outside retention root: $Path" }
    for ($cursor=$full; $cursor; $cursor=Split-Path -Parent $cursor) {
        if ([IO.File]::GetAttributes($cursor) -band [IO.FileAttributes]::ReparsePoint) { throw "Link: $cursor" }
    }
}
function Read-L12RetentionJson([string]$Path) {
    $file=Get-Item -LiteralPath $Path -Force
    if ($file.PSIsContainer -or ($file.Attributes -band 1024) -or $file.Length -gt 1MB) { throw "Invalid record: $Path" }
    Get-Content -LiteralPath $Path -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
}
# Older, single-commit test-xxxxxxxx/formal-xxxxxxxx batches stored the
# card archive one level up. Never extend this exception to artifacts/deploy.
function Test-L12SingleReleaseBatch([string]$Root,$Row) {
    $base=Split-Path -Parent $Row.path
    if ((Split-Path -Parent $base) -ine "$Root\cache\primary\release" -or
        (Split-Path -Leaf $base) -cnotmatch "^(test|formal)-$($Row.id.Substring(0,8))$" -or
        $Row.path -ine "$base\$($Row.id)" -or
        $Row.card -ine "$base\l12-card-assets-$($Row.meta.cardAssetsHash).tar.gz") { return $false }
    Assert-L12RetentionPath $Root $base
    foreach ($entry in Get-ChildItem -LiteralPath $base -Force) {
        if ($entry.Attributes -band 1024) { return $false }
        if ($entry.PSIsContainer) {
            if ($entry.Name -cnotin @($Row.id,'verification-evidence','dotnet-home','temp')) { return $false }
        } elseif ($entry.FullName -ine $Row.card) { return $false }
    }
    $evidence="$base\verification-evidence"
    if (!(Test-Path -LiteralPath $evidence -PathType Container)) { return $false }
    $owners=@(Get-ChildItem -LiteralPath $evidence -Force)
    return ($owners.Count -eq 1 -and $owners[0].PSIsContainer -and $owners[0].Name -ceq $Row.id -and
        !($owners[0].Attributes -band 1024))
}
function Get-L12PackageIndex([string]$Root) {
    $batchCards=@()
    $refs=@{}
    $bases=@("$Root\artifacts\deploy")
    $cache="$Root\cache\primary\release"
    if (Test-Path -LiteralPath $cache) {
        Assert-L12RetentionPath $Root $cache
        $bases+=@(Get-ChildItem -LiteralPath $cache -Force -Directory | ForEach-Object FullName)
    }
    foreach ($base in $bases) {
        Assert-L12RetentionPath $Root $base
        foreach ($dir in Get-ChildItem -LiteralPath $base -Force -Directory) {
            $id=$dir.Name
            if ($id -cnotmatch '^[a-f0-9]{40}$') { continue }
            $path=$dir.FullName
            Assert-L12RetentionPath $Root $path
            $manifest="$path\l12-release-$id.json"
            if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { continue }
            $m=Read-L12RetentionJson $manifest
            # A manifest referencing another group vetoes retirement, including legacy references.
            foreach ($ref in @($m.releaseArchive,$m.cardAssetsArchive)) {
                if ($ref -isnot [string] -or ![IO.Path]::IsPathFullyQualified($ref)) { throw "Unbound manifest: $id" }
                $full=[IO.Path]::GetFullPath($ref)
                $refs[$full]=1+[int]$refs[$full]
                $parent=[IO.Path]::GetDirectoryName($full)
                if ($parent -ine $path -and (Split-Path $parent -Leaf) -match '^[a-f0-9]{40}$') { throw "Cross-reference: $id" }
            }
            if (!$m.Contains('runtimeDataCompatibility') -or !$m.Contains('runtimeSourceCompatibility') -or
                !$m.Contains('deploymentDrainProtocol') -or !$m.Contains('requiresExternalStopPermit') -or
                $m.schema -isnot [long] -or $m.schema -ne 3 -or $m.commit -cne $id -or
                $m.cardAssetsHash -cnotmatch '^[a-f0-9]{64}$' -or $m.runtimeDataCompatibility -cne 'l12-runtime-v1' -or
                $m.runtimeSourceCompatibility -cnotmatch '^[a-f0-9]{64}$' -or $m.deploymentDrainProtocol -isnot [long] -or
                $m.deploymentDrainProtocol -ne 1 -or $m.requiresExternalStopPermit -isnot [bool] -or !$m.requiresExternalStopPermit) { continue }
            $app="$path\l12-release-$id.tar.gz"
            $card="$path\l12-card-assets-$($m.cardAssetsHash).tar.gz"
            if ($m.cardAssetsArchive -ine $card -and (Split-Path $base -Parent) -ieq $cache) {
                $card="$base\l12-card-assets-$($m.cardAssetsHash).tar.gz"
            }
            if ($m.releaseArchive -ine $app -or $m.cardAssetsArchive -ine $card -or
                $m.releaseSha256 -cnotmatch '^[a-f0-9]{64}$' -or $m.cardAssetsSha256 -cnotmatch '^[a-f0-9]{64}$' -or
                !(Test-Path -LiteralPath $app -PathType Leaf) -or !(Test-Path -LiteralPath $card -PathType Leaf)) { continue }
            Assert-L12RetentionPath $Root $app
            Assert-L12RetentionPath $Root $card
            $row=[pscustomobject]@{id=$id;path=$path;manifest=$manifest;hash=(Get-FileHash -LiteralPath $manifest).Hash
                app=$app;card=$card;meta=$m;date=([DateTimeOffset]$m.generatedAt).UtcDateTime
                evidence="$base\verification-evidence\$id"}
            if ((Split-Path $card -Parent) -ieq $path) { $row }
            elseif (Test-L12SingleReleaseBatch $Root $row) { $batchCards+=$row }
        }
    }
    # A later manifest, even an incomplete legacy group, can veto the first.
    foreach ($row in $batchCards) {
        if ($refs[$row.card] -eq 1 -and $refs[$row.app] -eq 1) { $row }
    }
}
function Test-L12VerifiedPair($Row) {
    (Get-FileHash -LiteralPath $Row.app).Hash -ieq $Row.meta.releaseSha256 -and
        (Get-FileHash -LiteralPath $Row.card).Hash -ieq $Row.meta.cardAssetsSha256
}
function Get-L12RetentionProtection([string]$Root,$Rows,[string[]]$Required,[string[]]$Pending) {
    $protected=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    if ($Required.Count -ne 3) { throw 'Production, test and rollback required' }
    foreach ($id in ($Required+$Pending)) {
        if ($id -cnotmatch '^[a-f0-9]{40}$') { throw 'Invalid pin' }
        [void]$protected.Add($id)
    }
    foreach ($id in ($Required | Sort-Object -Unique)) {
        $hit=$false
        foreach ($row in $Rows) {
            if ($row.id -cne $id) { continue }
            if (Test-L12VerifiedPair $row) { $hit=$true }
            if ($row.meta.releaseBaseCommit -cmatch '^[a-f0-9]{40}$') { [void]$protected.Add($row.meta.releaseBaseCommit) }
        }
        if (!$hit) { throw "Missing or corrupt protected version: $id" }
    }
    # Only complete, digest-verified groups count toward the two most recent versions.
    $recent=[Collections.Generic.HashSet[string]]::new()
    $standard=[Collections.Generic.HashSet[string]]::new()
    foreach ($row in ($Rows | Sort-Object date -Descending)) {
        $sameDirectory=(Split-Path $row.card -Parent) -ieq $row.path
        if ($recent.Count -ge 2 -and !$sameDirectory) { continue }
        if (!(Test-L12VerifiedPair $row)) { continue }
        if ($recent.Count -lt 2) { [void]$recent.Add($row.id) }
        # New layouts must not displace either previously protected standard version.
        if ($sameDirectory) { [void]$standard.Add($row.id) }
        if ($standard.Count -ge 2) { break }
    }
    $protected.UnionWith($recent)
    $protected.UnionWith($standard)
    $sessions="$Root\artifacts\release-sessions"
    if (Test-Path -LiteralPath $sessions) {
        Assert-L12RetentionPath $Root $sessions
        foreach ($dir in Get-ChildItem -LiteralPath $sessions -Directory -Force) {
            if ($dir.Name -match '^([a-f0-9]{40})-([a-f0-9]{40})$') {
                $base=$Matches[1]; $target=$Matches[2]
                # An unresolved session pins both ends. Old healthy completed sessions
                # retain their receipts without keeping every past package forever.
                $closed=$false
                try {
                    $events=Join-Path $dir.FullName 'events.jsonl'
                    Assert-L12RetentionPath $Root $events
                    $last=Get-Content -LiteralPath $events -Tail 1 -Encoding utf8 | ConvertFrom-Json
                    $closed=$last.event -ceq 'open' -and $last.commit -ceq $target -and $last.base -ceq $base -and
                        $last.facts.commit -ceq $target -and $last.facts.health -ceq 'ok' -and
                        $last.facts.immediate -is [bool] -and !$last.facts.immediate -and
                        $last.facts.scheduled -is [bool] -and !$last.facts.scheduled -and
                        $last.facts.blocked -is [bool] -and !$last.facts.blocked -and
                        !(Get-ChildItem -LiteralPath $dir.FullName -Force | Where-Object Name -Match 'fail|pinned|\.keep|pending')
                } catch { $closed=$false }
                if (!$closed) { [void]$protected.Add($base); [void]$protected.Add($target) }
            }
        }
    }
    return ,$protected
}
function Test-L12RetentionAge([string]$Root,$Row,[datetime]$Cutoff) {
    if ($Row.date -gt $Cutoff -or !(Test-Path -LiteralPath $Row.evidence -PathType Container)) { return $false }
    Assert-L12RetentionPath $Root $Row.path
    Assert-L12RetentionPath $Root $Row.evidence
    $base=Split-Path -Parent $Row.path
    if (Get-ChildItem -LiteralPath $base -Force | Where-Object Name -Match '^(PINNED|FAILED|FAILURE|\.keep|ACTIVE|pending)(\.|$)') { return $false }
    if ((Split-Path $Row.card -Parent) -ine $Row.path) {
        if (!(Test-L12SingleReleaseBatch $Root $Row)) { return $false }
        if ((Test-Path -LiteralPath $Row.card) -and (Get-Item -LiteralPath $Row.card -Force).LastWriteTimeUtc -gt $Cutoff) { return $false }
    }
    $files=@(Get-ChildItem -LiteralPath $Row.path -Force)
    foreach ($f in $files) {
        if ($f.PSIsContainer -or ($f.Attributes -band 1024) -or $f.LastWriteTimeUtc -gt $Cutoff -or
            ($f.FullName -notin @($Row.manifest,$Row.app,$Row.card) -and
             $f.Name -notin @('generatedPlayerRelease.ts','stage-cache.json') -and
             $f.Name -cnotmatch "^player-release-[a-f0-9]{40}-$($Row.id)\.json$")) { return $false }
    }
    $runs=@(Get-ChildItem -LiteralPath $Row.evidence -Force)
    if (!$runs.Count) { return $false }
    foreach ($run in $runs) {
        if (!$run.PSIsContainer -or ($run.Attributes -band 1024) -or
            $run.Name -cnotmatch '^\d{8}T\d{6}Z-[a-f0-9]{32}$' -or $run.LastWriteTimeUtc -gt $Cutoff) { return $false }
        $proofs=@(Get-ChildItem -LiteralPath $run.FullName -Force -Recurse)
        foreach ($p in $proofs) {
            if (($p.Attributes -band 1024) -or $p.Name -match 'fail|pinned|\.keep|\.lock|pending' -or
                $p.LastWriteTimeUtc -gt $Cutoff) { return $false }
        }
        try { $z=Read-L12RetentionJson "$($run.FullName)\timings.json" } catch { return $false }
        if ($z.schema -ne 1 -or $z.commit -cne $Row.id -or $z.status -cne 'success' -or
            $z.stages -isnot [array] -or !$z.stages.Count -or
            @($z.stages | Where-Object { $_.passed -isnot [bool] -or !$_.passed }).Count) { return $false }
    }
    return $true
}
function Test-L12RetentionIdle($Row) {
    $jobs=Get-CimInstance Win32_Process -ErrorAction Stop | Where-Object {
        $_.ProcessId -ne $PID -and $_.Name -match '^(pwsh|powershell|dotnet|testhost|tar|7z|scp|robocopy|msbuild|GrandUMIServer|node)\.exe$'
    }
    foreach ($job in $jobs) {
        if ($job.CommandLine -and $job.CommandLine.Replace('/','\').Contains((Split-Path $Row.card -Parent),[StringComparison]::OrdinalIgnoreCase)) { return $false }
        if (!$job.CommandLine -or $job.CommandLine -match $Row.id -or
            $job.CommandLine -match 'verify-l12\.ps1|deploy-l12|L12ReleaseSession|clean-l12-generated|LocalRetention' -or
            $job.Name -match '^(tar|7z|robocopy|scp)\.') { return $false }
    }
    return $true
}
function Get-L12RetirablePair([string]$Root,$Row,[datetime]$Cutoff,$Protected,$Ancestors) {
    if ($Protected.Contains($Row.id) -or !$Ancestors.Contains($Row.id) -or
        !(Test-L12RetentionAge $Root $Row $Cutoff) -or !(Test-L12RetentionIdle $Row)) { return }
    if ((Get-FileHash -LiteralPath $Row.manifest).Hash -cne $Row.hash) { return }
    $targets=@()
    foreach ($path in @($Row.app,$Row.card)) {
        Assert-L12RetentionPath $Root $path
        $file=Get-Item -LiteralPath $path -Force
        $hash=if ($path -eq $Row.app) { $Row.meta.releaseSha256 } else { $Row.meta.cardAssetsSha256 }
        $stream=[IO.File]::Open($path,'Open','Read','None')
        try {
            if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) -ine $hash) { return }
        } finally { $stream.Dispose() }
        # The current packager hardlinks its immutable card object. Never force-delete a link.
        if ($file.LinkType -or $file.IsReadOnly) {
            if ($path -eq $Row.app) { return }
            continue
        }
        if ($path -eq $Row.card) {
            $master="$Root\artifacts\deploy\$($file.Name)"
            if (!(Test-Path -LiteralPath $master -PathType Leaf)) { continue }
            Assert-L12RetentionPath $Root $master
            # Some gzip copies differ only in the timestamp in the header. Keep that header.
            $headers=@(); $bodies=@()
            foreach ($name in @($master,$path)) {
                $s=[IO.File]::OpenRead($name)
                try {
                    $h=[byte[]]::new(10)
                    if ($s.Read($h,0,10) -ne 10 -or $s.Length -le 18 -or [Convert]::ToHexString($h) -notmatch '^1F8B0800') { return }
                    $headers+=[Convert]::ToHexString($h)
                    $bodies+=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($s))
                } finally { $s.Dispose() }
            }
            if ($bodies[0] -cne $bodies[1]) { continue }
        }
        $targets+=[pscustomobject]@{path=$path;bytes=$file.Length;sha256=$hash;header=if ($path -eq $Row.card) {$headers[1]} else {''}}
    }
    if (!$targets.Count -or ((Split-Path $Row.card -Parent) -ine $Row.path -and $targets.Count -ne 2)) { return }
    [pscustomobject]@{path=$Row.path;commit=$Row.id;hash=$Row.hash;files=$targets;bytes=($targets|Measure-Object bytes -Sum).Sum}
}
function Invoke-L12PackageRetirement {
    param([string]$Root,[string[]]$Required,[string[]]$Pending,$Ancestors,[string]$Log,[switch]$Apply)
    $cutoff=[datetime]::UtcNow.AddDays(-7)
    $rows=@(Get-L12PackageIndex $Root)
    $protected=Get-L12RetentionProtection $Root $rows $Required $Pending
    $plan=@(foreach ($row in $rows) {
        Get-L12RetirablePair $Root $row $cutoff $protected $Ancestors
    })
    if (!$Apply -or !$plan.Count) { return $plan }
    Assert-L12RetentionPath $Root $Log
    Assert-L12LivePins $Required
    foreach ($item in $plan) {
        $fresh=@(Get-L12PackageIndex $Root)
        $protected=Get-L12RetentionProtection $Root $fresh $Required $Pending
        $row=@($fresh|Where-Object path -EQ $item.path)
        if ($row.Count -ne 1) { throw 'Candidate no longer unique' }
        $now=Get-L12RetirablePair $Root $row[0] $cutoff $protected $Ancestors
        if (!$now -or ($now|ConvertTo-Json -Compress) -cne ($item|ConvertTo-Json -Compress)) { throw 'Candidate changed or busy' }
        # Card first. An interruption cannot strand an unrecorded deleted file.
        foreach ($target in ($now.files | Sort-Object { [int]($_.path -ne $row[0].card) })) {
            $path=$target.path
            Assert-L12RetentionPath $Root $path
            $parent=$item.path
            if ($path -ieq $row[0].card -and (Split-Path $path -Parent) -ine $item.path) {
                $bound=@(Get-L12PackageIndex $Root | Where-Object path -EQ $item.path)
                if ($bound.Count -ne 1 -or $bound[0].hash -cne $item.hash -or $bound[0].card -ine $path -or
                    !(Test-L12SingleReleaseBatch $Root $bound[0])) { throw 'Batch card ownership changed' }
                $rechecked=Get-L12RetirablePair $Root $bound[0] $cutoff $protected $Ancestors
                if (!$rechecked -or ($rechecked|ConvertTo-Json -Compress) -cne ($item|ConvertTo-Json -Compress)) {
                    throw 'Batch master or evidence changed'
                }
                $parent=Split-Path $item.path -Parent
            }
            if ($path -ieq $row[0].app) {
                # A session opened while the first file was processed pins both ends.
                $pins=Get-L12RetentionProtection $Root @(Get-L12PackageIndex $Root) $Required $Pending
                if ($pins.Contains($item.commit)) { throw 'Release pinned during retirement' }
            }
            if ((Resolve-Path -LiteralPath $path).Path -ine $path -or (Split-Path $path -Parent) -ine $parent -or
                $path -notin @($row[0].app,$row[0].card) -or (Get-Item -LiteralPath $path -Force).LinkType -or
                (Get-FileHash -LiteralPath $row[0].manifest).Hash -cne $item.hash -or
                (Get-FileHash -LiteralPath $path).Hash -ine $target.sha256 -or
                !(Test-L12RetentionAge $Root $row[0] $cutoff) -or !(Test-L12RetentionIdle $row[0])) { throw 'Unsafe or changed archive' }
            @{at=[datetimeoffset]::UtcNow;state='intent';target=$target} | ConvertTo-Json -Compress | Add-Content -LiteralPath $Log
            Remove-Item -LiteralPath $path -ErrorAction Stop
            if (Test-Path -LiteralPath $path) { throw 'Archive still present' }
            @{at=[datetimeoffset]::UtcNow;state='removed';target=$target} | ConvertTo-Json -Compress | Add-Content -LiteralPath $Log
        }
        $now
    }
    $null=Get-L12RetentionProtection $Root @(Get-L12PackageIndex $Root) $Required $Pending
}

# Standalone local maintenance uses two public readbacks. No deployment credentials.
function Get-L12LiveVersions {
    foreach ($url in @('https://legion-12.com/health','https://legion-12.com/testrun/health')) {
        $state=Invoke-RestMethod -Uri $url -Method Get -TimeoutSec 12 -MaximumRedirection 0
        if ($state.status -cne 'ok' -or $state.maintenance -isnot [bool] -or $state.maintenance -or
            $state.serverVersion -isnot [string] -or $state.serverVersion -cnotmatch '^[a-f0-9]{40}$') {
            throw 'Live state uncertain or maintenance'
        }
        $state.serverVersion
    }
}
function Assert-L12LivePins([string[]]$Required) {
    $live=@(Get-L12LiveVersions)
    if ($live.Count -ne 2 -or $live[0] -cne $Required[0] -or $live[1] -cne $Required[1]) { throw 'Live pin mismatch' }
}
function Get-L12AutomaticPins([string]$Root) {
    $live=@(Get-L12LiveVersions)
    $rollback=@(Get-L12PackageIndex $Root | Where-Object id -CEQ $live[0] |
        ForEach-Object { $_.meta.releaseBaseCommit } | Sort-Object -Unique)
    if ($rollback.Count -ne 1 -or $rollback[0] -cnotmatch '^[a-f0-9]{40}$' -or $rollback[0] -eq $live[0]) {
        throw 'Ambiguous rollback. Retain packages until an explicit verified rollback is supplied.'
    }
    $live+$rollback
}
function Test-L12RetentionDue([string]$Root,[long]$FreeBytes) {
    if ($FreeBytes -lt 40GB) { return $true }
    $dir="$Root\artifacts\local-retirement"
    if (!(Test-Path -LiteralPath $dir)) { return $true }
    Assert-L12RetentionPath $Root $dir
    foreach ($file in Get-ChildItem -LiteralPath $dir -Filter '*.jsonl' -File -Force |
        Where-Object LastWriteTimeUtc -GT ([datetime]::UtcNow.AddDays(-7)) | Sort-Object LastWriteTimeUtc -Descending) {
        Assert-L12RetentionPath $Root $file.FullName
        if ($file.Length -gt 8MB) { continue }
        try {
            $last=Get-Content -LiteralPath $file.FullName -Tail 1 | ConvertFrom-Json
            if ($last.state -ceq 'complete' -and $last.scope -ceq 'All' -and $last.applied -is [bool] -and $last.applied) { return $false }
        } catch { continue }
    }
    return $true
}
