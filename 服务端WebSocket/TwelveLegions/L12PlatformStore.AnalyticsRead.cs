namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // A shared result can wake many readers together. Admit a single analytics
    // append at a time, without holding the business gate or merging audit rows.
    private readonly SemaphoreSlim _analyticsAuditWriter = new(1,1);
    private int _analyticsAuditReaders;

    internal async Task RecordAnalyticsReadAsync(L12AccountView actor, L12Permission permission,
        string action, string target, L12AdminAuditContext context, CancellationToken token,
        CardAnalyticsRequestTiming timing)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var count = Interlocked.Increment(ref _analyticsAuditReaders);
        try
        {
            token.ThrowIfCancellationRequested();
            var budget = timing.AuditQueueBudget;
            if (count > MatchRecorder.MaximumCardAnalyticsJobs || !await _analyticsAuditWriter.WaitAsync(budget,token))
                throw new CardAnalyticsUnavailableException("analytics_busy","统计读取较多，请稍后刷新",503);
            try
            {
                // Queueing and local writer recovery share the same remaining allowance.
                await RecordAdminReadAsync(actor, permission, "analytics", action, target, context, token,
                    budget - System.Diagnostics.Stopwatch.GetElapsedTime(started));
            }
            finally { _analyticsAuditWriter.Release(); }
        }
        finally
        {
            Interlocked.Decrement(ref _analyticsAuditReaders);
            timing.Add(CardAnalyticsStage.Audit,System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
}
