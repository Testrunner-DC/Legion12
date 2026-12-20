using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

// Only aggregate counts leave the recorder. Reuse the same eligible seats for the
// environment, matchups and all card comparisons, including outcome exclusions.
public sealed partial class MatchRecorder
{
    private async Task<BalanceBundle> ComputeBalanceAsync(L12CardAnalyticsQuery scope,
        CancellationToken token, CardAnalyticsRequestTiming timing, bool preparing)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(CardAnalyticsHardBudget);
        var epoch = CardJobEpoch(preparing);
        try
        {
            return (await ExecuteCardAnalyticsAsync<BalanceBundle>(AnalyticsResultCacheKey(
                preparing ? "scheduled-balance" : "custom-balance", scope), epoch, budget.Token,
                timing, execution => ComputeBalance(execution, scope, preparing), cacheResult: !preparing, scheduled: preparing))!;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            if (CardJobEpoch(preparing) != epoch) throw CardAnalyticsUnavailableException.Changed();
            throw CardAnalyticsUnavailableException.TimedOut();
        }
        finally { timing.SetTotal(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); }
    }

    private static BalanceBundle ComputeBalance(CardAnalyticsExecution execution, L12CardAnalyticsQuery scope, bool preparing)
    {
        // Bounded full pool. Never label a partial page as an environment scan.
        var page = ComputeCardAnalyticsPage(execution, scope with { Limit = 2048 });
        if (page.Total != page.Items.Count)
            throw new ArgumentException("超出总览单卡分析上限，请提高最低样本量");
        execution.Check();
        var db = execution.Connection;
        using var tx = db.BeginTransaction(deferred: true);
        var env = ReadEnvironmentSummary(db, tx, scope);
        var pairs = ReadMasterMatchupsAsync(db, Math.Max(30, scope.MinimumSampleSize), tx)
            .GetAwaiter().GetResult();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            WITH contributors AS (
                SELECT master_id, NULLIF(lower(trim(account_id)),'') player, COUNT(*) n,
                       SUM(winner=player_index) wins
                FROM temp.l12_analytics_eligible
                WHERE NULLIF(trim(master_id),'') IS NOT NULL
                GROUP BY master_id, NULLIF(lower(trim(account_id)),'')
            )
            SELECT master_id, SUM(n), SUM(wins), COUNT(player),
                   SUM(CASE WHEN player IS NOT NULL THEN n ELSE 0 END),
                   MAX(CASE WHEN player IS NOT NULL THEN n ELSE 0 END)
            FROM contributors GROUP BY master_id ORDER BY SUM(n) DESC, master_id;
            """;
        var masters = new List<object>();
        using (var rows = cmd.ExecuteReader())
            while (rows.Read())
                masters.Add(new { MasterId = rows.GetString(0), Samples = rows.GetInt64(1),
                    Wins = rows.GetInt64(2), Players = rows.GetInt64(3),
                    Known = rows.GetInt64(4), Peak = rows.GetInt64(5) });
        execution.Check();
        var minimum = Math.Max(30, scope.MinimumSampleSize);
        var cards = page.Items.Select(item =>
        {
            var group = item.Comparison;
            var structure = item.SampleStructure;
            var delta = group != null && group.CarriedSamples >= minimum && group.ComparisonSamples >= minimum
                ? group.Delta : null;
            return new BalanceCard(item.CardId, item.SampleSize, item.Wins, item.GihSamples, item.GnsSamples,
                item.UnknownHandSamples, item.NotStartedSamples, item.InHandWinRateDelta,
                item.InHandWinRateDeltaConfidence, delta, group?.CarriedSamples, group?.ComparisonSamples,
                group?.ExcludedIncludedSamples, structure?.DistinctPlayers, structure?.KnownPlayerSamples,
                structure?.MaximumPlayerContribution);
        }).OrderByDescending(x => x.Priority).ThenByDescending(x => x.SampleSize)
          .ThenBy(x => x.CardId, StringComparer.Ordinal).ToArray();
        var quality = execution.Measure(CardAnalyticsStage.Coverage, () => ReadBalanceQuality(db, tx, cards));
        var daily = ReadBalanceDays(db, tx);
        execution.Check();
        var fallback = preparing && env.Matches == 0 && scope.EffectVersion is not null
            ? FindBalanceFallback(db, tx, scope) : null;
        tx.Commit();
        execution.Check();
        return new BalanceBundle(env, masters, pairs, cards, page.Summary, minimum, DateTimeOffset.UtcNow,
            quality, daily, fallback);
    }

    private sealed record BalanceCard(string CardId, long SampleSize, long Wins, long GihSamples, long GnsSamples,
        long UnknownHandSamples, long NotStartedSamples, double? InHandWinRateDelta,
        L12AnalyticsConfidenceInterval? Interval, double? Delta, long? Carried, long? Compared, long? Excluded,
        long? Players, long? Known, long? Peak)
    {
        public int Priority
        {
            get
            {
                var h = Math.Abs(InHandWinRateDelta ?? 0);
                var d = Math.Abs(Delta ?? 0);
                if (h < .08 && d < .05) return 0;
                return h >= .08 && d >= .05 && (h >= .12 || d >= .08)
                    && InHandWinRateDelta * Delta > 0 && (Interval is { Low: > 0 } or { High: < 0 })
                    && GihSamples + GnsSamples >= .8 * SampleSize
                    && Known >= .8 * SampleSize && Peak * 4 <= Known ? 2 : 1;
            }
        }
    }

    // Prepared pools are shared between readers. Stable ties keep the original
    // deterministic ID/signature order and missing values follow valid zeroes.
    private static IEnumerable<T> BalanceOrder<T>(T[] rows, Func<T, double?>? metric, string? direction)
    {
        if (metric is null) return rows;
        var ascending = direction == "asc";
        return rows.OrderBy(row => metric(row) is double n ? ascending ? n : -n : double.PositiveInfinity);
    }

    private sealed class BalanceBundle(L12EnvironmentSummary environment, List<object> masters,
        IReadOnlyList<L12MasterMatchup> pairs, BalanceCard[] cards, L12CardAnalyticsPageSummary summary,
        int minimum, DateTimeOffset generated, BalanceQuality quality, List<BalanceDay>? daily, string? fallbackVersion)
    {
        private readonly string _id = Guid.NewGuid().ToString("N");
        private readonly BalanceCard[] _alerts = cards.Where(c => c.Priority > 0).ToArray();
        private readonly int _hand = cards.Count(c => c.InHandWinRateDelta.HasValue);
        private readonly int _carried = cards.Count(c => c.Delta.HasValue);
        private readonly object[] _masters = masters.ToArray();

        public L12EnvironmentSummary Population => environment;
        public string? FallbackVersion => fallbackVersion;

        public void CheckSnapshot(string? snapshot)
        {
            if (snapshot != _id)
                throw new CardAnalyticsUnavailableException("balance_changed","总览已更新，请刷新后再查看",409);
        }

        public object Slice(string? group, int page, string? snapshot, bool scheduled, string? through, bool previous,
            string? fallbackFrom, string? sort, string? direction)
        {
            if (group is null)
                return new { Environment = environment, Masters = _masters, Matchups = pairs,
                    Cards = _alerts.Take(5).ToArray(), Total = cards.Length, AlertCount = _alerts.Length,
                    HandCount = _hand, CarriedCount = _carried, Snapshot = _id, Generated = generated,
                    Scheduled = scheduled, Through = through, Previous = previous, summary.Outcomes, summary.VersionScope,
                    Minimum = minimum, Quality = quality, Daily = daily, FallbackFrom = fallbackFrom };
            if (page is < 1 or > 200) throw new ArgumentException("单卡页码超出范围");
            if (scheduled) CheckSnapshot(snapshot);
            var filtered = group switch
            {
                "alerts" => _alerts,
                "all" => cards,
                "hand-high" => cards.Where(c => c.InHandWinRateDelta >= .08).ToArray(),
                "hand-low" => cards.Where(c => c.InHandWinRateDelta <= -.08).ToArray(),
                "carry-high" => cards.Where(c => c.Delta >= .05).ToArray(),
                "carry-low" => cards.Where(c => c.Delta <= -.05).ToArray(),
                "unmatched" => cards.Where(c => c.Delta == null).ToArray(),
                "agree" => cards.Where(c => Math.Abs(c.Delta ?? 0) >= .05
                    && Math.Abs(c.InHandWinRateDelta ?? 0) >= .08 && c.Delta*c.InHandWinRateDelta > 0).ToArray(),
                _ => throw new ArgumentException("未知单卡分组")
            };
            var ordered = BalanceOrder<BalanceCard>(filtered, sort switch
            {
                "samples" or "inclusion-rate" => x => x.SampleSize,
                "win-rate" => x => x.SampleSize >= minimum ? (double)x.Wins / x.SampleSize : null,
                "delta" => x => x.Delta,
                "coverage" => x => x.SampleSize > 0 ? (double)(x.GihSamples + x.GnsSamples) / x.SampleSize : null,
                "iwd" => x => x.GihSamples >= minimum && x.GnsSamples >= minimum &&
                    x.GihSamples + x.GnsSamples + x.UnknownHandSamples + x.NotStartedSamples == x.SampleSize
                    ? x.InHandWinRateDelta : null,
                _ => null
            }, direction);
            return new { Items = ordered.Skip((page-1)*12).Take(12).ToArray(), Total = filtered.Length,
                Page = page, Group = group, Snapshot = _id, Generated = generated };
        }
    }
}
