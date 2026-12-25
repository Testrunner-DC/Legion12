using Microsoft.Extensions.Hosting;

namespace TwelveLegions.Server;

// No scanning on the dashboard's request path. One worker, two immutable
// aggregates per recorder; the sample recorder never shares this instance.
internal sealed class BalancePreparation(MatchRecorder recorder, L12PlatformStore platform) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(MatchRecorder.BalanceWakeDelay(DateTimeOffset.UtcNow,TimeSpan.FromSeconds(30)), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await recorder.PrepareBalanceWindowsAsync(platform, DateTimeOffset.UtcNow, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (CardAnalyticsUnavailableException) { /* foreground work has priority */ }
            catch (Exception error) { L12Log.Error("analytics", $"总览预整理暂不可用 {error.GetType().Name}"); }
            await Task.Delay(MatchRecorder.BalanceWakeDelay(DateTimeOffset.UtcNow,TimeSpan.FromMinutes(5)),stoppingToken);
        }
    }
}

public sealed partial class MatchRecorder
{
    private sealed record PreparedBalance(string Key, DateTimeOffset Slot, BalanceBundle Bundle,
        string ServedVersion, Research? Study = null);
    private readonly Dictionary<int, PreparedBalance> _preparedBalance = [];
    private readonly object _balanceGate = new();
    private long _balanceRevision;
    private sealed record BalanceRetry(string Key, DateTimeOffset Slot, int Failures, DateTimeOffset After, bool RefreshBoth);
    private readonly Dictionary<int,BalanceRetry> _balanceRetry = [];

    internal static TimeSpan BalanceRetryDelay(int failures)
        => TimeSpan.FromMinutes(failures switch { <=1 => 5, 2 => 15, 3 => 45, _ => 120 });

    // Ordinary match completion still invalidates every live query. Only the
    // frozen reports can survive it. Corrections and redactions drop both.
    private void ForgetPreparedBalance()
    {
        lock (_balanceGate)
        {
            Interlocked.Increment(ref _balanceRevision);
            _preparedBalance.Clear();
            _closedSummaries.Clear();
            _balanceRetry.Clear();
        }
    }

    private L12CardAnalyticsQuery BalanceScope(L12CardAnalyticsQuery query, bool allowMaster = false)
    {
        if (query.Search is not null || (!allowMaster && query.MasterId is not null) || query.OpponentMasterId is not null
            || query.Initiative is not null || query.CandidateCardIds is not null)
            throw new ArgumentException("环境总览需使用完整主宰及卡牌范围");
        return NormalizeAnalyticsQuery(query with
        {
            Cursor = null, Page = 1, Limit = 200, Sort = "sample-size", Direction = "desc",
            FromUtc = query.FromUtc?.ToUniversalTime(), ToUtc = query.ToUtc?.ToUniversalTime()
        });
    }

    // 05:00 China Standard Time is 21:00 UTC on the preceding calendar day.
    internal static DateTimeOffset BalanceSlot(DateTimeOffset now)
        => new DateTimeOffset(now.UtcDateTime.AddHours(-21).Date, TimeSpan.Zero).AddHours(21);

    internal static TimeSpan BalanceWakeDelay(DateTimeOffset now, TimeSpan maximum)
    {
        var until = BalanceSlot(now).AddDays(1) - now;
        return until < maximum ? until : maximum;
    }

    // A Beijing 05:00 slot ends its reporting period at Beijing midnight.
    private static DateTimeOffset BalanceEnd(DateTimeOffset slot) => slot.AddHours(-5);

    private int ScheduledDays(L12CardAnalyticsQuery scope, bool latest, string? snapshot)
    {
        var end = scope.ToUtc;
        if (end == null || (!latest && snapshot == null && end != BalanceEnd(BalanceSlot(_utcNow()))) ||
            ((latest || snapshot == null) && scope.EffectVersion != CurrentBalanceEnvironment) ||
            scope.MinimumSampleSize != 10 || scope.RulesVersion != null ||
            scope.SeasonId != null || scope.ExcludeOutcomes != null) return 0;
        return scope.FromUtc == end.Value.AddDays(-30) ? 30 : scope.FromUtc == end.Value.AddDays(-7) ? 7 : 0;
    }

    internal async Task PrepareBalanceWindowsAsync(L12PlatformStore platform, DateTimeOffset now,
        CancellationToken token)
    {
        var slot = BalanceSlot(now);
        var end = BalanceEnd(slot);
        foreach (var days in new[] { 30, 7 })
        {
            token.ThrowIfCancellationRequested();
            if (CardAnalyticsExecutionCounts.Active != 0) return;
            long revision;
            lock (_balanceGate) revision = _balanceRevision;
            var exclusions = platform.ReadCommittedStatisticsExclusions();
            var scope = BalanceScope(new L12CardAnalyticsQuery(ModeId:"ranked", MinimumSampleSize:10,
                EffectVersion:CurrentBalanceEnvironment, FromUtc:end.AddDays(-days), ToUtc:end,
                ExcludedMatchIds:exclusions.MatchIds.ToArray(), ExcludedAccountIds:exclusions.AccountIds.ToArray()));
            var key = AnalyticsResultCacheKey("prepared-balance",scope);
            BalanceBundle? bundle = null;
            var failures = 0;
            var served = scope;
            lock (_balanceGate)
            {
                if (_balanceRetry.TryGetValue(days,out var retry) && retry.Key == key && retry.Slot == slot)
                {
                    if (now < retry.After) continue;
                    failures = retry.Failures;
                }
                if (_preparedBalance.TryGetValue(days,out var prior) && prior.Key == key && prior.Slot >= slot)
                {
                    if (prior.Study != null || prior.Slot > slot) continue;
                    // A late result from yesterday can change the population between passes.
                    // In that case rebuild both; otherwise only retry the missing study.
                    if (failures == 0 || retry?.RefreshBoth != true)
                    {
                        bundle = prior.Bundle;
                        served = scope with { EffectVersion = prior.ServedVersion };
                    }
                }
            }
            try
            {
                if (bundle == null)
                {
                    bundle = await ComputeBalanceAsync(scope, token, new CardAnalyticsRequestTiming(), true);
                    if (bundle.FallbackVersion is { } recent && recent != scope.EffectVersion)
                    {
                        var alternate = scope with { EffectVersion = recent };
                        var next = await ComputeBalanceAsync(alternate, token, new CardAnalyticsRequestTiming(), true);
                        if (next.Population.Matches > 0)
                        {
                            served = alternate;
                            bundle = next;
                        }
                    }
                    token.ThrowIfCancellationRequested();
                    lock (_balanceGate)
                    {
                        if (revision != _balanceRevision) return;
                        _preparedBalance[days] = new(key,slot,bundle,served.EffectVersion!);
                    }
                }
                var study = await PrepareResearchAsync(served,platform,bundle.Population,token);
                token.ThrowIfCancellationRequested();
                lock (_balanceGate)
                {
                    if (revision != _balanceRevision) return;
                    if (_preparedBalance.TryGetValue(days,out var published) && published.Bundle == bundle)
                    {
                        _preparedBalance[days] = published with { Study=study };
                        _balanceRetry.Remove(days);
                    }
                }
            }
            catch (Exception error) when (!token.IsCancellationRequested)
            {
                // Keep the summary available during a transient study failure.
                // A hard scope limit cannot be fixed by re-scanning the same window.
                var refresh = error is CardAnalyticsUnavailableException { Code:"analytics_changed" };
                var after = error is ArgumentException ? slot.AddDays(1) : now + BalanceRetryDelay(failures+1);
                lock (_balanceGate)
                {
                    if (revision != _balanceRevision) return;
                    _balanceRetry[days] = new(key,slot,failures+1,after,refresh || bundle == null);
                }
                L12Log.Error("analytics", $"定时分析等待重试 {days}d {error.GetType().Name} {after:O}");
            }
        }
    }

    internal async Task<object> ReadBalanceAsync(L12CardAnalyticsQuery query,
        CancellationToken token, CardAnalyticsRequestTiming timing, bool usePrepared,
        string? group = null, int page = 1, string? snapshot = null, bool latest = false, bool closed = false)
    {
        token.ThrowIfCancellationRequested();
        if (query.MasterId is not null)
        {
            if (string.IsNullOrWhiteSpace(query.MasterId) || usePrepared || latest || closed || snapshot != null
                || group is not ("alerts" or "all" or "common" or "hand-high" or "hand-low"
                    or "carry-high" or "carry-low" or "agree" or "unmatched") || page is < 1 or > 200)
                throw new ArgumentException("使用方主宰仅支持按需查询单卡分组");
            var selected = BalanceScope(query, allowMaster: true);
            var pool = await ExecuteBalanceAsync(selected, token, timing, "master-balance-cards",
                execution => ComputeBalanceCards(execution, selected));
            return pool.Slice(group, page, query.Sort, query.Direction);
        }
        var scope = BalanceScope(query);
        if (group == "versions")
            return await ReadBalanceVersionsAsync(scope, page, token, timing);
        var days = usePrepared ? ScheduledDays(scope,latest,snapshot) : 0;
        string? fallbackFrom = null;
        if (usePrepared && snapshot != null && days == 0)
            throw new CardAnalyticsUnavailableException("balance_changed","总览范围已变化，请刷新后再查看",409);
        if (latest && days==0) throw new ArgumentException("当前范围不支持定时摘要，请刷新总览");
        DateTimeOffset? preparedSlot = null;
        var currentSlot = BalanceSlot(_utcNow());
        BalanceBundle bundle;
        Research? study = null;
        var isStudy = group is "research" or "builds" or "combinations" or "card-trends"
            || group?.StartsWith("source:",StringComparison.Ordinal)==true;
        if (isStudy && days==0) throw new ArgumentException("深度观察仅提供定时整理的排位范围");
        if (days > 0)
        {
            lock (_balanceGate)
            {
                static CardAnalyticsUnavailableException Pending() => new("balance_preparing",
                    "服务器正在整理本期总览，请稍后刷新。仍可查看卡牌清单。",503);
                if (!_preparedBalance.TryGetValue(days,out var result)) throw Pending();
                if (result.Slot < currentSlot.AddDays(-1) || result.Slot > currentSlot) throw Pending();
                if (latest)
                {
                    var end = BalanceEnd(result.Slot);
                    scope = scope with { FromUtc=end.AddDays(-days),ToUtc=end };
                }
                else if (scope.EffectVersion != result.ServedVersion) throw Pending();
                // Bind exclusions and the original request as well as the effective
                // version. A previous environment never impersonates the live one.
                var requested = scope with { EffectVersion = CurrentBalanceEnvironment };
                if (result.Key != AnalyticsResultCacheKey("prepared-balance",requested)) throw Pending();
                if (result.ServedVersion != requested.EffectVersion) fallbackFrom = requested.EffectVersion;
                preparedSlot = result.Slot;
                bundle = result.Bundle;
                study = result.Study;
            }
            timing.MarkCacheHit();
        }
        else if (closed)
        {
            if (group != null && snapshot == null)
                throw new ArgumentException("读取已结束周期的分页需提供汇总快照");
            bundle = await ReadClosedSummaryAsync(scope,token,timing,snapshot);
        }
        else bundle = await ComputeBalanceAsync(scope, token, timing, false);
        if (isStudy)
        {
            bundle.CheckSnapshot(snapshot);
            if (study == null) throw new CardAnalyticsUnavailableException("study_unavailable",
                "本期深度观察尚未就绪或超出整理预算，请稍后重试或切换统计周期。",503);
            return study.Read(group!,page,query.Sort,query.Direction);
        }
        return bundle.Slice(group, page, snapshot, days > 0,
            preparedSlot is { } slot ? BalanceEnd(slot).AddHours(8).AddDays(-1)
                .ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : null,
            preparedSlot < currentSlot, fallbackFrom, query.Sort, query.Direction);
    }
}
