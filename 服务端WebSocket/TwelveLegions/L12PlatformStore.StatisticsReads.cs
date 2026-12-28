namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // Friend reads already hold the gate. Preserve their deterministic lease
    // comparison, and the committed policy read on the ordinary player path.
    internal L12StatisticsScope CaptureStatisticsScope(bool ordered = false)
    {
        var matches = RankedIntegrityExcludedMatchIds();
        var accounts = StatisticsExcludedAccountIds();
        return new(ordered ? matches.Order(StringComparer.Ordinal).ToArray() : matches,
            ordered ? accounts.Order(StringComparer.Ordinal).ToArray() : accounts, CaptureOperationsPolicy().Season);
    }
}
