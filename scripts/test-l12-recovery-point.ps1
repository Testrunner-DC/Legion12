#requires -Version 7.4
[CmdletBinding()]
param([Parameter(Mandatory)][string]$EvidenceRoot)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../ops/windows/L12GeneratedStorage.ps1')
$root = Assert-L12GeneratedPath (Join-Path $EvidenceRoot ('copy-point-' + [guid]::NewGuid().ToString('N')))
$null = New-Item -Path $root -ItemType Directory
$name = 'runtime-before-aaaaaaaaaaaa-20261219T000000Z.tar.gz'
$file = Join-Path $root $name
Set-Content (Join-Path $root 'dummy') 'synthetic'
& tar.exe -czf $file -C $root dummy
if ($LASTEXITCODE) { throw 'fixture archive failed' }
$hash = (Get-FileHash $file).Hash.ToLowerInvariant()
$proof = @{schema=1; backupSha256=$hash; verified=$true; sqliteQuickCheck='ok'
    databaseWalFingerprintSha256=('b'*64); latestDatabaseAndWalEqualBackup=$true; schemaAnchorsVerified=$true}
$proof | ConvertTo-Json | Set-Content "$file.proof.json"
[IO.File]::WriteAllText("$file.sha256", $hash+'  '+$name+[char]10)
$call = @{Archive=$file; ExpectedSha256=$hash; ExpectedBytes=(Get-Item $file).Length; ProofSha256=(Get-FileHash "$file.proof.json").Hash}
$tool = Join-Path $PSScriptRoot 'Copy-L12RecoveryPoint.ps1'
if ((& $tool @call).mode -ne 'preview') { throw 'preview failed' }
foreach ($case in 'bytes','proof','digest','boolean','checksum') {
    $test = $call.Clone()
    switch ($case) {
        'bytes' { $test.ExpectedBytes++ }
        'proof' { $test.ProofSha256 = '1'*64 }
        'digest' { $test.ExpectedSha256 = '2'*64 }
        'boolean' {
            $proof.verified = 'false'
            $proof | ConvertTo-Json | Set-Content "$file.proof.json"
            $test.ProofSha256 = (Get-FileHash "$file.proof.json").Hash
        }
        'checksum' { Set-Content "$file.sha256" 'wrong' }
    }
    $rejected = $false
    try { & $tool @test | Out-Null } catch { $rejected = $true }
    if (!$rejected) { throw "accepted $case" }
}
'Recovery copy preflight 6 checks passed'
