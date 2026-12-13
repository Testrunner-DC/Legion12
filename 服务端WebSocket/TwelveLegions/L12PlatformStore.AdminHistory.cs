using System.Globalization;

namespace TwelveLegions.Server;

internal sealed record L12HistoryPage<T>(IReadOnlyList<T> Items, string? NextCursor);

internal readonly record struct L12HistoryKey(DateTimeOffset Time, string Id) : IComparable<L12HistoryKey>
{
    public int CompareTo(L12HistoryKey other)
    {
        var time = Time.CompareTo(other.Time);
        return time != 0 ? time : string.CompareOrdinal(Id, other.Id);
    }

    public string Encode() => $"{Time:O}|{Id}";

    public static bool TryParse(string? value, out L12HistoryKey? key)
    {
        key = null;
        if (string.IsNullOrEmpty(value)) return true;
        var split = value.IndexOf('|');
        if (value.Length > 512 || split < 1 || split == value.Length - 1
            || !DateTimeOffset.TryParseExact(value[..split], "O", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time)) return false;
        key = new(time, value[(split + 1)..]);
        return true;
    }
}

public sealed partial class L12PlatformStore
{
    // Keep only the best N references under the existing store lock. No history-sized sort buffer.
    private static L12HistoryPage<TView> HistoryPage<TRow, TView>(IEnumerable<TRow> rows, int limit,
        L12HistoryKey? after, Func<TRow, L12HistoryKey> key, Func<TRow, TView> project)
    {
        var heap = new PriorityQueue<TRow, L12HistoryKey>(limit);
        var more = false;
        foreach (var row in rows)
        {
            var current = key(row);
            if (after is { } bound && current.CompareTo(bound) >= 0) continue;
            if (heap.Count < limit) heap.Enqueue(row, current);
            else
            {
                more = true;
                heap.EnqueueDequeue(row, current);
            }
        }
        var items = new TView[heap.Count];
        string? cursor = null;
        while (heap.TryDequeue(out var row, out var position))
        {
            if (more) cursor ??= position.Encode();
            items[heap.Count] = project(row);
        }
        return new(items, cursor);
    }
}
