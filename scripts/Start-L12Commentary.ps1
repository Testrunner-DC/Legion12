[CmdletBinding()]
param(
    [string]$Origin = 'https://legion-12.com',
    [string]$Python = 'python',
    [string]$ModelRoot
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
. "$repo/ops/windows/L12GeneratedStorage.ps1"
. "$repo/ops/windows/Initialize-L12BuildEnvironment.ps1" | Out-Null
if (!$ModelRoot) { $ModelRoot = Join-Path $env:L12_WORK_CACHE 'commentary-p0' }
$root = Assert-L12GeneratedPath -Path $ModelRoot
if (!(Test-Path -LiteralPath "$root/tts/config.json")) { throw "缺少本机语音模型，请检查 $root/tts" }
$settings = @{
    PYTHONPATH='libs'; HF_HOME='hf'; TORCH_HOME='torch'; CUDA_CACHE_PATH='cuda'
    NUMBA_CACHE_DIR='numba'; MPLCONFIGDIR='mpl'; TORCHINDUCTOR_CACHE_DIR='inductor'; XDG_CACHE_HOME='cache'
    TEMP='tmp'; TMP='tmp'; TMPDIR='tmp'
}
$old = @{}
foreach ($key in $settings.Keys) {
    $old[$key] = [Environment]::GetEnvironmentVariable($key)
    $settingsPath = Assert-L12GeneratedPath -Path (Join-Path $root $settings[$key])
    [Environment]::SetEnvironmentVariable($key, $settingsPath)
}
Push-Location -LiteralPath $root
try {
    New-Item -ItemType Directory -Force -Path $env:TEMP | Out-Null
    $env:HF_HUB_OFFLINE='1'
    $env:TRANSFORMERS_OFFLINE='1'
    $env:HF_HUB_DISABLE_TELEMETRY='1'
    $env:PYTHONNOUSERSITE='1'
    $env:PYTHONUTF8='1'
    $env:OMP_NUM_THREADS='4'
    & $Python -B -u "$PSScriptRoot/commentary/service.py" --origin $Origin
    if ($LASTEXITCODE) { throw "本机语音服务退出，代码 $LASTEXITCODE" }
} finally {
    Pop-Location
    foreach ($key in $old.Keys) { [Environment]::SetEnvironmentVariable($key, $old[$key]) }
}
