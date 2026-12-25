using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

// Only aggregate counts leave the recorder. Reuse the same eligible seats for the
// environment, matchups and all card comparisons, including outcome exclusions.
public sealed partial class MatchRecorder
{
    private Task<BalanceBundle> ComputeBalanceAsync(L12CardAnalyticsQuery scope,
        CancellationToken token, CardAnalyticsRequestTiming timing, bool preparing)
        => ExecuteBalanceAsync(scope, token, timing, preparing ? "scheduled-balance" : "custom-balance",
            execution => ComputeBalance(execution, scope, preparing), preparing);

    private async Task<T> ExecuteBalanceAsync<T>(L12CardAnalyticsQuery scope, CancellationToken token,
        CardAnalyticsRequestTiming timing, string kind, Func<CardAnalyticsExecution, T> compute, bool preparing = false)
        where T : class
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(CardAnalyticsHardBudget);
        var epoch = CardJobEpoch(preparing);
        try
        {
            return (await ExecuteCardAnalyticsAsync<T>(AnalyticsResultCacheKey(kind, scope), epoch, budget.Token,
                timing, compute, cacheResult: !preparing, scheduled: preparing))!;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            if (CardJobEpoch(preparing) != epoch) throw CardAnalyticsUnavailableException.Changed();
            throw CardAnalyticsUnavailableException.TimedOut();
        }
        finally { timing.SetTotal(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); }
    }

    private static BalanceCardPool ComputeBalanceCards(CardAnalyticsExecution execution, L12CardAnalyticsQuery scope)
    {
        // Bounded full pool. Never label a partial page as an environment scan.
        var page = ComputeCardAnalyticsPage(execution, scope with { Limit = 2048 });
        if (page.Total != page.Items.Count)
            throw new ArgumentException("超出总览单卡分析上限，请提高最低样本量");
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
                structure?.MaximumPlayerContribution, item.GihWinRate, item.GnsWinRate,
                delta.HasValue ? group?.WinRate : null);
        }).OrderByDescending(x => x.Priority).ThenByDescending(x => x.SampleSize)
          .ThenBy(x => x.CardId, StringComparer.Ordinal).ToArray();
        return new BalanceCardPool(cards, page.Summary, scope.MasterId);
    }

    private static BalanceBundle ComputeBalance(CardAnalyticsExecution execution, L12CardAnalyticsQuery scope, bool preparing)
    {
        var pool = ComputeBalanceCards(execution, scope);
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
        var quality = execution.Measure(CardAnalyticsStage.Coverage, () => ReadBalanceQuality(db, tx, pool.Cards));
        var daily = ReadBalanceDays(db, tx);
        execution.Check();
        var fallback = preparing && env.Matches == 0 && scope.EffectVersion is not null
            ? FindBalanceFallback(db, tx, scope) : null;
        tx.Commit();
        execution.Check();
        return new BalanceBundle(env, masters, pairs, pool,
            quality, daily, fallback);
    }

    private sealed record BalanceCard(string CardId, long SampleSize, long Wins, long GihSamples, long GnsSamples,
        long UnknownHandSamples, long NotStartedSamples, double? InHandWinRateDelta,
        L12AnalyticsConfidenceInterval? Interval, double? Delta, long? Carried, long? Compared, long? Excluded,
        long? Players, long? Known, long? Peak, double? GihWinRate, double? GnsWinRate, double? ComparisonWinRate)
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
        IReadOnlyList<L12MasterMatchup> pairs, BalanceCardPool pool,
        BalanceQuality quality, List<BalanceDay>? daily, string? fallbackVersion)
    {
        private readonly object[] _masters = masters.ToArray();

        public L12EnvironmentSummary Population => environment;
        public string? FallbackVersion => fallbackVersion;

        public void CheckSnapshot(string? snapshot)
        {
            if (snapshot != pool.Id)
                throw new CardAnalyticsUnavailableException("balance_changed","总览已更新，请刷新后再查看",409);
        }

        public object Slice(string? group, int page, string? snapshot, bool scheduled, string? through, bool previous,
            string? fallbackFrom, string? sort, string? direction)
        {
            if (group is null)
                return new { Environment = environment, Masters = _masters, Matchups = pairs,
                    Cards = pool.Alerts.Take(5).ToArray(), Total = pool.Cards.Length, AlertCount = pool.Alerts.Length,
                    HandCount = pool.HandCount, CarriedCount = pool.CarriedCount, Snapshot = pool.Id, pool.Generated,
                    Scheduled = scheduled, Through = through, Previous = previous, pool.Summary.Outcomes, pool.Summary.VersionScope,
                    Minimum = pool.Minimum, Quality = quality, Daily = daily, FallbackFrom = fallbackFrom };
            if (scheduled) CheckSnapshot(snapshot);
            return pool.Slice(group, page, sort, direction);
        }
    }

    // A master query only builds the selected seats' card pool. No global
    // matchups, scheduled snapshot or daily summaries are reused or updated.
    private sealed class BalanceCardPool(BalanceCard[] cards, L12CardAnalyticsPageSummary summary, string? masterId)
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public DateTimeOffset Generated { get; } = DateTimeOffset.UtcNow;
        public L12CardAnalyticsPageSummary Summary => summary;
        public int Minimum => Math.Max(30, summary.MinimumSampleSize);
        public BalanceCard[] Cards => cards;
        public BalanceCard[] Alerts { get; } = cards.Where(c => c.Priority > 0).ToArray();
        public int HandCount { get; } = cards.Count(c => c.InHandWinRateDelta.HasValue);
        public int CarriedCount { get; } = cards.Count(c => c.Delta.HasValue);
        private readonly BalanceCard[] _common = cards.Where(c => c.SampleSize >= summary.SampleSize * .8
            && (c.Compared ?? 0) < Math.Max(30, summary.MinimumSampleSize)).ToArray();

        public object Slice(string group, int page, string? sort, string? direction)
        {
            if (page is < 1 or > 200) throw new ArgumentException("单卡页码超出范围");
            var minimum = Minimum;
            var filtered = group switch
            {
                "alerts" => Alerts,
                "common" => _common,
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
                Page = page, Group = group, Snapshot = Id, Generated, MasterId = masterId,
                EligibleSamples = summary.SampleSize, CardCount = cards.Length, CommonCount = _common.Length,
                HandCount, CarriedCount, AlertCount = Alerts.Length };
        }
    }
}
