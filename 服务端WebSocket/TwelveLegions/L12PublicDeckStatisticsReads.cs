namespace TwelveLegions.Server;

// Only the publication id, paging, exclusions and cancellation reach the recorder.
// Read tokens and viewer identities stay with the platform's access checks.
internal sealed class L12PublicDeckStatisticsReads(L12PlatformStore platform, L12Catalog catalog,
    Func<string, L12StatisticsExclusions, Task<L12PublicDeckMatchStatisticsView>> readDetails,
    Func<string, int, int, L12StatisticsExclusions, CancellationToken, Task<L12PublicDeckMatchStatisticsPageSnapshot>> readPage,
    Func<string, L12StatisticsExclusions, CancellationToken, Task<L12PublicDisasterStatistics>> readDisasters)
{
    internal Task<(string Status, L12PublicDeckStatisticsPage? Value)> PageAsync(string reference,
        L12PublicDeckReadQuery query, L12AuthenticatedSession? viewer, CancellationToken cancellationToken)
        => ReadAsync(reference, query.ExpectedReadToken, viewer, cancellationToken,
            (id, exclusions, token) => readPage(id, query.Page, query.PageSize, exclusions, token),
            static (lease, statistics) => new L12PublicDeckStatisticsPage(lease.Id, lease.PublicCode, lease.ReadToken,
                lease.CatalogVersion, lease.PolicyVersion, statistics.From, statistics.To,
                statistics.RecentDays, statistics.Games, statistics.SampleStatus, statistics.Groups,
                statistics.Total, statistics.Page, statistics.PageSize));

    internal Task<(string Status, L12PublicDisasterStatistics? Value)> DisastersAsync(string reference,
        string? expectedReadToken, L12AuthenticatedSession? viewer, CancellationToken cancellationToken)
        => ReadAsync(reference, expectedReadToken, viewer, cancellationToken, readDisasters,
            static (_, report) => report);

    // Never hold the platform lock across recorder I/O. Both reads must
    // recheck the same session, publication and exclusions before returning.
    private async Task<(string Status, TResult? Value)> ReadAsync<TData, TResult>(string reference,
        string? expectedReadToken, L12AuthenticatedSession? viewer, CancellationToken cancellationToken,
        Func<string, L12StatisticsExclusions, CancellationToken, Task<TData>> read,
        Func<L12PublicDeckStatisticsReadLease, TData, TResult> project) where TResult : class
    {
        var captured = platform.CapturePublicDeckStatisticsRead(catalog, reference, expectedReadToken, viewer);
        if (captured.Status != "available") return (captured.Status, null);
        var lease = captured.Lease!;
        var data = await read(lease.Id, lease.Exclusions, cancellationToken);
        var status = platform.RevalidatePublicDeckStatisticsRead(catalog, lease, viewer);
        return (status, status == "available" ? project(lease, data) : null);
    }

    internal async Task<L12PublicDeckDetailsView?> DetailsAsync(string id)
    {
        var published = platform.PublishedDeck(id, null);
        if (published is null) return null;
        var details = platform.PublicDeckDetails(published.Id);
        if (details is null) return null;
        var statistics = await readDetails(published.Id, platform.CaptureStatisticsExclusions());
        return details with
        {
            MatchStatistics = statistics,
            MatchBindingStatus = statistics.SampleStatus,
            MatchBindingMessage = statistics.SampleStatus == "available"
                ? $"过去 {statistics.RecentDays} 天，仅展示开局时已绑定公开版本且同组至少 3 场的匿名聚合统计。"
                : statistics.SampleStatus == "insufficient"
                    ? $"样本不足：过去 {statistics.RecentDays} 天各主宰组合均不足 3 场，暂不展示胜率。"
                    : $"过去 {statistics.RecentDays} 天暂无可核验的公开版本对局统计。",
        };
    }
}
