# STORE-02H; explicit opt-in scope. All/Builds/Packages retain their existing meaning.
[CmdletBinding()]
param(
    [ValidateSet('Preview','Apply','Restore')][string]$Mode='Preview',
    [string]$IndexPath, [string]$ExpectedSha256,
    [string]$ProductionCommit, [string]$TestCommit, [string]$RollbackCommit,
    [string[]]$PendingCommits=@(),
    [string[]]$OnlyBins=@(),
    [string]$PythonPath='python'
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$repo=[IO.Path]::GetFullPath("$PSScriptRoot/..")
. "$repo/ops/windows/L12GeneratedStorage.ps1"
& "$repo/ops/windows/Initialize-L12BuildEnvironment.ps1" -CacheRoot 'D:/GPT/Legion12/cache/primary/native-copies' -DependencyCacheRoot 'D:/GPT/Legion12/cache/primary' | Out-Null
. "$PSScriptRoot/lib/l12-package-retirement.ps1"
. "$PSScriptRoot/lib/l12-native-copies.ps1"
Invoke-L12NativeCopies @PSBoundParameters -Repository $repo
