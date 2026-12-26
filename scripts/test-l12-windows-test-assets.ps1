[CmdletBinding()]
param([string]$CacheRoot='D:\GPT\Legion12\cache\primary\windows-test-assets')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = [IO.Path]::GetFullPath("$PSScriptRoot/..")
. "$repo/ops/windows/L12GeneratedStorage.ps1"
$CacheRoot = Assert-L12GeneratedPath $CacheRoot
$null = & "$repo/ops/windows/Initialize-L12BuildEnvironment.ps1" -CacheRoot $CacheRoot
$run = Assert-L12GeneratedPath (Join-Path $CacheRoot ([guid]::NewGuid().ToString('N')))
$null = New-Item -ItemType Directory -Path $run
# A bare project exercises the actual AfterTargets hook without restore or an SDK build.
$fixture = @'
<Project>
  <Import Project="__POLICY__" />
  <Target Name="ResolvePackageAssets">
    <ItemGroup>
      <RuntimeTargetsCopyLocalItems Include="linux" RuntimeIdentifier="linux-x64" NuGetPackageId="SkiaSharp.NativeAssets.Linux.NoDependencies" AssetType="native" />
      <RuntimeTargetsCopyLocalItems Include="mac" RuntimeIdentifier="osx-arm64" NuGetPackageId="SkiaSharp.NativeAssets.macOS" AssetType="native" />
      <RuntimeTargetsCopyLocalItems Include="sqlite" RuntimeIdentifier="linux-musl-arm" NuGetPackageId="SQLitePCLRaw.lib.e_sqlite3" AssetType="native" />
      <RuntimeTargetsCopyLocalItems Include="windows" RuntimeIdentifier="win-arm64" NuGetPackageId="SQLitePCLRaw.lib.e_sqlite3" AssetType="native" />
      <RuntimeTargetsCopyLocalItems Include="fallback" NuGetPackageId="SQLitePCLRaw.lib.e_sqlite3" AssetType="native" />
      <RuntimeTargetsCopyLocalItems Include="managed" RuntimeIdentifier="linux-x64" NuGetPackageId="SQLitePCLRaw.lib.e_sqlite3" AssetType="runtime" />
      <RuntimeTargetsCopyLocalItems Include="other" RuntimeIdentifier="linux-x64" NuGetPackageId="Other" AssetType="native" />
    </ItemGroup>
    <ItemGroup>
      <ReferenceCopyLocalPaths Include="@(RuntimeTargetsCopyLocalItems)" />
    </ItemGroup>
  </Target>
  <Target Name="_CopyFilesMarkedCopyLocal" DependsOnTargets="ResolvePackageAssets" />
</Project>
'@
$fixture = $fixture.Replace('__POLICY__',[Security.SecurityElement]::Escape("$repo/Directory.Build.targets"))
$keep = 'windows,fallback,managed,other'
$all = "linux,mac,sqlite,$keep"
foreach ($case in 'rules','platform','server','unbound','otherPath','otherProject','rid','publish','internalPublish','unix') {
    $project = 'TwelveLegions.Tests'
    $flags = @('-p:OS=Windows_NT',"-p:ArtifactsPath=$run")
    switch ($case) {
        'platform' { $project = 'TwelveLegions.Platform.Tests' }
        'server' { $project = 'GrandUMIServer' }
        'otherProject' { $project = 'Another.Tests' }
        'rid' { $flags += '-p:RuntimeIdentifier=linux-x64' }
        'publish' { $flags += '-p:IsPublishing=true' }
        'internalPublish' { $flags += '-p:_IsPublishing=true' }
        'unix' { $flags[0] = '-p:OS=Unix' }
    }
    if ($case -eq 'otherPath') { $flags += "-p:L12WindowsTestArtifacts=$run/other" }
    elseif ($case -ne 'unbound') { $flags += "-p:L12WindowsTestArtifacts=$run" }
    $path = Join-Path $run "$project.csproj"
    [IO.File]::WriteAllText($path,$fixture)
    $json = & dotnet msbuild $path -nologo -t:_CopyFilesMarkedCopyLocal -getItem:ReferenceCopyLocalPaths,RuntimeTargetsCopyLocalItems @flags
    if ($LASTEXITCODE) { throw "$case MSBuild failed" }
    $items = ($json | Out-String | ConvertFrom-Json).Items
    if (($items.RuntimeTargetsCopyLocalItems.Identity -join ',') -cne $all) { throw "$case dependency manifest changed" }
    $actual = $items.ReferenceCopyLocalPaths.Identity -join ','
    $expected = if ($case -in 'rules','platform','server') { $keep } else { $all }
    if ($actual -cne $expected) { throw "$case asset set changed ($actual)" }
}
Write-Host '[STORE-02] Windows test assets passed. 10 MSBuild scope and preservation cases.'
