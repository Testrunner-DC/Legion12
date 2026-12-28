namespace TwelveLegions.Server;

internal readonly record struct L12StatisticsExclusions(IReadOnlyCollection<string> Matches,
    IReadOnlyCollection<string> Accounts);

public sealed partial class L12PlatformStore
{
    // Friend reads already hold the gate. Preserve their deterministic lease
    // comparison, and the committed policy read on the ordinary player path.
    internal L12StatisticsScope CaptureStatisticsScope(bool ordered = false)
    {
        var exclusions = CaptureStatisticsExclusions(ordered);
        return new(exclusions.Matches, exclusions.Accounts, CaptureOperationsPolicy().Season);
    }

    internal L12StatisticsExclusions CaptureStatisticsExclusions(bool ordered = false)
    {
        var matches = RankedIntegrityExcludedMatchIds();
        var accounts = StatisticsExcludedAccountIds();
        return new(ordered ? matches.Order(StringComparer.Ordinal).ToArray() : matches,
            ordered ? accounts.Order(StringComparer.Ordinal).ToArray() : accounts);
    }
}
