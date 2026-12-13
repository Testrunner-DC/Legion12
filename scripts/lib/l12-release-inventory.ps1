# Read-only release inventory. None of these records are accepted by -Apply.
# Requires the path and process guards in clean-l12-generated.ps1.
function Get-L12ReleaseInventory {
    param([string]$Directory, [string]$Head, [string[]]$Required, [string[]]$Pending,
          [int]$Keep, [DateTime]$CutoffUtc, [array]$ProcessSnapshot)
    Assert-PlainPath $Directory
    if (-not ('L12PreviewAllocation' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
public static class L12PreviewAllocation {
    [StructLayout(LayoutKind.Sequential)]
    private struct Info {
        public long AllocationSize, EndOfFile;
        public uint Links;
        public byte Pending, Directory;
    }
    [DllImport("kernel32.dll", SetLastError=true)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle h, int kind, out Info result, uint length);
    public static long Read(string path) {
        using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
            Info result;
            if (!GetFileInformationByHandleEx(stream.SafeFileHandle, 1, out result, (uint)Marshal.SizeOf(typeof(Info)))
                || result.Links != 1 || result.Pending != 0 || result.AllocationSize < 0)
                throw new IOException("Unknown allocation or shared file");
            return result.AllocationSize;
        }
    }
}
'@
    }
    $dirs = @(Get-ChildItem -LiteralPath $Directory -Force -Directory |
        Where-Object Name -Match '^[a-fA-F0-9]{40}$' | Sort-Object LastWriteTimeUtc -Descending)
    $retained = @($Head) + $Required + $Pending + @($dirs | Select-Object -First $Keep | ForEach-Object Name)
    $pinned = $Required.Count -eq 3 -and @($Required + $Pending | Where-Object { $_ -notmatch '^[a-fA-F0-9]{40}$' }).Count -eq 0
    $rows = foreach ($dir in $dirs) {
        $id = $dir.Name
        $record = [ordered]@{
            commit=$id; schema=$null; status='unknown'; reason='unverified'; hashesVerified=$false
            logicalBytes=$null; allocatedBytes=$null; estimatedReclaimableBytes=0L
            files=@(); busyOrUncertain=$null
        }
        try {
            # Refuse links before looking inside. Never follow a location chosen by the manifest.
            Assert-PlainPath $dir.FullName
            $files = @(Get-ChildItem -LiteralPath $dir.FullName -Force)
            if (@($files | Where-Object { $_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) }).Count) {
                throw 'unexpected tree'
            }
            $record.files = @($files | ForEach-Object Name)
            $record.busyOrUncertain = Test-InUse $dir.FullName $ProcessSnapshot
            $record.logicalBytes = [long](($files | Measure-Object Length -Sum).Sum)
            $record.reason = 'allocation-unknown-or-shared'
            [long]$allocated = 0
            foreach ($file in $files) { $allocated += [L12PreviewAllocation]::Read($file.FullName) }
            $record.allocatedBytes = $allocated
            if (@($files | Where-Object Name -Match '^(PINNED|FAILED|FAILURE|\.keep)(\..*)?$').Count) {
                $record.status='protected'; $record.reason='protected-evidence'
                [pscustomobject]$record
                continue
            }
            $record.reason = 'manifest'
            $manifestPath = Join-Path $dir.FullName "l12-release-$id.json"
            Assert-PlainPath $manifestPath
            if ((Get-Item -LiteralPath $manifestPath).Length -gt 1MB) { throw 'oversized manifest' }
            $doc = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
            if (($doc.schema -isnot [int] -and $doc.schema -isnot [long]) -or $doc.schema -notin 1,3 -or
                $doc.commit -isnot [string] -or $doc.commit -ne $id) { throw 'invalid manifest' }
            $record.schema = $doc.schema
            $archive = Join-Path $dir.FullName "l12-release-$id.tar.gz"
            $allowed = @("l12-release-$id.json","l12-release-$id.tar.gz")
            $record.reason = 'archive-binding'
            if ($doc.schema -eq 3) {
                if ($doc.cardAssetsHash -isnot [string] -or $doc.cardAssetsHash -notmatch '^[a-f0-9]{64}$' -or
                    $doc.runtimeDataCompatibility -ne 'l12-runtime-v1' -or $doc.runtimeSourceCompatibility -notmatch '^[a-f0-9]{64}$' -or
                    ($doc.deploymentDrainProtocol -isnot [int] -and $doc.deploymentDrainProtocol -isnot [long]) -or
                    $doc.deploymentDrainProtocol -ne 1 -or $doc.requiresExternalStopPermit -isnot [bool] -or
                    -not $doc.requiresExternalStopPermit) { throw 'unsupported release' }
                $cardName = "l12-card-assets-$($doc.cardAssetsHash).tar.gz"
                $card = Join-Path $dir.FullName $cardName
                $allowed += $cardName
            } else {
                $cardName = [IO.Path]::GetFileName([string]$doc.cardAssetsArchive)
                if ($cardName -notmatch '^l12-card-assets-([a-f0-9]{40}|[a-f0-9]{64})\.tar\.gz$') { throw 'legacy card name' }
                # Legacy shared files are not part of a directory's reclaimable space.
                $card = Join-Path $Directory $cardName
            }
            foreach ($part in @(@($archive,$doc.releaseArchive,$doc.releaseSha256),@($card,$doc.cardAssetsArchive,$doc.cardAssetsSha256))) {
                if ($part[1] -isnot [string] -or $part[1] -ne $part[0] -or $part[2] -isnot [string] -or
                    $part[2] -notmatch '^[a-f0-9]{64}$') { throw 'invalid path or digest' }
                $record.reason = 'missing-or-linked-archive'
                Assert-PlainPath $part[0]
                $record.reason = 'archive-hash'
                if ((Get-FileHash -LiteralPath $part[0] -Algorithm SHA256).Hash -ne $part[2]) { throw 'checksum mismatch' }
                $record.reason = 'archive-binding'
            }
            # Reject concurrent replacements or new sidecars during hashing.
            $record.reason = 'changed-during-read'
            $after = @(Get-ChildItem -LiteralPath $dir.FullName -Force)
            if ($after.Count -ne $files.Count) { throw 'Directory changed' }
            foreach ($file in $files) {
                $now = Get-Item -LiteralPath $file.FullName -Force
                if (($now.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
                    $now.Length -ne $file.Length -or $now.LastWriteTimeUtc -ne $file.LastWriteTimeUtc) { throw 'File changed' }
            }
            $record.hashesVerified = $true
            $extra = @($files | Where-Object { $_.Name -notin $allowed })
            if ($extra.Count) {
                # Sidecars are evidence, not proof the whole directory is disposable.
                $record.status='protected'; $record.reason='sidecars'
                if (@($extra | Where-Object { $_.Name -notin 'stage-cache.json','generatedPlayerRelease.ts' -and
                    $_.Name -notmatch "^player-release-[a-f0-9]{40}-$id\.json$" }).Count) {
                    $record.status='unknown'; $record.reason='unknown-files'
                }
            } elseif ($retained -contains $id) {
                $record.status='protected'; $record.reason='pin-or-recent'
            } elseif ($dir.LastWriteTimeUtc -gt $CutoffUtc -or @($files | Where-Object LastWriteTimeUtc -GT $CutoffUtc).Count) {
                $record.status='protected'; $record.reason='minimum-age'
            } elseif ($record.busyOrUncertain) {
                $record.status='busy'; $record.reason='active-or-not-excludable'
            } else {
                $record.status='regenerable'; $record.reason='verified-unretained'
            }
        } catch {
            # No error or raw process command is included in the portable report.
            $record.status='unknown'
        }
        [pscustomobject]$record
    }
    $rows = @($rows)
    foreach ($id in $Required) {
        if (@($rows | Where-Object { $_.commit -eq $id -and $_.hashesVerified -and $_.status -eq 'protected' }).Count -ne 1) {
            $pinned = $false
        }
    }
    [long]$logical=0; [long]$allocatedTotal=0; [long]$reclaimable=0
    foreach ($row in $rows) {
        $logical += $row.logicalBytes
        $allocatedTotal += $row.allocatedBytes
        if ($row.status -ne 'regenerable') { continue }
        if (-not $pinned) {
            $row.status='protected'; $row.reason='pins-incomplete'
        } else {
            $row.estimatedReclaimableBytes = $row.allocatedBytes
            $reclaimable += $row.estimatedReclaimableBytes
        }
    }
    [pscustomobject]@{
        schema=1; previewOnly=$true; checkoutHead=$Head; pinsVerified=$pinned; directoryCount=$rows.Count
        knownLogicalBytes=$logical; knownAllocatedBytes=$allocatedTotal; estimatedReclaimableBytes=$reclaimable
        incompleteMeasurements=@($rows | Where-Object { $null -eq $_.allocatedBytes }).Count
        directories=$rows
    }
}
