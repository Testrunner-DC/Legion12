#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Cache,
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{64}$')][string]$AssetVersion,
    [switch]$IndependentCopy
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'L12GeneratedStorage.ps1')
. (Join-Path $PSScriptRoot '../../scripts/lib/l12-test-storage.ps1')

function Get-StreamDigest([IO.Stream]$Stream) {
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Stream)).ToLowerInvariant()
}

# The publication version alone does not cover the bytes of both metadata files.
# Bind every relative name and file digest, using the exact order written to tar.
function Get-CardInputs([string]$Root) {
    $files = [Collections.Generic.SortedDictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($item in Get-L12PlainTestTree $Root) {
        if ($item.PSIsContainer) { continue }
        $name = [IO.Path]::GetRelativePath($Root, $item.FullName).Replace('\','/')
        if ($name -cnotmatch '^(card-assets\.(manifest|preload)\.json|cards/[A-Za-z0-9_./-]+)$' -or
            $name.Contains('..')) { throw "Unexpected card input: $name" }
        $stream = $item.OpenRead()
        try { $files.Add($name,(Get-StreamDigest $stream)) } finally { $stream.Dispose() }
    }
    if (-not $files.ContainsKey('card-assets.manifest.json') -or
        -not $files.ContainsKey('card-assets.preload.json') -or $files.Count -lt 3) { throw 'Incomplete card input' }
    $manifest = Get-Content -LiteralPath (Join-Path $Root 'card-assets.manifest.json') -Raw | ConvertFrom-Json
    if ($manifest.assetVersion -cne $AssetVersion) { throw 'Card asset version changed' }
    return $files
}

function Write-CardTar([string]$Path, $Files) {
    $output = [IO.File]::Open($Path, 'CreateNew', 'Write', 'None')
    try {
        $gzip = [IO.Compression.GZipStream]::new($output,[IO.Compression.CompressionLevel]::Fastest,$true)
        try {
            $writer = [System.Formats.Tar.TarWriter]::new($gzip,[System.Formats.Tar.TarEntryFormat]::Ustar,$true)
            try {
                foreach ($name in $Files.Keys) {
                    $file = Join-Path $Source $name
                    $inputFile = [IO.File]::OpenRead($file)
                    try {
                        if ((Get-StreamDigest $inputFile) -cne $Files[$name]) { throw "Changed input: $name" }
                        $inputFile.Position = 0
                        $entry = [System.Formats.Tar.UstarTarEntry]::new([System.Formats.Tar.TarEntryType]::RegularFile,"./$name")
                        $entry.ModificationTime = [DateTimeOffset]::UnixEpoch
                        $entry.Mode = [IO.UnixFileMode]420
                        $entry.Uid = 0
                        $entry.Gid = 0
                        $entry.DataStream = $inputFile
                        $writer.WriteEntry($entry)
                    } finally { $inputFile.Dispose() }
                }
            } finally { $writer.Dispose() }
        } finally { $gzip.Dispose() }
    } finally { $output.Dispose() }
}

$Source = [IO.Path]::GetFullPath($Source)
$Cache = Assert-L12GeneratedPath -Path $Cache -Purpose 'shared card objects'
$Destination = [IO.Path]::GetFullPath($Destination)
$parent = Assert-L12GeneratedPath -Path (Split-Path -Parent $Destination) -Purpose 'card archive reference'
Assert-L12PlainTestPath $Cache
Assert-L12PlainTestPath $Destination
if ([IO.Path]::GetFileName($Destination) -cne "l12-card-assets-$AssetVersion.tar.gz" -or
    [IO.Path]::GetPathRoot($Cache) -ne [IO.Path]::GetPathRoot($parent)) { throw 'Invalid card archive reference' }
$files = Get-CardInputs $Source
$lines = foreach ($pair in $files.GetEnumerator()) { "$($pair.Value) $($pair.Key)" }
$key = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
    [Text.Encoding]::UTF8.GetBytes(($lines -join "`n")))).ToLowerInvariant()
$folder = Join-Path $Cache $key
Assert-L12PlainTestPath $folder
$null = [IO.Directory]::CreateDirectory($folder)
$lockPath = Join-Path $folder 'build.lock'
Assert-L12PlainTestPath $lockPath
$timeout = [DateTime]::UtcNow.AddMinutes(2)
while ($true) {
    try { $guard = [IO.File]::Open($lockPath,'OpenOrCreate','ReadWrite','None'); break }
    catch [IO.IOException] {
        if ([DateTime]::UtcNow -ge $timeout) { throw }
        Start-Sleep -Milliseconds 150
    }
}
try {
    $objects = @(Get-ChildItem -LiteralPath $folder -Force -Filter '*.tar.gz')
    if ($objects.Count -gt 1) { throw 'Conflicting card objects' }
    $hit = $objects.Count -eq 1
    if ($hit) {
        $object = $objects[0].FullName
        Assert-L12PlainTestPath $object
        if ($objects[0].Name -cnotmatch '^[a-f0-9]{64}\.tar\.gz$') {
            throw 'Unsealed card object'
        }
        $digest = $objects[0].Name.Substring(0,64)
    } else {
        $partial = Join-Path $folder ([Guid]::NewGuid().ToString('N') + '.partial')
        try {
            Write-CardTar $partial $files
            $digest = (Get-FileHash -LiteralPath $partial).Hash.ToLowerInvariant()
            $object = Join-Path $folder "$digest.tar.gz"
            [IO.File]::Move($partial, $object)
            (Get-Item -LiteralPath $object).IsReadOnly = $true
        } finally {
            if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial }
        }
    }
    if ((Get-FileHash -LiteralPath $object).Hash -ine $digest) { throw 'Corrupt card object' }
    # Check the content binding even if a corrupt object was renamed to its new SHA.
    $sourceStream = [IO.File]::OpenRead($object)
    try {
        $unzip = [IO.Compression.GZipStream]::new($sourceStream,[IO.Compression.CompressionMode]::Decompress)
        try {
            $reader = [System.Formats.Tar.TarReader]::new($unzip)
            try {
                foreach ($name in $files.Keys) {
                    $member = $reader.GetNextEntry()
                    if ($null -eq $member -or $member.Name -cne "./$name" -or
                        $member.EntryType -ne [System.Formats.Tar.TarEntryType]::RegularFile -or
                        $member.Length -le 0 -or (Get-StreamDigest $member.DataStream) -cne $files[$name]) {
                        throw "Card archive content mismatch: $name"
                    }
                }
                if ($null -ne $reader.GetNextEntry()) { throw 'Extra card archive member' }
            } finally { $reader.Dispose() }
        } finally { $unzip.Dispose() }
    } finally { $sourceStream.Dispose() }
    # Removing a Windows hard link with -Force can clear this attribute for every name.
    # Only re-seal an object after both checks. Never rewrite shared bytes in place.
    # Directory entries of sibling hard links can retain stale attributes on NTFS.
    $handle = [IO.File]::OpenRead($object)
    try { $flags = [IO.File]::GetAttributes($handle.SafeFileHandle) } finally { $handle.Dispose() }
    if (-not ($flags -band [IO.FileAttributes]::ReadOnly)) {
        [IO.File]::SetAttributes($object, ($flags -bor [IO.FileAttributes]::ReadOnly))
    }
    # The CI uploader accepts only single-link files. Keep local releases deduplicated.
    if ($IndependentCopy) {
        if (Test-Path -LiteralPath $Destination) { throw 'Independent card archive requires a fresh destination' }
        [IO.File]::Copy($object, $Destination, $false)
    } elseif (-not (Test-Path -LiteralPath $Destination)) {
        $null = New-Item -ItemType HardLink -Path $Destination -Target $object
    }
    Assert-L12PlainTestPath $Destination
    if ((Get-FileHash -LiteralPath $Destination).Hash -ine $digest) { throw 'Existing card archive differs' }
    [ordered]@{source=$key; sha256=$digest; reuse=$hit; files=$files.Count; bytes=(Get-Item -LiteralPath $object).Length} |
        ConvertTo-Json -Compress
} finally { $guard.Dispose() }
