# Offline copy only. Does not create service ownership markers, replace a
# running archive or delete its input. Verify the trusted source manifest first.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$OutputDirectory
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../ops/windows/L12GeneratedStorage.ps1')
if (![IO.Path]::IsPathFullyQualified($OutputDirectory)) { throw '必须指定绝对输出目录' }
$root = Assert-L12GeneratedPath $OutputDirectory
$file = Get-Item -LiteralPath $Source
if ($file.PSIsContainer -or $file.Length -gt 24MB -or $file.Name -cnotmatch '^([a-f0-9]{32})\.([a-f0-9]{64})\.([a-f0-9]{64})\.jsonl\.gz$') {
    throw '未识别的指标分段'
}
$instance = $Matches[1]
$expected = $Matches[2]
$compressed = $Matches[3]
if ([IO.Directory]::Exists($root) -or [IO.File]::Exists($root)) { throw '只允许还原到新建隔离目录' }
$inputStream = [IO.File]::OpenRead($file.FullName)
$raw = [IO.MemoryStream]::new()
try {
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($inputStream)) -ne $compressed) {
        throw '压缩文件摘要不匹配'
    }
    $inputStream.Position = 0
    $gzip = [IO.Compression.GZipStream]::new($inputStream, [IO.Compression.CompressionMode]::Decompress, $true)
    try {
        $buffer = [byte[]]::new(65536)
        while (($n = $gzip.Read($buffer, 0, $buffer.Length)) -gt 0) {
            if ($raw.Length + $n -gt 24MB) { throw '指标原文超过上限' }
            $raw.Write($buffer, 0, $n)
        }
    } finally { $gzip.Dispose() }
    $raw.Position = 0
    if ($raw.Length -eq 0 -or [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($raw)) -ne $expected) {
        throw '原文摘要不匹配'
    }
    $null = New-Item -ItemType Directory -Path $root -ErrorAction Stop
    $target = Join-Path $root "$instance.jsonl"
    if ((Assert-L12GeneratedPath $target) -ne $target) { throw '隔离输出路径变化' }
    $output = [IO.File]::Open($target, [IO.FileMode]::CreateNew, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $raw.Position = 0
        $raw.CopyTo($output)
        $output.Flush($true)
        $output.Position = 0
        if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($output)) -ne $expected) {
            throw '还原副本回读不一致，请保留原文件'
        }
    } finally { $output.Dispose() }
    [pscustomobject]@{ Path = $target; Bytes = $raw.Length; SHA256 = $expected }
} finally {
    $inputStream.Dispose()
    $raw.Dispose()
}
