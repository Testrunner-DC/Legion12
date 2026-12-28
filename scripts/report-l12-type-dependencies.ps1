# Run with PowerShell 7 and an existing isolated Release build of the .NET 10 server.
# This analyzes tracked and new non-ignored type declarations, not generated members or top-level statements.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$BuildRoot, [switch]$SummaryOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dotnet = Split-Path -Parent (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
$refs = @("$PSHOME/Microsoft.CodeAnalysis.dll", "$PSHOME/Microsoft.CodeAnalysis.CSharp.dll")
$refs += (Get-ChildItem "$PSHOME/ref" -Filter '*.dll').FullName
if ('L12.Tools.TypeDependencies' -as [type]) { throw 'Run this tool in a fresh pwsh process' }
& {
    # PowerShell 7.7 hosts Roslyn targeting .NET 10 on runtime 11. Only the
    # in-memory helper needs the host assembly unification, never the server.
    $options = @{}
    if ([Environment]::Version.Major -eq 11) { $options.CompilerOptions = '/nowarn:1701' }
    Add-Type @options -Path "$PSScriptRoot/lib/L12TypeDependencies.cs" -ReferencedAssemblies $refs
}
$assemblies = foreach ($pack in 'Microsoft.NETCore.App.Ref','Microsoft.AspNetCore.App.Ref') {
    $version = Get-ChildItem "$dotnet/packs/$pack" -Directory -Filter '10.0.*' |
        Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    if ($pack -eq 'Microsoft.NETCore.App.Ref') {
        $regexGenerator = Join-Path $version.FullName 'analyzers/dotnet/cs/System.Text.RegularExpressions.Generator.dll'
    }
    (Get-ChildItem "$($version.FullName)/ref/net10.0" -Filter '*.dll').FullName
}
$assets = Get-Content "$BuildRoot/obj/GrandUMIServer/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
if (!$assets.targets['net10.0']) { throw 'Missing net10.0 compilation assets' }
foreach ($package in $assets.targets['net10.0'].GetEnumerator()) {
    if (!$package.Value.compile) { continue }
    foreach ($dll in $package.Value.compile.Keys) {
        if ($dll -notlike '*.dll') { continue }
        $paths = foreach ($folder in $assets.packageFolders.Keys) {
            $path = Join-Path $folder $assets.libraries[$package.Key].path $dll
            if (Test-Path -LiteralPath $path) { $path }
        }
        if (!$paths) { throw "Missing compile reference $dll" }
        $assemblies += @($paths)[0]
    }
}
# Read the worktree, not stale index entries left behind by unstaged moves.
$removed = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$deleted = git -C $root -c core.quotepath=false ls-files --deleted -- '服务端WebSocket/*.cs'
if ($LASTEXITCODE) { throw 'Could not enumerate deleted server sources' }
foreach ($file in $deleted) { [void]$removed.Add($file) }
$files = @(git -C $root -c core.quotepath=false ls-files --cached --others --exclude-standard -- '服务端WebSocket/*.cs' |
    Where-Object { !$removed.Contains($_) })
if ($LASTEXITCODE -or !$files.Count) { throw 'No server sources' }
$source = @($files | ForEach-Object { Join-Path $root $_ })
$source += "$BuildRoot/obj/GrandUMIServer/release/GrandUMIServer.GlobalUsings.g.cs"
. "$PSScriptRoot/lib/l12-history-dependencies.ps1"
$report = [L12.Tools.TypeDependencies]::Scan($source, $assemblies, $regexGenerator)
Test-L12HistoryDependencies $report.dependencies
if (!$report.selfCheck) { throw 'Missing semantic self-check' }
if ($SummaryOnly) {
    Write-Host "[L12] Server read boundaries passed ($($report.types) types, $($report.references) references)"
} else {
    $report | ConvertTo-Json -Depth 5 -Compress
}
