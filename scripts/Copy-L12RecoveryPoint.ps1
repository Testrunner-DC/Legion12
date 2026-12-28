#requires -Version 7.4
# Copy a verified staged group to the active NAS only. No release, registration
# for retirement, remote mutation, removal or overwrite (including on retries).
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{64}$')][string]$ExpectedSha256,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{64}$')][string]$ProofSha256,
    [Parameter(Mandatory)][long]$ExpectedBytes,
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot '../ops/windows/L12GeneratedStorage.ps1')

function Assert-RecoveryItem([string]$Path, [bool]$Directory) {
    $item = Get-Item -LiteralPath $Path -Force
    if ($item.PSIsContainer -ne $Directory -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (!$Directory -and $item.LinkType)) { throw 'Unexpected file type or link' }
    return $item
}

function Confirm-RecoveryPart([string]$Path, [long]$Length, [string]$Digest) {
    $item = Assert-RecoveryItem $Path $false
    if ($item.Length -ne $Length -or (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ine $Digest) {
        throw 'Recovery file does not match trusted inventory'
    }
}

$full = [IO.Path]::GetFullPath($Archive)
if ($full -ine (Assert-L12GeneratedPath $full) -or
    !$full.StartsWith('D:\GPT\Legion12\artifacts\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid staging root' }
$name = [IO.Path]::GetFileName($full)
if ($name -cnotmatch '^runtime-before-[0-9a-f]{12}-(\d{8}T\d{6}Z)\.tar\.gz$' -or
    $ExpectedBytes -le 0 -or $ExpectedBytes -gt 6GB) { throw 'Unexpected source' }
$instant = [datetime]::ParseExact($Matches[1], "yyyyMMdd'T'HHmmss'Z'", [cultureinfo]::InvariantCulture,
    [Globalization.DateTimeStyles]::AssumeUniversal -bor [Globalization.DateTimeStyles]::AdjustToUniversal)
$ExpectedSha256 = $ExpectedSha256.ToLowerInvariant()
$proofSize = (Assert-RecoveryItem "$full.proof.json" $false).Length
if ($proofSize -lt 2 -or $proofSize -gt 1MB) { throw 'Invalid proof size' }
$checksum = [Text.Encoding]::ASCII.GetBytes($ExpectedSha256 + '  ' + $name + [char]10)
$files = @(
    @{suffix='.sha256'; bytes=$checksum.Length; digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($checksum))}
    @{suffix='.proof.json'; bytes=$proofSize; digest=$ProofSha256}
    @{suffix=''; bytes=$ExpectedBytes; digest=$ExpectedSha256}
)
foreach ($part in $files) { Confirm-RecoveryPart ($full+$part.suffix) $part.bytes $part.digest }
$proof = Get-Content -LiteralPath "$full.proof.json" -Raw | ConvertFrom-Json -AsHashtable
if ($proof.schema -ne 1 -or $proof.verified -isnot [bool] -or !$proof.verified -or
    $proof.backupSha256 -cne $ExpectedSha256 -or $proof.sqliteQuickCheck -cne 'ok' -or
    $proof.schemaAnchorsVerified -isnot [bool] -or !$proof.schemaAnchorsVerified -or
    $proof.latestDatabaseAndWalEqualBackup -isnot [bool] -or !$proof.latestDatabaseAndWalEqualBackup -or
    $proof.databaseWalFingerprintSha256 -cnotmatch '^[0-9a-f]{64}$') { throw 'Missing stopped-runtime proof' }
& tar.exe -tzf $full > $null 2>&1
if ($LASTEXITCODE) { throw 'Unreadable staged package' }

$group = 'pinned-' + $instant.ToString('yyyyMMddTHHmmssZ') + '-' + $ExpectedSha256.Substring(0,16)
if (!$Apply) { return [pscustomobject]@{mode='preview'; group=$group; bytes=$ExpectedBytes} }
$policy = Get-Content -LiteralPath 'D:/GPT/Legion12/artifacts/nas-storage/active-policy.json' -Raw | ConvertFrom-Json
if ($policy.schema -ne 1 -or $policy.status -cne 'active' -or $policy.destinationRoot -isnot [string] -or
    $policy.destinationRoot -notmatch '^\\\\[^\\?./:]+\\[^\\/:]+(\\[^\\/:]+)*\\Legion12-ColdStorage$' -or
    $policy.destinationRoot -match '\\\.\.?([\\]|$)') { throw 'Inactive or unexpected policy' }
$base = Join-Path $policy.destinationRoot 'formal-server-backups'
$destination = Join-Path $base $group
foreach ($parent in @($policy.destinationRoot, $base)) { $null = Assert-RecoveryItem $parent $true }
if (Test-Path -LiteralPath $destination) {
    $null = Assert-RecoveryItem $destination $true
    if (@(Get-ChildItem -LiteralPath $destination -Force).Count -ne 3) { throw 'Preserve incomplete or unexpected group' }
    $mode = 'existing'
} else {
    $null = New-Item -Path $destination -ItemType Directory -ErrorAction Stop
    $mode = 'copied'
}
foreach ($part in $files) {
    $null = Assert-RecoveryItem $destination $true
    $target = Join-Path $destination ($name + $part.suffix)
    if ($mode -eq 'copied') { [IO.File]::Copy(($full + $part.suffix), $target, $false) }
    Confirm-RecoveryPart $target $part.bytes $part.digest
}
[pscustomobject]@{schema=1; mode=$mode; group=$group; archive=$name; bytes=$ExpectedBytes; sha256=$ExpectedSha256
    proofSha256=$ProofSha256; checkedUtc=[DateTimeOffset]::UtcNow.ToString('o'); removalAuthorized=$false}
