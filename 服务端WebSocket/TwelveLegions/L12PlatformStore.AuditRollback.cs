using System.IO.Compression;
using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // Each range belongs to its own validated hot rollback member, never to SQL.
    // Keep offsets, not slices: the next generation cannot pin an old snapshot.
    private sealed record AuditBlock(int Offset, int Length, AuditContentIdentity[] Rows)
    {
        internal bool Matches(List<AdminAuditRow> rows, int start, int count)
        {
            if (Rows.Length != count) return false;
            for (int i = 0; i < count; i++)
                if (Rows[i] != AuditContentIdentity.Capture(rows[start + i])) return false;
            return true;
        }
    }

    private static bool PartitionAudit(List<AdminAuditRow> rows)
    {
        if (rows.Count >= 256) return true;
        long chars = 0;
        foreach (var row in rows)
        {
            chars += (long)(row.Target?.Length ?? 0) + (row.FromValue?.Length ?? 0)
                + (row.ToValue?.Length ?? 0) + (row.Comment?.Length ?? 0);
            if (chars >= 64 * 1024) return true;
        }
        return false;
    }

    // Keep the middle blocks aligned when the newest entries push older rows
    // down the window. A guessed alignment can only miss: compare every field,
    // including the timestamp offset, and both JSON delimiters before reuse.
    private static AuditBlock[] WriteRollbackAudit(L12SegmentedWriteBuffer hot, List<AdminAuditRow> rows,
        byte[] prior, AuditBlock[]? blocks)
    {
        const int width = 128;
        const int header = 64;
        int shift = blocks is { Length: > 0 }
            ? rows.FindIndex(row => row.Id == blocks[0].Rows[0].Id) : -1;
        int leading = shift < 0 ? width : blocks![0].Rows.Length + shift;
        int first = (leading - 1) % width + 1;
        int addedBlocks = (leading - 1) / width;
        var next = new List<AuditBlock>(rows.Count / width + 2);
        for (int start = 0; start < rows.Count;)
        {
            int count = Math.Min(start == 0 ? first : width, rows.Count - start);
            int offset = checked(header + (int)hot.Length);
            bool last = start + count == rows.Count;
            int previous = next.Count - addedBlocks;
            if (shift >= 0 && (uint)previous < (uint)blocks!.Length
                && (previous == 0) == (start == 0) && (previous == blocks.Length - 1) == last
                && blocks[previous] is var block && block.Matches(rows, start, count))
            {
                hot.Write(prior.AsSpan(block.Offset, block.Length));
                next.Add(block.Offset == offset ? block : block with { Offset = offset });
            }
            else
            {
                var identities = new AuditContentIdentity[count];
                using (var output = new GZipStream(hot, CompressionLevel.Fastest, leaveOpen: true))
                {
                    if (start == 0) output.Write(",\"AdminAudit\":["u8);
                    for (int i = 0; i < count; i++)
                    {
                        if (start + i != 0) output.WriteByte((byte)',');
                        var row = rows[start + i];
                        identities[i] = AuditContentIdentity.Capture(row);
                        JsonSerializer.Serialize(output, row, PlatformMigrationJsonOptions);
                    }
                    if (last) output.WriteByte((byte)']');
                }
                next.Add(new AuditBlock(offset, checked(header + (int)hot.Length - offset), identities));
            }
            start += count;
        }
        return next.ToArray();
    }
}
