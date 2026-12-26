# STORE-02. Read-only registration diagnostics, never an input to retirement.
# Presence means a directory exists. Do not open its contents, sum historical
# registration sizes, infer reclaimable bytes or create a retention receipt.
[CmdletBinding()]
param([string]$Root='D:\GPT\Legion12', [psobject]$Previous)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/../ops/windows/L12GeneratedStorage.ps1"
. "$PSScriptRoot/lib/l12-build-retirement.ps1"

function Test-L12SummaryPath([string]$Path,[switch]$File) {
    # Walk from the volume down. Unreadable, linked and wrong-kind objects
    # are unknown, never evidence that a bin has been removed.
    $cursor = [IO.Path]::GetPathRoot($Path)
    foreach ($part in $Path.Substring($cursor.Length).Split('\')) {
        $cursor = [IO.Path]::Combine($cursor,$part)
        try { $item = Get-Item -LiteralPath $cursor -Force -ErrorAction Stop }
        catch [System.Management.Automation.ItemNotFoundException] { return $false }
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'link' }
        if ($File -and $cursor -eq $Path) {
            if ($item.PSIsContainer -or $item.LinkType -or $item.Length -gt 1MB) { throw 'metadata' }
        } elseif (!$item.PSIsContainer) { throw 'directory' }
    }
    return $true
}

$base = [IO.Path]::GetFullPath($Root).TrimEnd('\')
$index = Get-L12BuildIndex $base
$cache = Join-Path $base 'cache/primary'
$records = [ordered]@{ total=0; retired=0; unknown=0; present=0; missing=0; reusedPresent=0; reusedMissing=0 }
$paths = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::OrdinalIgnoreCase)
if (Test-L12SummaryPath $index) {
    foreach ($file in Get-ChildItem -LiteralPath $index -Filter 'test-*.json' -Force) {
        $records.total++
        try {
            if ($file.BaseName -cnotmatch '^test-[0-9a-f]{32}$' -or !(Test-L12SummaryPath $file.FullName -File)) { throw 'index' }
            if (Test-L12SummaryPath "$($file.FullName).retired" -File) { $records.retired++; continue }
            $reused = Test-L12SummaryPath "$($file.FullName).reused" -File
            $entry = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
            if ($entry -is [array] -or ($entry.schema -isnot [int] -and $entry.schema -isnot [long]) -or $entry.schema -ne 1 -or
                $entry.build -isnot [string] -or $entry.receipt -isnot [string] -or
                $entry.digest -isnot [string] -or $entry.digest -cnotmatch '^[A-F0-9]{64}$' -or
                $entry.hash -isnot [string] -or $entry.hash -cnotmatch '^[A-F0-9]{64}$' -or
                ($entry.bytes -isnot [int] -and $entry.bytes -isnot [long]) -or $entry.bytes -le 0) { throw 'schema' }

            # Validate both paths lexically before following even a single component.
            $build = $entry.build
            $receipt = $entry.receipt
            if (!$build.StartsWith("$cache\",[StringComparison]::OrdinalIgnoreCase) -or
                $build.Substring($cache.Length+1) -notmatch '^[a-z0-9_-]+(?:\\[a-z0-9_-]+){1,6}$' -or
                !$receipt.StartsWith("$base\",[StringComparison]::OrdinalIgnoreCase) -or
                $receipt.Substring($base.Length+1) -notmatch '^(artifacts|cache\\primary)\\(?:[a-z0-9_-]+\\)+test-[a-f0-9]{32}\\receipt\.json$' -or
                $receipt -match '\\(bin|obj)\\' -or $build -match '\\(bin|obj)\\') { throw 'scope' }
            $null = Test-L12SummaryPath $build
            Assert-L12BuildLocation $base $build
            if (!(Test-L12SummaryPath $receipt -File)) { throw 'receipt' }
            $proof = Get-L12BuildProof $base $build $receipt
            if ($proof.run -cne $file.BaseName -or $proof.hash -cne $entry.hash) { throw 'binding' }
            if (!$paths.ContainsKey($build)) {
                $paths[$build] = [pscustomobject]@{present=(Test-L12SummaryPath "$build\bin");reused=$false}
            }
            $group = $paths[$build]
            $group.reused = $group.reused -or $reused
            if ($group.present) { $records.present++; if ($reused) { $records.reusedPresent++ } }
            else { $records.missing++; if ($reused) { $records.reusedMissing++ } }
        } catch { $records.unknown++ }
    }
}
$free = [IO.DriveInfo]::new('D').AvailableFreeSpace
[datetimeoffset]$now = [datetimeoffset]::UtcNow
$change = $null
if ($PSBoundParameters.ContainsKey('Previous')) {
    # Compare two observations of this drive. Concurrent writers also affect
    # free space, so this must not be reported as bytes saved by retirement.
    if ($Previous.drive -cne 'D' -or
        ($Previous.freeBytes -isnot [long] -and $Previous.freeBytes -isnot [int]) -or
        $Previous.freeBytes -lt 0 -or $Previous.freeBytes -gt [IO.DriveInfo]::new('D').TotalSize) {
        throw 'Invalid D drive baseline'
    }
    $before = [datetimeoffset]$Previous.capturedUtc
    if ($before -ge $now -or $before -eq [datetimeoffset]::MinValue) { throw 'Invalid baseline time' }
    $change = [pscustomobject]@{
        sinceUtc=$before.UtcDateTime.ToString('O')
        freeBytesDelta=$free-$Previous.freeBytes
    }
}
[pscustomobject]@{
    drive='D'
    capturedUtc=$now.ToString('O')
    change=$change
    freeBytes=$free
    gapTo40GiB=[math]::Max(0L,40GB-$free)
    records=[pscustomobject]$records
    distinctPaths=[pscustomobject]@{
        total=$paths.Count
        duplicates=$records.present+$records.missing-$paths.Count
        present=@($paths.Values | Where-Object present).Count
        missing=@($paths.Values | Where-Object { !$_.present }).Count
        reusedPresent=@($paths.Values | Where-Object { $_.reused -and $_.present }).Count
        reusedMissing=@($paths.Values | Where-Object { $_.reused -and !$_.present }).Count
    }
}
