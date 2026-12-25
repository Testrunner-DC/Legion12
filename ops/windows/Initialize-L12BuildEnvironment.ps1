[CmdletBinding()]
param(
    [string]$CacheRoot = "",
    [string]$DependencyCacheRoot = ""
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot 'L12GeneratedStorage.ps1')

# Node-based acceptance probes must not rediscover a PowerShell executable via
# a shortened npm child PATH. Bind the current host unless explicitly supplied.
function Test-L12PowerShellHostPath {
    param([AllowNull()][string]$Path, [bool]$WindowsHost)
    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }
    if ($WindowsHost) { return $Path -match '^[A-Za-z]:[\\/]' }
    # Do not reinterpret a drive alias, UNC/device path or relative command on
    # a Unix runner. Existence and file type are checked separately below.
    return $Path.StartsWith('/') -and -not $Path.StartsWith('//') -and -not $Path.Contains('\')
}
$windowsHost = [IO.Path]::DirectorySeparatorChar -eq '\'
$resolvedPowerShellExecutable = $env:L12_PWSH
if ([string]::IsNullOrWhiteSpace($resolvedPowerShellExecutable)) {
    $resolvedPowerShellExecutable = Join-Path $PSHOME $(if ($windowsHost) { 'pwsh.exe' } else { 'pwsh' })
    if ($windowsHost -and -not (Test-Path -LiteralPath $resolvedPowerShellExecutable -PathType Leaf)) {
        $resolvedPowerShellExecutable = Join-Path $PSHOME 'powershell.exe'
    }
}
if (-not (Test-L12PowerShellHostPath $resolvedPowerShellExecutable $windowsHost) -or
    -not (Test-Path -LiteralPath $resolvedPowerShellExecutable -PathType Leaf)) {
    throw 'L12_POWERSHELL_EXECUTABLE_INVALID: require an existing absolute local executable.'
}
$env:L12_PWSH = [IO.Path]::GetFullPath($resolvedPowerShellExecutable)
# Platform tests create Windows junction fixtures from child processes.  Bind
# that executable by absolute path so a bounded child PATH cannot make those
# fixtures fail with a misleading "pwsh.exe not found" error.
$env:L12_TEST_FIXTURE_PWSH = $env:L12_PWSH

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path

if ([string]::IsNullOrWhiteSpace($CacheRoot)) {
    if (-not [string]::IsNullOrWhiteSpace($env:L12_WORK_CACHE)) {
        $CacheRoot = $env:L12_WORK_CACHE
    }
    elseif ($windowsHost -and (Test-Path -LiteralPath "D:\GPT\Legion12")) {
        $CacheRoot = "D:\GPT\Legion12\cache\primary"
    }
    else {
        $CacheRoot = Join-Path $repoRoot ".l12-cache"
    }
}

$resolvedCacheRoot = [IO.Path]::GetFullPath($CacheRoot)
if ([string]::IsNullOrWhiteSpace($DependencyCacheRoot)) {
    $DependencyCacheRoot = if ($env:L12_DEPENDENCY_CACHE) { $env:L12_DEPENDENCY_CACHE }
        elseif ($windowsHost -and (Test-Path -LiteralPath 'D:\GPT\Legion12')) { 'D:\GPT\Legion12\cache\primary' }
        else { $resolvedCacheRoot }
}
$resolvedDependencyRoot = [IO.Path]::GetFullPath($DependencyCacheRoot)
# Check actual junction targets before creating any directories. Never silently fall back to C.
$null=Assert-L12GeneratedPath -Path $resolvedCacheRoot -Purpose 'build cache'
$null=Assert-L12GeneratedPath -Path $resolvedDependencyRoot -Purpose 'dependency cache'
$artifactRoot=if($env:L12_ARTIFACT_ROOT){$env:L12_ARTIFACT_ROOT}elseif ($windowsHost -and (Test-Path -LiteralPath 'D:\GPT\Legion12')){'D:\GPT\Legion12\artifacts'}else{Join-Path $repoRoot 'artifacts'}
# L12_ARCHIVE_ROOT is local build staging only. The cold-copy workflow
# resolves its NAS destination from active-policy.json, never from this variable.
$archiveRoot = if ($env:L12_ARCHIVE_ROOT) { $env:L12_ARCHIVE_ROOT } else { Join-Path $resolvedCacheRoot 'archive-staging' }
$null=Assert-L12GeneratedPath -Path $artifactRoot -Purpose 'acceptance evidence'
$archivePhysical = Assert-L12GeneratedPath -Path $archiveRoot -Purpose 'local archive staging'
if ($windowsHost -and $archivePhysical -match '^E:\\Legion12-ColdStorage(?:\\|$)') {
    throw 'L12_RETIRED_ARCHIVE_ROOT: clear the retired archive override. Cold copies use the active NAS policy.'
}
New-Item -ItemType Directory -Path $resolvedCacheRoot -Force | Out-Null

$paths = @{
    Temp = Join-Path $resolvedCacheRoot "temp"
    DotnetHome = Join-Path $resolvedCacheRoot "dotnet-home"
    NugetPackages = Join-Path $resolvedDependencyRoot "nuget\packages"
    NugetHttp = Join-Path $resolvedDependencyRoot "nuget\http"
    Npm = Join-Path $resolvedDependencyRoot "npm"
    Corepack = Join-Path $resolvedDependencyRoot "corepack"
}
foreach ($path in $paths.Values) {
    New-Item -ItemType Directory -Path $path -Force | Out-Null
}

$env:TEMP = $paths.Temp
$env:TMP = $paths.Temp
$env:TMPDIR = $paths.Temp
$env:DOTNET_CLI_HOME = $paths.DotnetHome
$env:NUGET_PACKAGES = $paths.NugetPackages
$env:NUGET_HTTP_CACHE_PATH = $paths.NugetHttp
$env:npm_config_cache = $paths.Npm
$env:COREPACK_HOME = $paths.Corepack
$env:L12_WORK_CACHE = $resolvedCacheRoot
$env:L12_DEPENDENCY_CACHE = $resolvedDependencyRoot
$env:L12_ARTIFACT_ROOT = [IO.Path]::GetFullPath($artifactRoot)
# Playwright browsers are a governed dependency too: keep them beside the other caches instead of
# the per-user profile, so a clean checkout can run the browser-level guards.
$env:PLAYWRIGHT_BROWSERS_PATH = if ($env:PLAYWRIGHT_BROWSERS_PATH) { $env:PLAYWRIGHT_BROWSERS_PATH } else { Join-Path $resolvedCacheRoot 'ms-playwright' }
$env:L12_ARCHIVE_ROOT = [IO.Path]::GetFullPath($archiveRoot)
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:NUGET_XMLDOC_MODE = "skip"
$env:npm_config_update_notifier = "false"
$env:npm_config_fund = "false"

# Windows CreateProcess carries the complete environment block into every
# child.  This workstation's inherited PATH can accumulate hundreds of old
# .dotnet/tools entries and exceed the practical environment-block limit,
# which surfaces as Win32 error 8 (misleadingly reported as "insufficient
# system resources") when starting git/node/dotnet.  Build/test/deploy
# children only need a small, explicit toolchain path.  Keep optional
# L12_TOOL_PATH entries, but never inherit the unbounded process PATH.
$boundedToolPath = [Collections.Generic.List[string]]::new()
function Add-L12ToolPath {
    param([AllowNull()][string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return }
    $resolved = try { [IO.Path]::GetFullPath($Path) } catch { return }
    if (-not (Test-Path -LiteralPath $resolved -PathType Container)) { return }
    if ($windowsHost -and $boundedToolPath -contains $resolved) { return }
    if (-not $boundedToolPath.Contains($resolved)) {
        [void]$boundedToolPath.Add($resolved)
    }
}
if ($windowsHost) {
    $pythonExecutable = Get-Command python.exe -CommandType Application -ErrorAction SilentlyContinue |
        Where-Object { Test-Path -LiteralPath $_.Source -PathType Leaf } | Select-Object -First 1
    if (-not $pythonExecutable) {
        $pythonExecutable = Get-Command python3.exe -CommandType Application -ErrorAction SilentlyContinue |
            Where-Object { Test-Path -LiteralPath $_.Source -PathType Leaf } | Select-Object -First 1
    }
    if ($env:SystemRoot) {
        Add-L12ToolPath (Join-Path $env:SystemRoot 'System32')
        Add-L12ToolPath $env:SystemRoot
        foreach ($tool in @('System32\Wbem','System32\WindowsPowerShell\v1.0','System32\OpenSSH')) {
            Add-L12ToolPath (Join-Path $env:SystemRoot $tool)
        }
    }
    foreach ($path in @(
            $(if ($env:ProgramFiles) { Join-Path $env:ProgramFiles 'dotnet' } else { $null }),
            $(if (${env:ProgramFiles(x86)}) { Join-Path ${env:ProgramFiles(x86)} 'dotnet' } else { $null }),
            $(if ($env:L12_NODE_ROOT) { $env:L12_NODE_ROOT } else { $null }),
            $(if ($pythonExecutable) { Split-Path -Parent $pythonExecutable.Source } else { $null }),
            $(if ($pythonExecutable) { Join-Path (Split-Path -Parent $pythonExecutable.Source) 'Scripts' } else { $null }),
            $(if ($pythonExecutable) { Join-Path (Split-Path -Parent $pythonExecutable.Source) 'Library\bin' } else { $null }),
            $(if ($env:CONDA_PREFIX) { $env:CONDA_PREFIX } else { $null }),
            $(if ($env:CONDA_PREFIX) { Join-Path $env:CONDA_PREFIX 'Scripts' } else { $null }),
            $(if ($env:CONDA_PREFIX) { Join-Path $env:CONDA_PREFIX 'Library\bin' } else { $null })
        )) { Add-L12ToolPath $path }
    if ($env:USERPROFILE) {
        $tools = Join-Path $env:USERPROFILE '.cache\codex-runtimes\codex-primary-runtime\dependencies'
        foreach ($tool in @('node\bin','native\git\cmd','native\powershell')) {
            Add-L12ToolPath (Join-Path $tools $tool)
        }
    }
    if ($env:ProgramFiles) {
        Add-L12ToolPath (Join-Path $env:ProgramFiles 'Git\cmd')
        Add-L12ToolPath (Join-Path $env:ProgramFiles 'Git\bin')
    }
    Add-L12ToolPath 'C:\nodejs'
} else {
    # setup-node prepends its selected version in later Actions steps.
    # Admit only the hosted tool-cache layout, never copy the inherited PATH.
    if ($env:L12_NODE_ROOT -clike '/*') { Add-L12ToolPath $env:L12_NODE_ROOT }
    if ($env:RUNNER_TOOL_CACHE -clike '/*') {
        $nodeRoot = [regex]::Escape($env:RUNNER_TOOL_CACHE.TrimEnd('/'))
        foreach ($dir in ($env:PATH -split ':')) {
            if ($dir -cmatch "^$nodeRoot/node/[0-9]+\.[0-9]+\.[0-9]+/(x64|arm64)/bin$" -and
                (Test-Path -LiteralPath (Join-Path $dir 'node') -PathType Leaf)) {
                Add-L12ToolPath $dir
                break
            }
        }
    }
    if ($env:DOTNET_ROOT -clike '/*') { Add-L12ToolPath $env:DOTNET_ROOT }
    foreach ($dir in @($PSHOME, '/usr/local/bin', '/usr/bin', '/bin', '/usr/share/dotnet')) {
        Add-L12ToolPath $dir
    }
}
if ($env:L12_TOOL_PATH) {
    foreach ($path in $env:L12_TOOL_PATH -split [IO.Path]::PathSeparator) { Add-L12ToolPath $path }
}
if ($boundedToolPath.Count -eq 0) { throw 'L12_BOUNDED_TOOL_PATH_EMPTY' }
# 合成夹具需要自己的 dotnet/npm/tar/node 垫片排在被测真实工具之前，否则垫片永远
# 抢不到调用、夹具只能被动跑真工具。仅准备合成夹具的受控进程设置此变量；
# 常规构建/发布不设置它，因此白名单顺序与既有行为完全一致。
$prependedToolPath = [Collections.Generic.List[string]]::new()
if ($env:L12_TOOL_PATH_FIRST) {
    foreach ($path in $env:L12_TOOL_PATH_FIRST -split [IO.Path]::PathSeparator) {
        if ([string]::IsNullOrWhiteSpace($path)) { continue }
        $resolvedFirst = try { [IO.Path]::GetFullPath($path) } catch { $null }
        if (-not $resolvedFirst -or -not (Test-Path -LiteralPath $resolvedFirst -PathType Container)) { continue }
        if (-not ($prependedToolPath | Where-Object { $_ -ieq $resolvedFirst })) { [void]$prependedToolPath.Add($resolvedFirst) }
    }
}
$env:PATH = (@($prependedToolPath) + $boundedToolPath) -join [IO.Path]::PathSeparator
if ($env:PATH.Length -gt 4096) { throw "L12_BOUNDED_TOOL_PATH_TOO_LONG: $($env:PATH.Length)" }
Write-Host "[L12 构建] 受限工具 PATH 长度：$($env:PATH.Length)"

foreach ($name in @("TEMP", "TMP", "DOTNET_CLI_HOME", "NUGET_PACKAGES", "NUGET_HTTP_CACHE_PATH", "npm_config_cache", "COREPACK_HOME")) {
    $resolvedPath = [IO.Path]::GetFullPath([Environment]::GetEnvironmentVariable($name, "Process"))
    $expectedRoot = if ($name -in @('TEMP','TMP','DOTNET_CLI_HOME')) { $resolvedCacheRoot } else { $resolvedDependencyRoot }
    if (-not $resolvedPath.StartsWith($expectedRoot.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw "构建缓存路径未位于指定根目录：$name=$resolvedPath"
    }
}

Write-Host "[L12 构建] 本次进程缓存根目录：$resolvedCacheRoot"
Write-Host "[L12 构建] 共享依赖缓存：$resolvedDependencyRoot"
Write-Output $resolvedCacheRoot
