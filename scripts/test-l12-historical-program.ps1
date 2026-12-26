[CmdletBinding()]
param([string]$FixtureParent='D:\GPT\Legion12\cache\primary\retention-fixtures')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot\..\ops\windows\L12GeneratedStorage.ps1"
. "$PSScriptRoot\lib\l12-historical-program.ps1"

# Exercise selection and digest validation only. No copy or retirement entry point.
$parent=Assert-L12GeneratedPath $FixtureParent
if ($parent -notmatch '^D:\\GPT\\Legion12\\cache\\primary\\[a-z0-9_-]+$') { throw 'Fixture root outside local cache' }
$root=Assert-L12GeneratedPath (Join-Path $parent ('historical-fixture-'+[guid]::NewGuid().ToString('N')))
$deploy=Assert-L12GeneratedPath "$root\artifacts\deploy"
$null=New-Item -ItemType Directory -Path $deploy
function Assert-Case([bool]$Ok,[string]$Label) { if (!$Ok) { throw "Historical program check failed: $Label" } }

$now=[datetime]::UtcNow
$old=$now.AddDays(-90)
$asset='a'*64
$card="$deploy\l12-card-assets-$asset.tar.gz"
[IO.File]::WriteAllText($card,'shared-card')
$cardHash=(Get-FileHash -LiteralPath $card).Hash.ToLowerInvariant()
$ancestors=[Collections.Generic.HashSet[string]]::new()
$protected=[Collections.Generic.HashSet[string]]::new()
$ids=@(0..13 | ForEach-Object { (1+$_).ToString('x40') })
$apps=@{}
$manifests=@{}
foreach ($n in 0..13) {
    $id=$ids[$n]
    if ($n -ne 4) { [void]$ancestors.Add($id) }
    if ($n -eq 3) { [void]$protected.Add($id) }
    $dir="$deploy\$id"
    $null=New-Item -ItemType Directory -Path $dir
    # The two newest versions are old enough, and deliberately not the largest IDs.
    $when=if ($n -eq 1) { $now.AddDays(-40) } elseif ($n -eq 8) { $now.AddDays(-41) } else { $old.AddDays($n) }
    $apps[$n]="$dir\l12-release-$id.tar.gz"
    $manifests[$n]="$dir\l12-release-$id.json"
    [IO.File]::WriteAllText($apps[$n],"program-$n")
    $metadata=@{
        schema=3;commit=$id;generatedAt=$when.ToString('o')
        releaseArchive=$apps[$n];releaseSha256=(Get-FileHash -LiteralPath $apps[$n]).Hash.ToLowerInvariant()
        cardAssetsArchive=$card;cardAssetsHash=$asset;cardAssetsSha256=$cardHash
    }
    $metadata | ConvertTo-Json | Set-Content -LiteralPath $manifests[$n]
    if ($n -eq 5) { $null=New-Item -ItemType Directory -Path "$deploy\verification-evidence\$id" -Force }
    if ($n -eq 6) { 'keep' | Set-Content -LiteralPath "$dir\PINNED" }
    if ($n -eq 7) { 'unknown' | Set-Content -LiteralPath "$dir\untracked.bin" }
    if ($n -eq 12) { 'hold' | Set-Content -LiteralPath "$dir\FAILED" }
}
Get-ChildItem -LiteralPath $root -Force -Recurse | Sort-Object FullName -Descending |
    ForEach-Object { $_.LastWriteTimeUtc=$old }
[IO.File]::SetLastWriteTimeUtc($apps[9],$now.AddDays(-2))
$options=@{ Root=$root; Ancestors=$ancestors; Protected=$protected; Cutoff=$now.AddDays(-30) }
$rows=@(Get-L12HistoricalPrograms @options)
$expected=@(0,2,10,11,13 | ForEach-Object { $ids[$_] })
Assert-Case ($rows.Count -eq $expected.Count -and !(Compare-Object $expected $rows.id)) 'age, newest two, ancestry, pins, evidence, flags and unknown files'
$row=$rows | Where-Object id -CEQ $ids[0]
Assert-Case ($row.app -ceq $apps[0] -and $row.card -ceq $card -and $row.bytes -eq (Get-Item -LiteralPath $apps[0]).Length -and
    $row.hash -ieq (Get-FileHash -LiteralPath $manifests[0]).Hash -and $row.sha256 -ieq (Get-FileHash -LiteralPath $apps[0]).Hash) 'exact program binding'
Assert-Case (Test-L12HistoricalDigest -Row $row) 'initial hashes'
foreach ($path in $apps[0],$card,$manifests[0]) {
    $bytes=[IO.File]::ReadAllBytes($path)
    $bytes[1]=$bytes[1] -bxor 1
    [IO.File]::WriteAllBytes($path,$bytes)
    [IO.File]::SetLastWriteTimeUtc($path,$old)
    Assert-Case (!(Test-L12HistoricalDigest -Row $row)) 'same-length content change'
    $bytes[1]=$bytes[1] -bxor 1
    [IO.File]::WriteAllBytes($path,$bytes)
    [IO.File]::SetLastWriteTimeUtc($path,$old)
}
Assert-Case (Test-L12HistoricalDigest -Row $row) 'restored hashes'

# A second manifest pointing at a program vetoes that program even if the
# second manifest cannot itself qualify. A global refusal is safe as well.
$foreign=Read-L12RetentionJson $manifests[11]
$foreign.releaseArchive=$apps[10]
$foreign | ConvertTo-Json | Set-Content -LiteralPath $manifests[11]
[IO.File]::SetLastWriteTimeUtc($manifests[11],$old)
try {
    $again=@(Get-L12HistoricalPrograms @options)
    Assert-Case (@($again | Where-Object { $_.id -in $ids[10],$ids[11] }).Count -eq 0) 'duplicate program claim'
} catch {
    if ($_.Exception.Message -notmatch 'cross[- ]reference|cross[- ]group|duplicate reference') { throw }
}
Assert-Case ((Get-FileHash -LiteralPath $card).Hash -ieq $cardHash -and
    @($apps.Values | Where-Object { !(Test-Path -LiteralPath $_) }).Count -eq 0) 'preview preserved all files'
'[STORE-02G] Historical program selection, digest checks, reference protection and read-only behavior passed.'
# Both newest archives become unreadable. Keep the next two verified versions.
foreach ($n in 1,8) {
    [IO.File]::WriteAllText($apps[$n],"corrupt-$n")
    [IO.File]::SetLastWriteTimeUtc($apps[$n],$old)
}
$again=@(Get-L12HistoricalPrograms @options)
Assert-Case ($again.Count -gt 0 -and @($again|Where-Object { $_.id -in $ids[1],$ids[8],$ids[13],$ids[12] }).Count -eq 0) 'verified newest pair'
$cold=Assert-L12GeneratedPath "$root\cold"
$null=New-Item -ItemType Directory -Path $cold
$archive="$cold\$($ids[0]).tar.gz"
& "$env:SystemRoot\System32\tar.exe" -czf $archive -C $deploy (Split-Path $card -Leaf)
if ($LASTEXITCODE) { throw 'fixture tar' }
$bytes=(Get-Item -LiteralPath $archive).Length
$hash=(Get-FileHash -LiteralPath $archive).Hash
Assert-L12HistoricalArchive $archive $hash $bytes
Assert-L12HistoricalBudget $cold (8GB-$bytes)
$caught=$false
try { Assert-L12HistoricalBudget $cold (8GB-$bytes+1) } catch { $caught=$_.Exception.Message -match 'budget exceeded' }
Assert-Case $caught 'limit exceeded by one byte'
$caught=$false
try { Assert-L12HistoricalArchive $archive ('f'*64) $bytes } catch { $caught=$_.Exception.Message -match 'digest mismatch' }
Assert-Case $caught 'bad cold hash'
[IO.File]::WriteAllText($archive,'invalid')
$caught=$false
try { Assert-L12HistoricalArchive $archive (Get-FileHash -LiteralPath $archive).Hash 7 2>$null } catch { $caught=$true }
Assert-Case $caught 'corrupt tar despite matching checksum'
$null=New-Item -ItemType File -Path "$cold\unknown"
$caught=$false
try { Assert-L12HistoricalBudget $cold 0 } catch { $caught=$_.Exception.Message -match 'Unexpected' }
Assert-Case $caught 'unknown cold entry'
'[STORE-02G] Verified pair, quota, invalid archive, hash mismatch and cold layout passed.'
