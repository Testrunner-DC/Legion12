# ST-04/09. Opt-in, owner-attested groups only. No age/extension-based discovery.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Manifest,
    [string]$ExpectedDigest,
    [switch]$Apply
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../ops/windows/L12GeneratedStorage.ps1"
. "$PSScriptRoot/lib/l12-build-retirement.ps1"

function Get-L12EvidenceHash([string]$Path) {
    Assert-L12PlainTestPath $Path
    $file=Get-Item -LiteralPath $Path -Force
    if ($file.PSIsContainer -or $file.LinkType -or ($file.Attributes -band 1024)) { throw 'linked-or-invalid-file' }
    $stream=[IO.File]::Open($Path,'Open','Read','None')
    try { return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
    finally { $stream.Dispose() }
}

function Read-L12EvidenceDocument([string]$Path) {
    Assert-L12PlainTestPath $Path
    if ((Get-Item -LiteralPath $Path).Length -gt 1MB) { throw 'large-manifest' }
    $null=Get-L12EvidenceHash $Path
    Get-Content -LiteralPath $Path -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
}

function Get-L12EvidencePlan([string]$Base,[string]$Manifest) {
    $kinds=@{
        capture=@(7,'\.(png|webp|jpg|jpeg|mp4|webm)$')
        acceptance=@(30,'\.(png|webp|jpg|jpeg|mp4|webm)$')
        summary=@(90,'\.(json|log|txt|trx|sha256)$')
        reproduction=@(30,'\.(json|log|txt|trx|png|webm)$')
        synthetic=@(7,'\.db(-wal|-shm)?$')
        browser=@(1,'\.(cache|tmp|bin|dat)$')
    }
    Assert-L12PlainTestPath $Manifest
    if ((Get-Item -LiteralPath $Manifest).Length -gt 1MB) { throw 'large-manifest' }
    $digest=Get-L12EvidenceHash $Manifest
    $doc=Read-L12EvidenceDocument $Manifest
    $name=[IO.Path]::GetFileNameWithoutExtension($Manifest)
    $kind=$doc.kind
    if ($doc.schema -ne 1 -or $kind -isnot [string] -or !$kinds.ContainsKey($kind) -or $doc.group -isnot [string] -or $doc.group -cne $name -or
        $doc.owner -isnot [string] -or $doc.owner -cnotmatch '^[a-zA-Z0-9_.-]{1,80}$' -or $doc.status -isnot [string] -or $doc.status -cne 'closed' -or
        $doc.disposable -isnot [bool] -or !$doc.disposable -or $doc.protected -isnot [bool] -or $doc.protected -or
        $doc.files -isnot [array] -or $doc.files.Count -lt 1 -or $doc.files.Count -gt 2048) { throw 'missing-closure-or-protection' }
    $closed=([DateTimeOffset]$doc.closedUtc).UtcDateTime
    if ($closed -gt [DateTime]::UtcNow -or $closed.Year -lt 2026) { throw 'invalid-close-date' }
    $folder=Join-Path $Base "groups\$name"
    $relative=$doc['testRun']
    if ($kind -eq 'synthetic') {
        # Failed real tests require independent evidence outside their database
        # tree. A stopped process, a missing receipt or a successful rerun alone
        # does not establish that the surviving database is disposable.
        if ($relative -isnot [string] -or $relative -cnotmatch '^test-[0-9a-f]{32}$' -or
            $doc.syntheticOnly -isnot [bool] -or !$doc.syntheticOnly -or $doc.reproduced -isnot [bool] -or !$doc.reproduced) {
            throw 'unverified-failure'
        }
        $cache=Join-Path (Split-Path (Split-Path $Base -Parent) -Parent) 'cache\primary'
        $folder=Join-Path $cache "test-temp\$relative"
        $receipt=Join-Path $cache "test-evidence\$relative\receipt.json"
        $r=Read-L12EvidenceDocument $receipt
        if ($r.schema -ne 1 -or $r.status -cne 'retained' -or $r.runId -cne $relative -or
            $r.temporaryPath -ine $folder -or !$r.completedAtUtc -or ([DateTimeOffset]$r.completedAtUtc).UtcDateTime -gt $closed -or
            (Get-L12EvidenceHash $receipt) -cne $doc.receiptSha256) { throw 'unverified-receipt' }
        if ($r.ContainsKey('ownerPid') -and (Get-Process -Id $r.ownerPid -ErrorAction SilentlyContinue)) { throw 'owner-still-running' }
        $proof=Join-Path $Base "preserved\$name.json"
        if ((Get-L12EvidenceHash $proof) -cne $doc.proofSha256) { throw 'missing-reproduction' }
        $sample=Read-L12EvidenceDocument $proof
        if ($sample.runId -cne $relative -or $sample.commit -cnotmatch '^[a-f0-9]{40}$' -or
            $sample.reproduction -isnot [string] -or [string]::IsNullOrWhiteSpace($sample.reproduction) -or
            $sample.issue -isnot [string] -or [string]::IsNullOrWhiteSpace($sample.issue)) { throw 'unbound-reproduction' }
    }
    $null=Assert-L12GeneratedPath $folder
    Assert-L12PlainTestPath $folder
    foreach ($ancestor in @($Base,(Split-Path $Manifest -Parent),(Split-Path $folder -Parent))) {
        if (@(Get-ChildItem -LiteralPath $ancestor -Force|Where-Object Name -Match '^(\.?keep|\.?pinned|active|failed|failure|lease|hold)(\.|$)|\.(lock|lease|pid)$').Count) { throw 'protected-owner' }
    }
    $tree=@(Get-L12PlainTestTree $folder)
    $actual=@($tree|Where-Object {!$_.PSIsContainer})
    if ($actual.Count -ne $doc.files.Count -or $tree.Count -gt 4096) { throw 'changed-inventory' }
    $observed=@{}
    foreach ($item in $tree) {
        if ($item.Name -match '^(\.?keep|\.?pinned|active|failed|failure|lease|hold|\.git|owner|receipt|backup|original|unique)(\.|$)|\.(lock|lease|pid)$') { throw 'protected-child' }
        if ($item.PSIsContainer) { continue }
        $key=[IO.Path]::GetRelativePath($folder,$item.FullName)
        if ($item.Name -notmatch $kinds[$kind][1] -or $item.LinkType -or $observed.ContainsKey($key) -or
            $item.Name -match '^(platform|matches)\.db') { throw 'unexpected-entry' }
        $observed[$key]=$item
    }
    $bytes=0L
    $files=foreach ($entry in $doc.files) {
        if ($entry.path -isnot [string] -or !$observed.ContainsKey($entry.path)) { throw 'missing-or-duplicate' }
        $item=$observed[$entry.path]
        $observed.Remove($entry.path)
        if ($entry.sha256 -isnot [string] -or $entry.sha256 -cnotmatch '^[0-9A-F]{64}$' -or
            $entry.sha256 -cne (Get-L12EvidenceHash $item.FullName)) { throw 'changed-content' }
        $bytes+=$item.Length
        if ($bytes -gt 2GB) { throw 'group-too-large' }
        @{path=$item.FullName;sha=$entry.sha256;length=$item.Length}
    }
    $age=$kinds[$kind][0]
    $latest=(@($closed,(Get-Item -LiteralPath $folder).LastWriteTimeUtc)+@($tree.LastWriteTimeUtc)|Sort-Object -Descending)[0]
    if ((Get-L12EvidenceHash $Manifest) -cne $digest) { throw 'manifest-changed' }
    return @{group=$name;digest=$digest;kind=$kind;days=$age;folder=$folder;files=@($files);bytes=$bytes;
             eligible=($latest.AddDays($age) -le [DateTime]::UtcNow);eligibleUtc=$latest.AddDays($age)}
}

$Manifest=[IO.Path]::GetFullPath($Manifest)
$base=Split-Path (Split-Path $Manifest -Parent) -Parent
if ($base -notmatch '^D:\\GPT\\Legion12(?:\\cache\\primary\\[a-z0-9_-]+\\build-fixture-[a-f0-9]{32})?\\artifacts\\evidence-retention$' -or
    [IO.Path]::GetRelativePath($base,$Manifest) -cnotmatch '^manifests\\group-[a-f0-9]{32}\.json$') { throw 'unapproved-manifest-path' }
$null=Assert-L12GeneratedPath $base
$plan=Get-L12EvidencePlan $base $Manifest
$summary=[ordered]@{group=$plan.group;kind=$plan.kind;days=$plan.days;digest=$plan.digest;eligibleUtc=$plan.eligibleUtc;
    logicalBytes=$plan.bytes;state=if ($plan.eligible) {'review'} else {'retain'};removed=0}
if (!$Apply) { return [pscustomobject]$summary }
if (!$plan.eligible -or $ExpectedDigest -cne $plan.digest) { throw 'recent-or-unreviewed' }
$lock=Join-Path $base 'evidence.mutex'
Assert-L12PlainTestPath $lock
$handle=[IO.File]::Open($lock,'OpenOrCreate','ReadWrite','None')
try {
    Assert-L12BuildIdle $plan.folder
    $fresh=Get-L12EvidencePlan $base $Manifest
    $holdFolders=@($base,(Split-Path $Manifest -Parent),(Split-Path $fresh.folder -Parent),$fresh.folder)
    if ($fresh.digest -cne $ExpectedDigest -or !$fresh.eligible) { throw 'changed-on-review' }
    $log=Join-Path $base "$($fresh.group).jsonl"
    Assert-L12PlainTestPath $log
    $stream=[IO.File]::Open($log,'CreateNew','Write','None')
    try {
        foreach ($item in $fresh.files) {
            foreach ($dir in $holdFolders) {
                Assert-L12PlainTestPath $dir
                if (@(Get-ChildItem -LiteralPath $dir -Force|Where-Object Name -Match '^(\.?keep|\.?pinned|active|failed|failure|lease|hold)(\.|$)|\.(lock|lease|pid)$').Count) { throw 'late-hold' }
            }
            if (!(($item.path).StartsWith("$($fresh.folder)\",[StringComparison]::OrdinalIgnoreCase)) -or
                $item.sha -cne (Get-L12EvidenceHash $item.path)) { throw 'changed-after-review' }
            $line=@{intent=$item.path;bytes=$item.length;hash=$item.sha;manifest=$ExpectedDigest;at=[DateTime]::UtcNow}|ConvertTo-Json -Compress
            $stream.Write([Text.Encoding]::UTF8.GetBytes($line+[Environment]::NewLine))
            $stream.Flush($true)
            Remove-Item -LiteralPath $item.path -ErrorAction Stop
            $summary.removed+=$item.length
        }
        $summary.state='retired'
        $stream.Write([Text.Encoding]::UTF8.GetBytes(($summary|ConvertTo-Json -Compress)+[Environment]::NewLine))
        $stream.Flush($true)
    } finally { $stream.Dispose() }
    [pscustomobject]$summary
} finally { $handle.Dispose() }
