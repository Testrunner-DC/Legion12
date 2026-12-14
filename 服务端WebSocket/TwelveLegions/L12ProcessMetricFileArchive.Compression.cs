using System.IO.Compression;
using System.Security.Cryptography;

namespace TwelveLegions.Server;

internal sealed partial class L12ProcessMetricFileArchive
{
    // Read support does not depend on the write flag. Retain two hot UTC days
    // and never change a current stream, a pin, or a partially owned directory.
    internal bool CompressClosedDays { get; init; }
    internal Action<Exception>? CompressionError { get; init; }
    private DateTime _nextCompressionUtc;
    private const long MaxCompactBytes = 24L << 20;
    private readonly HashSet<string> _skipCompression = new(PathComparer);

    private static bool TryParseArchiveName(string name, out string instance)
    {
        instance = "";
        if (name.Length != 32 + 2 * 65 + 9 || !name.EndsWith(".jsonl.gz", StringComparison.Ordinal))
            return false;
        var parts = name.Split('.');
        return parts.Length == 5 && parts[1].Length == 64 && parts[2].Length == 64
            && parts[1].All(char.IsAsciiHexDigitLower) && parts[2].All(char.IsAsciiHexDigitLower)
            && TryParseSegment(parts[0] + SegmentSuffix, out instance);
    }

    private static string Digest(Stream input) => Convert.ToHexStringLower(SHA256.HashData(input));

    // Limit expanded data before passing it to the existing strict record validator.
    // Check both hashes: some gzip readers accept a missing trailer at EOF.
    private static bool VerifyArchive(FileStream input, string name, long limit, out string rawDigest)
    {
        rawDigest = "";
        if (!TryParseArchiveName(name, out _)) return false;
        var parts = name.Split('.');
        if (Digest(input) != parts[2]) return false;
        input.Position = 0;
        using var expanded = new GZipStream(input, CompressionMode.Decompress, leaveOpen: true);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> buffer = stackalloc byte[8192];
        var remaining = Math.Min(limit, MaxCompactBytes);
        int count;
        while ((count = expanded.Read(buffer)) > 0)
        {
            if ((remaining -= count) < 0) return false;
            hash.AppendData(buffer[..count]);
        }
        rawDigest = Convert.ToHexStringLower(hash.GetHashAndReset());
        input.Position = 0;
        return rawDigest == parts[1];
    }

    private void CompactOneClosedSegment(DateTime now, CancellationToken cancellationToken)
    {
        if (!CompressClosedDays || now < _nextCompressionUtc || cancellationToken.IsCancellationRequested) return;
        try
        {
            _nextCompressionUtc = now.AddSeconds(30);
            if (!TryScan(out var scan)) return;
            var today = now.Date;
            foreach (var day in scan.Days.OrderBy(entry => entry.Day))
            {
                if (!day.StructurallyOwned || day.Pinned || day.Day >= today.AddDays(-1)
                    || day.Day < today.AddDays(-7) || KnownInvalid(day)) continue;
                var segment = day.Segments.FirstOrDefault(row =>
                    row.Path.EndsWith(SegmentSuffix, StringComparison.Ordinal)
                    && row.Length is > 0 and <= MaxCompactBytes && !_skipCompression.Contains(row.Path)
                    && !string.Equals(_currentSegmentPath, row.Path, PathComparison));
                if (segment is null || !TryValidateOwnedDay(day)) continue;
                // Budget the transient second copy as well as the final name.
                var reserve = segment.Length + 65536;
                if (scan.TotalBytes > _rootCapacityBytes - reserve
                    || day.TotalBytes > _dailyCapacityBytes - reserve) continue;
                CompactSegment(day, segment, cancellationToken);
                return;
            }
            _nextCompressionUtc = now.AddMinutes(10);
        }
        catch (Exception error)
        {
            _nextCompressionUtc = now.AddMinutes(10);
            CompressionError?.Invoke(error);
        }
    }

    private void CompactSegment(DayEntry day, SegmentEntry original, CancellationToken token)
    {
        // A crash before the final unlink may leave two files. Duplicate instance
        // names or unfinished files make the entire day ineligible for retirement.
        var work = Path.Combine(day.Path, Guid.NewGuid().ToString("N") + ".partial");
        string raw, compressed;
        bool ownTemp = false;
        try
        {
            using (var input = File.OpenRead(original.Path))
            using (var output = new FileStream(work, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                ownTemp = true;
                if (input.Length != original.Length) return;
                raw = Digest(input);
                input.Position = 0;
                using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
                    input.CopyTo(gzip);
                if (output.Length >= input.Length)
                {
                    if (_skipCompression.Count < _maximumEntries) _skipCompression.Add(original.Path);
                    return;
                }
                output.Flush(flushToDisk: true);
                output.Position = 0;
                compressed = Digest(output);
            }
            var name = $"{original.Instance}.{raw}.{compressed}.jsonl.gz";
            var destination = Path.Combine(day.Path, name);
            using (var verify = File.OpenRead(work))
                if (!VerifyArchive(verify, name, _dailyCapacityBytes, out _))
                    throw new InvalidDataException("进程指标压缩回读不一致");
            if (token.IsCancellationRequested || HasReparsePointInExistingPath(work)) return;
            File.Move(work, destination, overwrite: false);
            ownTemp = false;
            // Recheck the unmodified source, the committed archive and the pin after
            // publication. On doubt keep both; never overwrite a previous archive.
            var count = 0;
            if (!TryScan(out _) || !TryScanDay(new DirectoryInfo(day.Path), day.Day, ref count, out var current)
                || current.Pinned || current.Segments.Count != day.Segments.Count + 1
                || !current.Segments.Contains(original)
                || !day.Segments.All(current.Segments.Contains)
                || Directory.EnumerateFileSystemEntries(day.Path).Count() != current.Segments.Count + 1
                || !ExactMarker(Path.Combine(day.Path, OwnershipMarkerName))) return;
            var archived = current.Segments.Single(item => string.Equals(item.Path, destination, PathComparison));
            if (!TryValidateSegment(archived, day.Day, requireFreshContent: true)) return;
            using (var source = File.OpenRead(original.Path))
                if (Digest(source) != raw) return;
            if (!token.IsCancellationRequested && !File.Exists(Path.Combine(day.Path, PinFileName))
                && !HasReparsePointInExistingPath(original.Path) && !HasReparsePointInExistingPath(destination))
            {
                File.Delete(original.Path);
                _validationCache.Remove(original.Path);
            }
        }
        finally
        {
            if (ownTemp && !HasReparsePointInExistingPath(work)) File.Delete(work);
        }
    }
}
