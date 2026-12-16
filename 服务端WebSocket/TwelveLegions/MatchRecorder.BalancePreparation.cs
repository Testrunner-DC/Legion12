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
    private sealed record PreparedBalance(string Key, DateTimeOffset Slot, BalanceBundle Bundle, Research? Study = null);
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
            _balanceRetry.Clear();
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

    // 05:00 China Standard Time is 21:00 UTC on the preceding calendar day.
    internal static DateTimeOffset BalanceSlot(DateTimeOffset now)
        => new DateTimeOffset(now.UtcDateTime.AddHours(-21).Date, TimeSpan.Zero).AddHours(21);

    internal static TimeSpan BalanceWakeDelay(DateTimeOffset now, TimeSpan maximum)
    {
        var until = BalanceSlot(now).AddDays(1) - now;
        return until < maximum ? until : maximum;
    }

    private int ScheduledDays(L12CardAnalyticsQuery scope, bool latest)
    {
        var end = scope.ToUtc;
        if (end == null || (!latest && end != BalanceSlot(_utcNow()).AddHours(-21)) ||
            scope.EffectVersion != CurrentAnalyticsEffectVersion ||
            scope.MinimumSampleSize != 10 || scope.RulesVersion != null ||
            scope.SeasonId != null || scope.ExcludeOutcomes != null) return 0;
        return scope.FromUtc == end.Value.AddDays(-30) ? 30 : scope.FromUtc == end.Value.AddDays(-7) ? 7 : 0;
    }

    internal async Task PrepareBalanceWindowsAsync(L12PlatformStore platform, DateTimeOffset now,
        CancellationToken token)
    {
        var slot = BalanceSlot(now);
        var end = slot.AddHours(-21);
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
            BalanceBundle? bundle = null;
            var failures = 0;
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
                    if (failures == 0 || retry?.RefreshBoth != true) bundle = prior.Bundle;
                }
            }
            try
            {
                if (bundle == null)
                {
                    bundle = await ComputeBalanceAsync(scope, token, new CardAnalyticsRequestTiming(), true);
                    token.ThrowIfCancellationRequested();
                    lock (_balanceGate)
                    {
                        if (revision != _balanceRevision) return;
                        _preparedBalance[days] = new(key,slot,bundle);
                    }
                }
                var study = await PrepareResearchAsync(scope,platform,bundle.Population,token);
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
        string? group = null, int page = 1, string? snapshot = null, bool latest = false)
    {
        token.ThrowIfCancellationRequested();
        var scope = BalanceScope(query);
        var days = usePrepared ? ScheduledDays(scope,latest) : 0;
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
                if (latest)
                {
                    if (result.Slot < currentSlot.AddDays(-1) || result.Slot > currentSlot) throw Pending();
                    var end = result.Slot.AddHours(-21);
                    scope = scope with { FromUtc=end.AddDays(-days),ToUtc=end };
                }
                if (result.Key != AnalyticsResultCacheKey("prepared-balance",scope)) throw Pending();
                preparedSlot = result.Slot;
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
        return bundle.Slice(group, page, snapshot, days > 0,
            preparedSlot?.AddHours(-21).AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            preparedSlot < currentSlot);
    }
}
