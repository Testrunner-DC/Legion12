# STORE-02G. Run from an idle, verified checkout. Preview and copy never remove local files.
[CmdletBinding()]
param([ValidateSet('Preview','Copy','Retire')][string]$Mode='Preview',[string[]]$PendingCommits=@(),[string[]]$OnlyCommits=@())
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/../ops/windows/L12GeneratedStorage.ps1"
. "$PSScriptRoot/lib/l12-historical-program.ps1"
$root='D:\GPT\Legion12'
$repo=[IO.Path]::GetFullPath("$PSScriptRoot\..")
Assert-L12RetentionPath $root $repo
if ([IO.Path]::GetFullPath((git -C $repo rev-parse --show-toplevel)) -ine $repo) { throw 'Wrong checkout' }
$head=git -C $repo rev-parse HEAD
$main=git -C $repo rev-parse origin/main
$required=@(Get-L12AutomaticPins $root)
$pending=@($PendingCommits)+@($head,$main)
$ancestors=[Collections.Generic.HashSet[string]]::new([string[]]@(git -C $repo rev-list $required[0]))
if ($LASTEXITCODE -or !$ancestors.Contains($required[2])) { throw 'Unverified production history' }
$ancestors.IntersectWith([string[]]@(git -C $repo rev-list $main))
if ($LASTEXITCODE -or !$ancestors.Count) { throw 'Unverified main history' }
$cutoff=[datetime]::UtcNow.AddDays(-30)
$policyPath="$root\artifacts\nas-storage\active-policy.json"
function Get-L12PinnedHistoryRoot {
    Assert-L12RetentionPath $root $policyPath
    $policy=Read-L12RetentionJson $policyPath
    if ($policy.status -cne 'active' -or $policy.schema -ne 1 -or
        $policy.destinationRoot -cne '\\SmartStorage\我的文档-2405002358\Legion12-ColdStorage') { throw 'Inactive or changed NAS policy' }
    $nas=$policy.destinationRoot
    foreach ($part in @((Split-Path $nas -Parent),$nas)) {
        $item=Get-Item -LiteralPath $part -Force
        if (!$item.PSIsContainer -or ($item.Attributes -band 1024)) { throw 'Unsafe NAS path' }
    }
    $folder=Join-Path $nas 'pinned-historical-programs'
    if (Test-Path -LiteralPath $folder) {
        $item=Get-Item -LiteralPath $folder -Force
        if (!$item.PSIsContainer -or ($item.Attributes -band 1024)) { throw 'Unsafe NAS folder' }
        $pin=Get-Item -LiteralPath "$folder\PINNED" -Force
        if ($pin.PSIsContainer -or $pin.LinkType -or ($pin.Attributes -band 1024) -or $pin.Length -gt 100 -or
            (Get-Content -LiteralPath $pin.FullName -Raw).Trim() -cne 'L12-STORE-02G') { throw 'Missing history pin' }
    }
    $folder
}
function Get-L12ProgramCandidates {
    $pins=Get-L12RetentionProtection $root @(Get-L12PackageIndex $root) $required $pending
    Get-L12HistoricalPrograms $root $ancestors $pins $cutoff
}
function Write-L12ProgramLog($Row,[string]$State) {
    [ordered]@{utc=[datetimeoffset]::UtcNow;state=$State;id=$Row.id;sha256=$Row.sha256;bytes=$Row.bytes
        source=$Row.app;manifest=$Row.hash;cold=$archive;index=$index;required=$required;head=$head} |
        ConvertTo-Json -Compress | Add-Content -LiteralPath $log -Encoding utf8NoBOM
}
function Wait-L12HistoryIdle($Row) {
    $limit=[datetime]::UtcNow.AddMinutes(3)
    while (!(Test-L12RetentionIdle $Row)) {
        if ([datetime]::UtcNow -ge $limit) { throw 'Release busy or unknown' }
        Start-Sleep -Seconds 4
    }
}
$folder=Get-L12PinnedHistoryRoot
$pinLease=$null
$guard=$null
try {
    if ($Mode -ne 'Preview') {
        $output="$root\artifacts\local-retirement"
        $null=Assert-L12GeneratedPath $output
        Assert-L12RetentionPath $root $output
        $lock="$output\run.lock"
        if (Test-Path -LiteralPath $lock) { Assert-L12RetentionPath $root $lock }
        $guard=[IO.File]::Open($lock,'OpenOrCreate','ReadWrite','None')
        $log=Join-Path $output ("history-$Mode-"+[guid]::NewGuid().ToString('N')+'.jsonl')
        $null=Assert-L12GeneratedPath $log
        $null=New-Item -ItemType File -Path $log
        Write-Host "Log $log"
        if ($Mode -eq 'Copy' -and !(Test-Path -LiteralPath $folder)) {
            $null=New-Item -ItemType Directory -Path $folder
            if ((Get-Item -LiteralPath $folder -Force).Attributes -band 1024) { throw 'Unsafe NAS directory' }
            $null=New-Item -ItemType File -Path "$folder\PINNED" -Value 'L12-STORE-02G'
        }
        if ((Get-L12PinnedHistoryRoot) -cne $folder -or !(Test-Path -LiteralPath $folder)) { throw 'No cold store' }
    }
    if ($Mode -ne 'Preview') {
        $pinLease=[IO.File]::Open("$folder\PINNED",'Open','Read','Read')
        if ((Get-L12PinnedHistoryRoot) -cne $folder) { throw 'Changed NAS pin' }
    }
    $plan=@(Get-L12ProgramCandidates)
    foreach ($row in $plan) {
        $id=$row.id
        if ($OnlyCommits.Count -and $id -cnotin $OnlyCommits) { continue }
        $archive=Join-Path $folder "$id.tar.gz"
        $index=Join-Path $folder "$id.json"
        if ($Mode -eq 'Retire' -and !(Test-Path -LiteralPath $index)) { continue }
        Wait-L12HistoryIdle $row
        if (!(Test-L12HistoricalDigest $row)) { continue }
        $record=[ordered]@{schema=1;pinned=$true;commit=$id;source=$row.app;sha256=$row.sha256;bytes=$row.bytes
            card=$row.card;cardSha256=$row.cardSha256;manifest=$row.manifest;manifestSha256=$row.hash;archive=$archive}
        $json=$record | ConvertTo-Json -Compress
        if ($Mode -eq 'Preview') { [pscustomobject]$record; continue }
        if ((Get-L12PinnedHistoryRoot) -cne $folder) { throw 'Policy changed' }
        $addition=0L
        if (!(Test-Path -LiteralPath $archive)) { $addition=$row.bytes }
        if (!(Test-Path -LiteralPath $index)) { $addition+=4096 }
        Assert-L12HistoricalBudget $folder $addition
        if ($Mode -eq 'Copy' -and !(Test-Path -LiteralPath $archive)) {
            if (Test-Path -LiteralPath $index) { throw 'Missing indexed archive' }
            $source=[IO.File]::Open($row.app,'Open','Read','None')
            try {
                $dest=[IO.File]::Open($archive,'CreateNew','Write','None')
                try { $source.CopyTo($dest,1MB);$dest.Flush($true) } finally { $dest.Dispose() }
            } finally { $source.Dispose() }
        }
        # Readers are allowed for tar and hash checks. Hold both files against changes through removal.
        $lease=[IO.File]::Open($archive,'Open','Read','Read')
        try {
            Assert-L12HistoricalArchive $archive $row.sha256 $row.bytes
            if ($Mode -eq 'Copy' -and !(Test-Path -LiteralPath $index)) {
                if ([Text.Encoding]::UTF8.GetByteCount($json) -gt 4096) { throw 'Oversized recovery record' }
                $null=New-Item -ItemType File -Path $index -Value $json
            }
            $indexLease=[IO.File]::Open($index,'Open','Read','Read')
            try {
                if ((Get-Content -LiteralPath $index -Raw -Encoding utf8) -cne $json) { throw 'Recovery record mismatch' }
                Assert-L12HistoricalBudget $folder 0
                if ($Mode -eq 'Copy') { Write-L12ProgramLog $row 'verified'; Write-Host "Verified $id"; continue }
                Wait-L12HistoryIdle $row
                Assert-L12LivePins $required
                $fresh=@(Get-L12ProgramCandidates | Where-Object id -CEQ $id)
                if ($fresh.Count -ne 1 -or ($row|ConvertTo-Json -Compress) -cne ($fresh[0]|ConvertTo-Json -Compress) -or
                    !(Test-L12RetentionIdle $row) -or !(Test-L12HistoricalDigest $row) -or
                    (Get-L12PinnedHistoryRoot) -cne $folder -or
                    (Resolve-Path -LiteralPath $row.app).Path -ine "$root\artifacts\deploy\$id\l12-release-$id.tar.gz") { throw 'Changed or in use' }
                if ((git -C $repo rev-parse HEAD) -cne $head -or (git -C $repo rev-parse origin/main) -cne $main -or
                    !(Test-Path -LiteralPath "$folder\PINNED" -PathType Leaf)) { throw 'Changed HEAD or NAS pin' }
                $original=Get-Item -LiteralPath $row.app -Force
                $source=[IO.File]::Open($row.app,'Open','Read','None')
                try {
                    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($source)) -ine $row.sha256) { throw 'Changed source' }
                    Write-L12ProgramLog $row 'intent'
                } finally { $source.Dispose() }
                Assert-L12RetentionPath $root $row.app
                $now=Get-Item -LiteralPath $row.app -Force
                if ($now.LinkType -or $now.IsReadOnly -or $now.Length -ne $row.bytes -or
                    $now.LastWriteTimeUtc -ne $original.LastWriteTimeUtc -or $now.CreationTimeUtc -ne $original.CreationTimeUtc -or
                    (Resolve-Path -LiteralPath $row.app).Path -ine "$root\artifacts\deploy\$id\l12-release-$id.tar.gz") { throw 'Changed source path' }
                Remove-Item -LiteralPath $row.app -ErrorAction Stop
                if (Test-Path -LiteralPath $row.app) { throw 'Removal failed' }
                Write-L12ProgramLog $row 'retired'
                Write-Host "Retired $id"
            } finally { $indexLease.Dispose() }
        } finally { $lease.Dispose() }
    }
} finally { if ($pinLease) { $pinLease.Dispose() }; if ($guard) { $guard.Dispose() } }
