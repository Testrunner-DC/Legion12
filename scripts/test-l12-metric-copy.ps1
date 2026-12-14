[CmdletBinding()]
param([Parameter(Mandatory)][string]$EvidenceRoot)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../ops/windows/L12GeneratedStorage.ps1')
$root = Assert-L12GeneratedPath (Join-Path $EvidenceRoot ('metric-copy-' + [Guid]::NewGuid().ToString('N')))
$null = New-Item -Path $root -ItemType Directory
$tool = Join-Path $PSScriptRoot 'expand-l12-metric-copy.ps1'
$bytes = [Text.Encoding]::UTF8.GetBytes(('{"example":1}' + [char]10) * 50)
$store = [IO.MemoryStream]::new()
$gzip = [IO.Compression.GZipStream]::new($store, [IO.Compression.CompressionLevel]::Fastest, $true)
try { $gzip.Write($bytes, 0, $bytes.Length) } finally { $gzip.Dispose() }
$archive = $store.ToArray()
$store.Dispose()
$sha = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
$encoded = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($archive)).ToLowerInvariant()
$source = Join-Path $root "$('1' * 32).$sha.$encoded.jsonl.gz"
[IO.File]::WriteAllBytes($source, $archive)
$copy = & $tool -Source $source -OutputDirectory (Join-Path $root 'valid')
if ((Get-FileHash -LiteralPath $copy.Path).Hash -ne $sha) { throw '还原内容错误' }
foreach ($case in 'valid','bad-raw','truncated') {
    $inputPath = $source
    if ($case -eq 'bad-raw') {
        $inputPath = $source.Replace($sha, ('0' * 64))
        [IO.File]::WriteAllBytes($inputPath, $archive)
    }
    if ($case -eq 'truncated') { [IO.File]::WriteAllBytes($source, [byte[]]$archive[0..($archive.Length-2)]) }
    $dest = Join-Path $root $case
    $refused = $false
    try { $null = & $tool -Source $inputPath -OutputDirectory $dest } catch { $refused = $true }
    if (!$refused -or ($case -ne 'valid' -and [IO.Directory]::Exists($dest))) { throw "未安全拒绝 $case" }
}
if ((Get-FileHash -LiteralPath $copy.Path).Hash -ne $sha) { throw '副本被覆盖' }
Write-Output '离线指标副本 4 项通过'
