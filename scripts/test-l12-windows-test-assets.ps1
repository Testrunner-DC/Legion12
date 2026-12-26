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
      <RuntimeTargetsCopyLocalItems Include="x64" RuntimeIdentifier="win-x64" NuGetPackageId="SkiaSharp.NativeAssets.Win32" AssetType="native" />
      <RuntimeTargetsCopyLocalItems Include="unknown" RuntimeIdentifier="win-x86" NuGetPackageId="Other" AssetType="native" />
      <RuntimeTargetsCopyLocalItems Include="x86" RuntimeIdentifier="win-x86" NuGetPackageId="SkiaSharp.NativeAssets.Win32" AssetType="native" />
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
$keep = 'x64,unknown,x86,windows,fallback,managed,other'
$all = "linux,mac,sqlite,$keep"
foreach ($case in 'rules','platform','server','unbound','otherPath','otherProject','rid','publish','internalPublish','unix','x64','otherSDK','target','settings','misbound','prefer32') {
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
    if ($case -notin 'rules','platform','server') {
        $sdk = if ($case -eq 'otherSDK') { 'win-arm64' } else { 'win-x64' }
        $bound = if ($case -eq 'misbound') { "$run/other" } else { $run }
        $flags += @("-p:L12WindowsX64TestArtifacts=$bound","-p:NETCoreSdkRuntimeIdentifier=$sdk",'-p:Platform=AnyCPU')
        if ($case -eq 'target') { $flags += '-p:PlatformTarget=x86' }
        if ($case -eq 'settings') { $flags += '-p:VSTestSetting=other.runsettings' }
        if ($case -eq 'prefer32') { $flags += '-p:Prefer32Bit=true' }
    }
    $path = Join-Path $run "$project.csproj"
    [IO.File]::WriteAllText($path,$fixture)
    $json = & dotnet msbuild $path -nologo -t:_CopyFilesMarkedCopyLocal -getItem:ReferenceCopyLocalPaths,RuntimeTargetsCopyLocalItems @flags
    if ($LASTEXITCODE) { throw "$case MSBuild failed" }
    $items = ($json | Out-String | ConvertFrom-Json).Items
    if (($items.RuntimeTargetsCopyLocalItems.Identity -join ',') -cne $all) { throw "$case dependency manifest changed" }
    $actual = $items.ReferenceCopyLocalPaths.Identity -join ','
    $expected = if ($case -eq 'x64') { 'x64,unknown,fallback,managed,other' }
        elseif ($case -in 'rules','platform','server','otherSDK','target','settings','misbound','prefer32') { $keep }
        else { $all }
    if ($actual -cne $expected) { throw "$case asset set changed ($actual)" }
}
Write-Host '[STORE-02] Windows test assets passed. 16 MSBuild scope and preservation cases.'
