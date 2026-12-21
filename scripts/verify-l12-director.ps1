[CmdletBinding()]
param([switch]$Demo)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'ops/windows/L12GeneratedStorage.ps1')
. (Join-Path $root 'ops/windows/Initialize-L12BuildEnvironment.ps1') | Out-Null
$env:L12_QA_OUT = Assert-L12GeneratedPath -Path (Join-Path $env:L12_ARTIFACT_ROOT 'director-live-1217')
$env:L12_VITE_CACHE_DIR = Assert-L12GeneratedPath -Path (Join-Path $env:L12_WORK_CACHE 'director-live-1217/vite')
$env:TEMP = Assert-L12GeneratedPath -Path $env:TEMP
$env:L12_DIRECTOR_GUARDED = '1'
$env:L12_DIRECTOR_DEMO = if ($Demo) { '1' } else { '0' }
if (Test-Path -LiteralPath 'D:/L12-assets/published/current') {
    $env:L12_DIRECTOR_ART = 'D:\L12-assets\published\current'
}
New-Item -ItemType Directory -Force -Path $env:L12_QA_OUT | Out-Null
node (Join-Path $root 'opcgpro-vue/scripts/verify-director.mjs')
if ($LASTEXITCODE) { throw 'Director browser checks failed' }
node (Join-Path $root 'opcgpro-vue/scripts/verify-director.mjs') --commentary
if ($LASTEXITCODE) { throw 'Director commentary checks failed' }
node (Join-Path $root 'opcgpro-vue/scripts/verify-director-tables.mjs')
if ($LASTEXITCODE) { throw 'Director table checks failed' }
$parent = $env:L12_QA_OUT
try {
    foreach ($suite in @('media','flight','audio')) {
        $env:L12_QA_OUT = Assert-L12GeneratedPath -Path (Join-Path $parent $suite)
        New-Item -ItemType Directory -Force -Path $env:L12_QA_OUT | Out-Null
        node (Join-Path $root "opcgpro-vue/scripts/verify-director-$suite.mjs")
        if ($LASTEXITCODE) { throw "Director $suite checks failed" }
    }
} finally { $env:L12_QA_OUT = $parent }
