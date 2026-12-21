namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // Only requested, closed Beijing weeks/months. No extra scheduled scans.
    // Distinct from the published environment and the real-time result cache.
    private sealed record ClosedSummary(string Key, DateTimeOffset Until, BalanceBundle Bundle);
    private readonly Dictionary<int,ClosedSummary> _closedSummaries = [];

    private async Task<BalanceBundle> ReadClosedSummaryAsync(L12CardAnalyticsQuery scope,
        CancellationToken token, CardAnalyticsRequestTiming timing, string? snapshot)
    {
        var now = _utcNow();
        var end = scope.ToUtc;
        var days = end != null && scope.FromUtc == end.Value.AddDays(-7) ? 7
            : end != null && scope.FromUtc == end.Value.AddDays(-30) ? 30 : 0;
        if (days == 0 || end!.Value.TimeOfDay != TimeSpan.FromHours(16) || end.Value > now
            || scope.EffectVersion != null || scope.SeasonId != null || scope.RulesVersion != null
            || scope.ExcludeOutcomes != null || scope.MinimumSampleSize != 10)
            throw new ArgumentException("仅支持完整北京日的全部版本近 7 或 30 日汇总");

        var key = AnalyticsResultCacheKey("closed-balance",scope);
        long revision;
        lock (_balanceGate)
        {
            revision = _balanceRevision;
            if (_closedSummaries.TryGetValue(days,out var cached) && cached.Key == key && now < cached.Until)
            {
                if (snapshot != null) cached.Bundle.CheckSnapshot(snapshot);
                timing.MarkCacheHit();
                return cached.Bundle;
            }
        }
        if (snapshot != null)
            throw new CardAnalyticsUnavailableException("balance_changed","汇总已过期，请刷新后再查看",409);

        // Reuse the frozen-window worker epoch. Ordinary settlements cannot cancel
        // this scan; redactions and corrections invalidate both the job and publication.
        var bundle = await ComputeBalanceAsync(scope,token,timing,true);
        token.ThrowIfCancellationRequested();
        lock (_balanceGate)
        {
            if (revision != _balanceRevision) throw CardAnalyticsUnavailableException.Changed();
            if (_closedSummaries.TryGetValue(days,out var winner) && winner.Key == key && _utcNow() < winner.Until)
                return winner.Bundle;
            _closedSummaries[days] = new(key,now.AddMinutes(3),bundle);
        }
        return bundle;
    }
}
