using Microsoft.Extensions.Hosting;

namespace TwelveLegions.Server;

// No scanning on the dashboard's request path. One worker, two immutable
// aggregates per recorder; the sample recorder never shares this instance.
internal sealed class BalancePreparation(MatchRecorder recorder, L12PlatformStore platform) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try { await recorder.PrepareBalanceWindowsAsync(platform, DateTimeOffset.UtcNow, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (CardAnalyticsUnavailableException) { /* foreground work has priority */ }
            catch (Exception error) { L12Log.Error("analytics", $"总览预整理暂不可用 {error.GetType().Name}"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

public sealed partial class MatchRecorder
{
    private sealed record PreparedBalance(string Key, DateTimeOffset Slot, BalanceBundle Bundle, Research? Study = null);
    private readonly Dictionary<int, PreparedBalance> _preparedBalance = [];
    private readonly object _balanceGate = new();
    private long _balanceRevision;

    // Ordinary match completion still invalidates every live query. Only the
    // frozen reports can survive it. Corrections and redactions drop both.
    private void ForgetPreparedBalance()
    {
        lock (_balanceGate)
        {
            _balanceRevision++;
            _preparedBalance.Clear();
        }
    }

    private L12CardAnalyticsQuery BalanceScope(L12CardAnalyticsQuery query)
    {
        if (query.Search is not null || query.MasterId is not null || query.OpponentMasterId is not null
            || query.Initiative is not null || query.CandidateCardIds is not null)
            throw new ArgumentException("环境总览需使用完整主宰及卡牌范围");
        return NormalizeAnalyticsQuery(query with
        {
            Cursor = null, Page = 1, Limit = 200, Sort = "sample-size", Direction = "desc",
            FromUtc = query.FromUtc?.ToUniversalTime(), ToUtc = query.ToUtc?.ToUniversalTime()
        });
    }

    private int ScheduledDays(L12CardAnalyticsQuery scope)
    {
        var end = new DateTimeOffset(_utcNow().UtcDateTime.Date, TimeSpan.Zero);
        if (scope.ToUtc != end || scope.EffectVersion != CurrentAnalyticsEffectVersion ||
            scope.MinimumSampleSize != 10 || scope.RulesVersion != null ||
            scope.SeasonId != null || scope.ExcludeOutcomes != null) return 0;
        return scope.FromUtc == end.AddDays(-30) ? 30 : scope.FromUtc == end.AddDays(-7) ? 7 : 0;
    }

    internal async Task PrepareBalanceWindowsAsync(L12PlatformStore platform, DateTimeOffset now,
        CancellationToken token)
    {
        var end = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        // Refresh twice per UTC day. Recheck on restart and after a correction.
        var slot = now >= end.AddHours(12) ? end.AddHours(12) : end;
        foreach (var days in new[] { 30, 7 })
        {
            token.ThrowIfCancellationRequested();
            if (CardAnalyticsExecutionCounts.Active != 0) return;
            long revision;
            lock (_balanceGate) revision = _balanceRevision;
            var exclusions = platform.ReadCommittedStatisticsExclusions();
            var scope = BalanceScope(new L12CardAnalyticsQuery(ModeId:"ranked", MinimumSampleSize:10,
                EffectVersion:CurrentAnalyticsEffectVersion, FromUtc:end.AddDays(-days), ToUtc:end,
                ExcludedMatchIds:exclusions.MatchIds.ToArray(), ExcludedAccountIds:exclusions.AccountIds.ToArray()));
            var key = AnalyticsResultCacheKey("prepared-balance",scope);
            lock (_balanceGate)
                if (_preparedBalance.TryGetValue(days, out var prior) && prior.Key == key && prior.Slot >= slot)
                    continue;
            try
            {
                var bundle = await ComputeBalanceAsync(scope, token, new CardAnalyticsRequestTiming(), true);
                token.ThrowIfCancellationRequested();
                lock (_balanceGate)
                {
                    if (revision != _balanceRevision) return;
                    _preparedBalance[days] = new(key,slot,bundle);
                }
                // A missed or oversized study must not block the primary report or the other window.
                try
                {
                    var study = await PrepareResearchAsync(scope,platform,token);
                    lock (_balanceGate)
                    {
                        if (revision != _balanceRevision) return;
                        if (_preparedBalance.TryGetValue(days,out var published) && published.Bundle == bundle)
                            _preparedBalance[days] = published with { Study=study };
                    }
                }
                catch (Exception error) when (!token.IsCancellationRequested)
                {
                    L12Log.Error("analytics", $"深度观察暂不可用 {days}d {error.GetType().Name}");
                }
            }
            catch (CardAnalyticsUnavailableException) { /* a large window must not starve the shorter one */ }
        }
    }

    internal async Task<object> ReadBalanceAsync(L12CardAnalyticsQuery query,
        CancellationToken token, CardAnalyticsRequestTiming timing, bool usePrepared,
        string? group = null, int page = 1, string? snapshot = null)
    {
        token.ThrowIfCancellationRequested();
        var scope = BalanceScope(query);
        var days = usePrepared ? ScheduledDays(scope) : 0;
        BalanceBundle bundle;
        Research? study = null;
        var isStudy = group is "research" or "builds" or "combinations" or "card-trends"
            || group?.StartsWith("source:",StringComparison.Ordinal)==true;
        if (isStudy && days==0) throw new ArgumentException("深度观察仅提供定时整理的排位范围");
        if (days > 0)
        {
            var key = AnalyticsResultCacheKey("prepared-balance",scope);
            lock (_balanceGate)
            {
                if (!_preparedBalance.TryGetValue(days,out var result) || result.Key != key)
                    throw new CardAnalyticsUnavailableException("balance_preparing",
                        "服务器正在整理本期总览，请稍后刷新。仍可查看卡牌清单。",503);
                bundle = result.Bundle;
                study = result.Study;
            }
            timing.MarkCacheHit();
        }
        else bundle = await ComputeBalanceAsync(scope, token, timing, false);
        if (isStudy)
        {
            bundle.CheckSnapshot(snapshot);
            if (study == null) throw new CardAnalyticsUnavailableException("study_unavailable",
                "本期深度观察尚未就绪或超出整理预算，请稍后重试或切换统计周期。",503);
            return study.Read(group!,page);
        }
        return bundle.Slice(group, page, snapshot, days > 0);
    }
}
