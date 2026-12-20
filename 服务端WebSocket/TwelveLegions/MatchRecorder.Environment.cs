using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed record L12EnvironmentSummary(long Matches, long Samples, long KnownPlayerSamples,
    long DistinctPlayers, long FirstSamples, long FirstWins, long SecondSamples, long SecondWins,
    long TimedMatches, double? AverageSeconds, long ActiveDays, long IdentifiedMasters);
internal sealed record L12MasterShare(string MasterId, long ParticipantSamples);
internal sealed record L12PreviousEnvironment(L12EnvironmentSummary Environment, L12VersionScope VersionScope,
    IReadOnlyList<L12MasterShare> Shares, L12AnalyticsOutcomes? Outcomes);

public sealed partial class MatchRecorder
{
    private static L12EnvironmentSummary ReadEnvironmentSummary(SqliteConnection db, SqliteTransaction tx, L12CardAnalyticsQuery scope)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        // Compute elapsed time once per distinct match, even for mirrors and one-sided scopes.
        cmd.CommandText = """
            WITH ordered_games AS (
              SELECT match_id FROM temp.l12_analytics_eligible GROUP BY match_id),
            games AS (
              SELECT date(substr(m.started_utc,1,19),$zone) AS day,
                     (julianday(m.ended_utc)-julianday(m.started_utc))*86400 AS seconds
              FROM ordered_games g JOIN matches m ON m.match_id=g.match_id),
            times AS (
              SELECT COUNT(*) n,COUNT(DISTINCT day) days,COUNT(*) FILTER (WHERE seconds>=0) timed,
                     AVG(seconds) FILTER (WHERE seconds>=0) average FROM games),
            seats AS (
              SELECT COUNT(*) total, COUNT(NULLIF(trim(account_id),'')) known,
                     COUNT(DISTINCT lower(NULLIF(trim(account_id),''))) people,
                     COUNT(*) FILTER (WHERE first_player=player_index) first_n,
                     COUNT(*) FILTER (WHERE first_player=player_index AND winner=player_index) first_w,
                     COUNT(*) FILTER (WHERE first_player IN (0,1) AND first_player<>player_index) second_n,
                     COUNT(*) FILTER (WHERE first_player IN (0,1) AND first_player<>player_index AND winner=player_index) second_w,
                     COUNT(NULLIF(trim(master_id),'')) identified
              FROM temp.l12_analytics_eligible)
            SELECT n,total,known,people,first_n,first_w,second_n,second_w,timed,average,days,identified
            FROM times CROSS JOIN seats;
            """;
        cmd.Parameters.AddWithValue("$zone", BeijingWindow(scope) ? "+8 hours" : "+0 hours");
        using var rows = cmd.ExecuteReader();
        if (!rows.Read()) throw new InvalidDataException();
        return new(rows.GetInt64(0), rows.GetInt64(1), rows.GetInt64(2), rows.GetInt64(3),
            rows.GetInt64(4), rows.GetInt64(5), rows.GetInt64(6), rows.GetInt64(7),
            rows.GetInt64(8), rows.IsDBNull(9) ? null : Math.Round(rows.GetDouble(9), 1),
            rows.GetInt64(10), rows.GetInt64(11));
    }

    internal Task<L12PreviousEnvironment> ReadPreviousEnvironmentAsync(L12CardAnalyticsQuery query,
        CancellationToken token, CardAnalyticsRequestTiming timing)
    {
        if (query.FromUtc is not { } start || query.ToUtc is not { } end
            || (!BeijingWindow(query) && (start.UtcDateTime.TimeOfDay != TimeSpan.Zero || end.UtcDateTime.TimeOfDay != TimeSpan.Zero))
            || (end - start).TotalDays is not (7 or 30) || end > DateTimeOffset.UtcNow)
            throw new ArgumentException("请选择完整的 7 日或 30 日 UTC 或北京时间区间");
        return ReadStudyProjectionAsync("previous-environment", query with { MasterId=null }, token, timing,
            (db, tx, scope, outcomes) =>
            {
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    SELECT master_id,COUNT(*) FROM temp.l12_analytics_eligible
                    WHERE nullif(trim(master_id),'') IS NOT NULL GROUP BY master_id ORDER BY 2 DESC,1 LIMIT 101;
                    """;
                List<L12MasterShare> shares = [];
                using (var rows = cmd.ExecuteReader())
                    while (rows.Read()) shares.Add(new(rows.GetString(0), rows.GetInt64(1)));
                if (shares.Count > 100) throw new ArgumentException("主宰数量超过对照上限，请缩小范围");
                return new L12PreviousEnvironment(ReadEnvironmentSummary(db, tx, scope), ReadVersionScope(db, scope, null, tx), shares, outcomes);
            });
    }

    // Honor the same cancellation, concurrency, epoch and exclusion rules as the main report.
    // An explicit drill-down must not evict the frequently read overview from the result cache.
    private Task<T> ReadStudyProjectionAsync<T>(string kind, L12CardAnalyticsQuery query,
        CancellationToken token, CardAnalyticsRequestTiming timing,
        Func<SqliteConnection, SqliteTransaction, L12CardAnalyticsQuery, L12AnalyticsOutcomes?, T> project,
        string? focus = null, bool scheduled = false) where T : class
        => ReadCancellableStudyAsync(kind,query,token,timing,(db,tx,q,o,_)=>project(db,tx,q,o),focus,scheduled);

    private async Task<T> ReadCancellableStudyAsync<T>(string kind, L12CardAnalyticsQuery query,
        CancellationToken token, CardAnalyticsRequestTiming timing,
        Func<SqliteConnection, SqliteTransaction, L12CardAnalyticsQuery, L12AnalyticsOutcomes?, CancellationToken, T> project,
        string? focus = null, bool scheduled = false) where T : class
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(CardAnalyticsHardBudget);
        var epoch = CardJobEpoch(scheduled);
        try
        {
            var scope = NormalizeAnalyticsQuery(query);
            var result = await ExecuteCardAnalyticsAsync(AnalyticsResultCacheKey(kind, scope, focus), epoch,
                budget.Token, timing, execution =>
                {
                    var db = execution.Connection;
                    using var tx = db.BeginTransaction(deferred: true);
                    var outcomes = execution.Measure(CardAnalyticsStage.ScopeTotal, () =>
                        PrepareAnalyticsScopeAsync(db, scope, targetCardId: focus, includeFacts: focus != null,
                            transaction: tx, reportOutcomes: true, eligibleOnly: focus == null).GetAwaiter().GetResult());
                    execution.Check();
                    var projection = project(db, tx, scope, outcomes, execution.CancellationToken);
                    execution.Check();
                    tx.Commit();
                    return projection;
                }, cacheResult: false, scheduled: scheduled);
            if (CardJobEpoch(scheduled) != epoch) throw CardAnalyticsUnavailableException.Changed();
            return result!;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            if (CardJobEpoch(scheduled) != epoch) throw CardAnalyticsUnavailableException.Changed();
            throw CardAnalyticsUnavailableException.TimedOut();
        }
        finally { timing.SetTotal(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); }
    }
}
