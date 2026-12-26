# STORE-02G. Shared artwork never enters the copy or removal set.
. "$PSScriptRoot/l12-package-retirement.ps1"

function Get-L12HistoricalPrograms {
    param([string]$Root,$Ancestors,$Protected,[datetime]$Cutoff)
    $base=Join-Path $Root 'artifacts/deploy'
    Assert-L12RetentionPath $Root $base
    $refs=@{}
    $batches=@($base)
    $cache=Join-Path $Root 'cache/primary/release'
    if (Test-Path -LiteralPath $cache) {
        Assert-L12RetentionPath $Root $cache
        $batches+=@(Get-ChildItem -LiteralPath $cache -Directory -Force | ForEach-Object FullName)
    }
    $rows=@(foreach ($batch in $batches) {
        Assert-L12RetentionPath $Root $batch
        foreach ($dir in Get-ChildItem -LiteralPath $batch -Directory -Force) {
            $id=$dir.Name
            if ($id -cnotmatch '^[a-f0-9]{40}$') { continue }
            $path=$dir.FullName
            Assert-L12RetentionPath $Root $path
            $manifest="$path\l12-release-$id.json"
            if (!(Test-Path -LiteralPath $manifest)) { continue }
            Assert-L12RetentionPath $Root $manifest
            $m=Read-L12RetentionJson $manifest
            foreach ($ref in @($m.releaseArchive,$m.cardAssetsArchive)) {
                if ($ref -isnot [string] -or ![IO.Path]::IsPathFullyQualified($ref)) { throw 'Unbound manifest' }
                $full=[IO.Path]::GetFullPath($ref)
                $refs[$full]=1+[int]$refs[$full]
            }
            if ($batch -ine $base -or $m.schema -isnot [long] -or $m.schema -ne 3 -or $m.commit -cne $id -or
                $m.cardAssetsHash -cnotmatch '^[a-f0-9]{64}$' -or $m.releaseSha256 -cnotmatch '^[a-f0-9]{64}$' -or
                $m.cardAssetsSha256 -cnotmatch '^[a-f0-9]{64}$' -or !$m.generatedAt) { continue }
            $app="$path\l12-release-$id.tar.gz"
            $card="$base\l12-card-assets-$($m.cardAssetsHash).tar.gz"
            if ($m.releaseArchive -ine $app -or $m.cardAssetsArchive -ine $card -or
                !(Test-Path -LiteralPath $app -PathType Leaf) -or !(Test-Path -LiteralPath $card -PathType Leaf)) { continue }
            Assert-L12RetentionPath $Root $app
            Assert-L12RetentionPath $Root $card
            [pscustomobject]@{id=$id;app=$app;card=$card;path=$path;manifest=$manifest
                date=([datetimeoffset]$m.generatedAt).UtcDateTime;sha256=$m.releaseSha256;cardSha256=$m.cardAssetsSha256
                hash=(Get-FileHash -LiteralPath $manifest).Hash;bytes=(Get-Item -LiteralPath $app).Length}
        }
    })
    if (Get-ChildItem -LiteralPath $base -Force | Where-Object Name -Match '^(PINNED|FAILED|FAILURE|\.keep|ACTIVE|LEASE|pending)(\.|$)|\.lock$') { return }
    # Newer incomplete groups must never displace the last two restorable versions.
    $ordered=@($rows | Sort-Object date -Descending)
    $recent=[Collections.Generic.HashSet[string]]::new()
    $cards=@{}
    foreach ($row in $ordered) {
        if (!$cards.ContainsKey($row.card)) { $cards[$row.card]=(Get-FileHash -LiteralPath $row.card).Hash }
        if ($cards[$row.card] -ine $row.cardSha256 -or $refs[$row.app] -ne 1 -or
            (Get-FileHash -LiteralPath $row.app).Hash -ine $row.sha256) { continue }
        [void]$recent.Add($row.id)
        if ($recent.Count -eq 2) { break }
    }
    if ($recent.Count -lt 2) { return }
    foreach ($row in ($ordered | Select-Object -Skip 2 | Sort-Object date)) {
        if ($recent.Contains($row.id)) { continue }
        $id=$row.id
        if ($row.date -ge $Cutoff -or $row.bytes -le 0 -or !$Ancestors.Contains($id) -or $Protected.Contains($id) -or
            $refs[$row.app] -ne 1 -or (Test-Path -LiteralPath "$base\verification-evidence\$id")) { continue }
        $dir=Get-Item -LiteralPath $row.path -Force
        if ($dir.LastWriteTimeUtc -ge $Cutoff) { continue }
        $unexpected=@(Get-ChildItem -LiteralPath $row.path -Force | Where-Object {
            $_.PSIsContainer -or $_.LinkType -or ($_.Attributes -band 1024) -or $_.LastWriteTimeUtc -ge $Cutoff -or
            ($_.FullName -ieq $row.app -and $_.IsReadOnly) -or
            ($_.FullName -notin @($row.app,$row.manifest) -and $_.Name -cne 'generatedPlayerRelease.ts' -and
                $_.Name -cnotmatch "^player-release-[a-f0-9]{40}-$id\.json$")
        })
        if (!$unexpected.Count) { $row }
    }
}

function Test-L12HistoricalDigest {
    param($Row)
    (Get-FileHash -LiteralPath $Row.manifest -ErrorAction Stop).Hash -ceq $Row.hash -and
        (Get-FileHash -LiteralPath $Row.app -ErrorAction Stop).Hash -ieq $Row.sha256 -and
        (Get-FileHash -LiteralPath $Row.card -ErrorAction Stop).Hash -ieq $Row.cardSha256
}

function Assert-L12HistoricalBudget {
    param([string]$Folder,[long]$Additional)
    if ($Additional -lt 0) { throw 'Invalid size' }
    $used=0L
    foreach ($f in Get-ChildItem -LiteralPath $Folder -Force -ErrorAction Stop) {
        if ($f.PSIsContainer -or $f.LinkType -or ($f.Attributes -band 1024) -or
            $f.Name -cnotmatch '^(PINNED|[a-f0-9]{40}\.(tar\.gz|json))$') { throw 'Unexpected cold entry' }
        $used+=$f.Length
    }
    if ($used -gt 8GB -or $Additional -gt (8GB-$used)) { throw 'Pinned history budget exceeded' }
}

function Assert-L12HistoricalArchive {
    param([string]$Path,[string]$Expected,[long]$Bytes)
    if ((Get-Item -LiteralPath $Path -Force).Length -ne $Bytes -or
        (Get-FileHash -LiteralPath $Path -ErrorAction Stop).Hash -ine $Expected) { throw 'Archive digest mismatch' }
    $names=@(& "$env:SystemRoot\System32\tar.exe" -tzf $Path)
    if ($LASTEXITCODE -or !$names.Count) { throw 'Archive unreadable' }
}
