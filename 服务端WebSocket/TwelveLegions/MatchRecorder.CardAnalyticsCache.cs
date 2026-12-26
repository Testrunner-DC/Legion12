using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    private const int MaximumAnalyticsCacheEntries = 32;
    private static readonly TimeSpan AnalyticsCacheTtl = TimeSpan.FromSeconds(30);
    private readonly object _analyticsResultCacheGate = new();
    private readonly Dictionary<string, AnalyticsResultCacheEntry> _analyticsResultCache =
        new(StringComparer.Ordinal);
    private long _analyticsResultCacheSequence;

    internal int AnalyticsResultCacheCount
    {
        get
        {
            lock (_analyticsResultCacheGate) return _analyticsResultCache.Count;
        }
    }

    private sealed record AnalyticsResultCacheEntry(
        long Epoch, DateTimeOffset ExpiresAt, long Sequence, object Value);

    private sealed record ScopedDetail(L12CardAnalyticsDetail Detail, string? Scope, DateTimeOffset? SharedUntil);

    // Use only successfully published detail entries. No separate cache or
    // per-match identities, and no extension of the original expiry on reuse.
    private (L12AnalyticsOutcomes Outcomes, DateTimeOffset ExpiresAt)? FindDetailOutcomes(string scope, long epoch)
    {
        lock (_analyticsResultCacheGate)
        {
            var now = _utcNow().ToUniversalTime();
            (L12AnalyticsOutcomes, DateTimeOffset)? latest = null;
            long sequence = 0;
            foreach (var entry in _analyticsResultCache.Values)
            {
                if (entry.Sequence <= sequence || entry.Epoch != epoch || entry.ExpiresAt <= now
                    || entry.Value is not ScopedDetail cached || cached.Scope != scope
                    || cached.Detail.Outcomes is not { } outcomes) continue;
                latest = (outcomes, entry.ExpiresAt);
                sequence = entry.Sequence;
            }
            return latest;
        }
    }

    private string AnalyticsResultCacheKey(string kind, L12CardAnalyticsQuery query,
        string? cardId = null)
        => JsonSerializer.Serialize(new
        {
            kind,
            cardId,
            query.Cursor,
            query.Limit,
            query.Page,
            query.Sort,
            query.Direction,
            query.MinimumSampleSize,
            query.Search,
            CandidateCardIds = query.CandidateCardIds?.OrderBy(value => value,
                StringComparer.OrdinalIgnoreCase).ToArray(),
            query.MasterId,
            query.ModeId,
            query.FromUtc,
            query.ToUtc,
            query.OpponentMasterId,
            query.Initiative,
            query.RulesVersion,
            query.EffectVersion,
            query.SeasonId,
            query.DisasterMode,
            query.DisasterPoolId,
            query.DisasterOrigin,
            query.ExcludeOutcomes,
            query.ExcludedMatchIds,
            query.ExcludedAccountIds,
        });

    private bool TryReadAnalyticsResultCache<T>(string key, out T? value)
        where T : class
    {
        var now = _utcNow().ToUniversalTime();
        var epoch = AnalyticsCacheEpoch;
        lock (_analyticsResultCacheGate)
        {
            if (_analyticsResultCache.TryGetValue(key, out var entry)
                && entry.Epoch == epoch && entry.ExpiresAt > now && entry.Value is T typed)
            {
                value = typed;
                return true;
            }
            _analyticsResultCache.Remove(key);
        }
        value = null;
        return false;
    }

    private void StoreAnalyticsResultCache<T>(string key, T value, long expectedEpoch)
        where T : class
    {
        var now = _utcNow().ToUniversalTime();
        lock (_analyticsResultCacheGate)
        {
            if (AnalyticsCacheEpoch != expectedEpoch) return;
            foreach (var expired in _analyticsResultCache
                         .Where(pair => pair.Value.ExpiresAt <= now
                             || pair.Value.Epoch != AnalyticsCacheEpoch)
                         .Select(pair => pair.Key).ToArray())
                _analyticsResultCache.Remove(expired);
            while (_analyticsResultCache.Count >= MaximumAnalyticsCacheEntries)
            {
                var oldest = _analyticsResultCache.MinBy(pair => pair.Value.Sequence).Key;
                _analyticsResultCache.Remove(oldest);
            }
            var expiresAt = now.Add(AnalyticsCacheTtl);
            if (value is ScopedDetail { SharedUntil: { } until } && until < expiresAt) expiresAt = until;
            _analyticsResultCache[key] = new AnalyticsResultCacheEntry(expectedEpoch,
                expiresAt, Interlocked.Increment(ref _analyticsResultCacheSequence), value);
        }
    }
}
