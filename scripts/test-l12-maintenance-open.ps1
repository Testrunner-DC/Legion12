# No network or real credentials. Exercise the actual script, including exit paths.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$entry = Join-Path $PSScriptRoot '../ops/windows/End-L12ImmediateMaintenance.ps1'
$oldName = $env:L12_DEPLOY_ADMIN_USERNAME
$oldPassword = $env:L12_DEPLOY_ADMIN_PASSWORD
function Get-L12MockView {
    $view = [pscustomobject]@{
        version = $mockL12.version
        immediateMaintenance = [pscustomobject]@{ enabled = $mockL12.immediate }
        config = [pscustomobject]@{ maintenance = [pscustomobject]@{ enabled = $mockL12.scheduled } }
    }
    if ($mockL12.scenario -eq 'missing') { $view.PSObject.Properties.Remove('immediateMaintenance') }
    if ($mockL12.scenario -eq 'bad-type') { $view.immediateMaintenance.enabled = 'false' }
    return $view
}
function Invoke-RestMethod {
    param($Method, $Uri, $ContentType, $Body, $Headers, $TimeoutSec)
    switch ($Uri) {
        'https://release.invalid/api/auth/login' { return @{ token = ('a' * 64) } }
        'https://release.invalid/api/admin/operations/config' { return Get-L12MockView }
        'https://release.invalid/health' { return @{ maintenance = $mockL12.scenario -eq 'stale-health'; status='ok'; serverVersion='local' } }
        'https://release.invalid/api/operations/effective-policy' {
            $mockL12.readback = $true
            return @{ maintenance = @{ enabled=$false; active=$false; immediateActive=$false; entryBlocked=$mockL12.scenario -eq 'blocked' } }
        }
    }
    $payload = $Body | ConvertFrom-Json
    if ($Method -ne 'Post' -or $payload.expectedVersion -ne $mockL12.version -or
        -not $payload.idempotencyKey -or $payload.idempotencyKey -ne $Headers['Idempotency-Key'] -or
        $mockL12.requestKeys.Contains($payload.idempotencyKey)) { throw 'Invalid CAS or idempotency key' }
    $mockL12.requestKeys += $payload.idempotencyKey
    switch ($Uri) {
        'https://release.invalid/api/admin/operations/server/maintenance/end' { $mockL12.immediate=$false; $mockL12.calls+='I' }
        'https://release.invalid/api/admin/operations/server/start' { $mockL12.scheduled=$false; $mockL12.calls+='S' }
        default { throw "Unexpected request $Uri" }
    }
    $mockL12.version++
    if ($mockL12.scenario -eq 'version-drift') { $mockL12.version++ }
    return @{ applied=$true; current=(Get-L12MockView) }
}
function Test-L12Opening([string]$Name, [bool]$Immediate, [bool]$Scheduled, [string]$Expected, [int]$Code) {
    $mockL12 = @{}
    $mockL12.scenario=$Name
    $mockL12.immediate=$Immediate
    $mockL12.scheduled=$Scheduled
    $mockL12.version=194
    $mockL12.calls=''
    $mockL12.requestKeys=@()
    $mockL12.readback=$false
    & $entry -LoginBaseUrl 'https://release.invalid' -DryRun:($Name -eq 'preview')
    if ($LASTEXITCODE -ne $Code -or $mockL12.calls -ne $Expected -or
        ($Code -eq 0 -and $Name -ne 'preview' -and -not $mockL12.readback)) {
        throw "$Name exit=$LASTEXITCODE calls=$mockL12.calls readback=$mockL12.readback"
    }
    Write-Host "PASS $Name"
}
try {
    $env:L12_DEPLOY_ADMIN_USERNAME='mock'
    $env:L12_DEPLOY_ADMIN_PASSWORD='mock'
    Test-L12Opening 'immediate' $true $false 'I' 0
    Test-L12Opening 'scheduled' $false $true 'S' 0
    Test-L12Opening 'both' $true $true 'IS' 0
    Test-L12Opening 'already-open' $false $false '' 0
    Test-L12Opening 'preview' $true $true '' 0
    Test-L12Opening 'missing' $false $false '' 4
    Test-L12Opening 'bad-type' $false $false '' 4
    Test-L12Opening 'version-drift' $true $true 'I' 5
    Test-L12Opening 'stale-health' $false $false '' 6
    Test-L12Opening 'blocked' $true $false 'I' 6
}
finally {
    $env:L12_DEPLOY_ADMIN_USERNAME=$oldName
    $env:L12_DEPLOY_ADMIN_PASSWORD=$oldPassword
}
exit 0
