using System.Text.Json;

namespace TwelveLegions.Server;

public sealed class L12ReplayPayloadTooLargeException(
    string matchId, long commandCount, long serializedBytes, long maximumCommands, long maximumBytes)
    : Exception($"对局 {matchId} 的回放过大（{commandCount} 条命令，{serializedBytes} 字节）；请缩小回放或使用离线归档。")
{
    public long CommandCount { get; } = commandCount;
    public long SerializedBytes { get; } = serializedBytes;
    public long MaximumCommands { get; } = maximumCommands;
    public long MaximumBytes { get; } = maximumBytes;
}

public static class L12CardFactKinds
{
    public const int SchemaVersion = 1;

    public static IReadOnlyList<string> Supported { get; } =
    [
        "deck-included",
        "draw",
        "search-or-hand-add",
        "play",
        "activate",
        "push",
        "resolve",
        "negate",
        "fizzle",
        "zone-move",
        "damage",
        "kill",
    ];
}

public sealed record L12AdminMatchQuery(
    string? Cursor = null,
    int Limit = 50,
    string? ModeId = null,
    string? Status = null,
    string? Player = null,
    string? AccountId = null,
    string? MasterId = null,
    int? Winner = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    string? CardId = null,
    string? CardOwnerMasterId = null,
    string? CardOwnerOpponentMasterId = null,
    string? CardOwnerInitiative = null,
    string? RulesVersion = null,
    string? SeasonId = null,
    bool RequireDecisiveResult = false,
    string? EffectVersion = null,
    bool RequireAnalyticsEligible = false,
    string? OpponentMasterId = null,
    string? FactKind = null);

public sealed record L12CardAnalyticsQuery(
    string? Cursor = null,
    int Limit = 50,
    int Page = 1,
    string Sort = "sample-size",
    string Direction = "desc",
    int MinimumSampleSize = 5,
    string? Search = null,
    IReadOnlyList<string>? CandidateCardIds = null,
    string? ModeId = null,
    string? MasterId = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    string? OpponentMasterId = null,
    string? Initiative = null,
    string? RulesVersion = null,
    string? SeasonId = null,
    string? EffectVersion = null,
    IReadOnlyList<string>? ExcludedMatchIds = null,
    IReadOnlyList<string>? ExcludedAccountIds = null,
    string? DisasterMode = null,
    string? DisasterPoolId = null,
    string? DisasterOrigin = null,
    string? ExcludeOutcomes = null);

public sealed record L12VersionSpan(long Matches, long Samples, long Versions, string? FirstUtc, string? LastUtc);

public sealed record L12VersionGroup(string EffectVersion, long Matches, long Samples,
    string FirstUtc, string LastUtc, string? SeasonId, string? RulesVersion);

public sealed record L12VersionScope(string? AppliedEffectVersion, L12VersionSpan Environment,
    L12VersionSpan? Carrying, IReadOnlyList<L12VersionGroup> Groups);

public sealed record L12AnalyticsOutcomes(
    long Visible, long Draws, long Invalid, long Unfinished, long Insufficient,
    long Eligible, long Selected, long Interrupted, long SelectedInterrupted,
    IReadOnlyDictionary<string, long> Reasons, string Excluded,
    long BeforeSamples, long BeforeWins, long AfterSamples, long AfterWins);

public sealed record L12AdminMatchPlayer(
    int PlayerIndex,
    string? AccountId,
    string DisplayName,
    string? MasterId,
    string? DeckName,
    string Result);

public sealed record L12AdminMatchSummary(
    string MatchId,
    string ModeId,
    string Status,
    IReadOnlyList<L12AdminMatchPlayer> Players,
    string StartedUtc,
    string? EndedUtc,
    int? DurationSeconds,
    int CommandCount,
    string? Error,
    int? FinalRound = null,
    string? OutcomeReason = null);

public sealed record L12AdminMatchPage(
    IReadOnlyList<L12AdminMatchSummary> Items,
    long Total,
    string? NextCursor);

public sealed record L12DeckCardSnapshot(string CardId, int Quantity, string Section);

public sealed record L12MatchParticipantDetail(
    int PlayerIndex,
    string? AccountId,
    string DisplayName,
    string? MasterId,
    string? MasterName,
    string? DeckName,
    string Result,
    IReadOnlyList<L12DeckCardSnapshot> DeckCards,
    string DeckSnapshotCoverage);

public sealed record L12CardFactView(
    string Kind,
    long CommandSequence,
    long Revision,
    int Round,
    int Turn,
    string Phase,
    string OccurredUtc,
    int? PlayerIndex,
    string? AccountId,
    string? CardId,
    string? CardInstanceId,
    string? RelatedCardId,
    string? RelatedInstanceId,
    string? SourceZone,
    string? DestinationZone,
    int? Amount,
    string Coverage,
    JsonElement Metadata);

public sealed record L12AnalyticsMetricCoverage(
    string Metric,
    string Unit,
    long EligibleSamples,
    long ObservedSamples,
    long ExactFacts,
    long InferredFacts,
    long PartialFacts);

public sealed record L12AnalyticsConfidenceInterval(
    double Low,
    double High);

public sealed record L12AnalyticsUncertainty(
    string Status,
    string Method,
    double? Low = null,
    double? High = null,
    string? Reason = null);

public sealed record L12AnalyticsSampleStructure(
    long ParticipantSamples,
    long DistinctMatches,
    long DistinctPlayers,
    long KnownPlayerSamples,
    long AnonymousPlayerSamples,
    long MaximumPlayerContribution,
    double MaximumPlayerContributionRate,
    string DependencyStatus,
    L12AnalyticsUncertainty Uncertainty);

public sealed record L12AnalyticsStratifiedComparison(
    long CarriedSamples,
    long ComparisonSamples,
    long InsufficientStrata,
    long ExcludedIncludedSamples,
    double? WinRate,
    double? Delta,
    string Weighting,
    L12AnalyticsUncertainty? Uncertainty = null);

public sealed record L12AnalyticsUsageMetric(
    string Metric,
    long ObservedParticipantSamples,
    long EventCount,
    long ExactFacts,
    long InferredFacts,
    long PartialFacts,
    long? EligibleSamples,
    string CoverageStatus)
{
    // Only the two effect metrics have per-participant evidence. The opportunity count stays unknown.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public L12EffectParticipantCoverage? ParticipantCoverage { get; init; }
}

public sealed record L12EffectParticipantCoverage(long Exact, long PartialOrInferredOnly, long Unknown);

public sealed record L12CardAnalyticsUsage(
    IReadOnlyList<L12AnalyticsUsageMetric> Metrics);

public sealed record L12AnalyticsCoverage(
    int SchemaVersion,
    IReadOnlyList<string> SupportedKinds,
    long ExactFacts,
    long InferredFacts,
    long PartialFacts,
    long ExactDeckSnapshots,
    long InferredDeckSnapshots,
    bool PrivateDuringActiveMatch,
    IReadOnlyList<L12AnalyticsMetricCoverage> Metrics,
    IReadOnlyList<string> Limitations);

public sealed record L12AdminMatchDetail(
    L12AdminMatchSummary Summary,
    IReadOnlyList<L12MatchParticipantDetail> Participants,
    IReadOnlyList<L12RecordedCommand> Replay,
    IReadOnlyList<L12CardFactView> CardFacts,
    L12AnalyticsCoverage Coverage,
    L12DisasterSetupSummary? DisasterSetup = null);

public sealed record L12AdminReplayPage(
    IReadOnlyList<L12RecordedCommand> Items,
    string? NextCursor,
    int Limit,
    long PageBytes,
    long TotalCommands,
    long TotalBytes);

public sealed record L12CardAnalyticsItem(
    string CardId,
    long SampleSize,
    long EligibleSampleSize,
    long IncludedMatches,
    double AverageQuantity,
    double InclusionRate,
    long Wins,
    double WinRate,
    L12AnalyticsConfidenceInterval WinRateConfidence,
    long ExactDrawCoverageSamples,
    long GihSamples,
    long GihWins,
    double? GihWinRate,
    L12AnalyticsConfidenceInterval? GihWinRateConfidence,
    long GnsSamples,
    long GnsWins,
    double? GnsWinRate,
    L12AnalyticsConfidenceInterval? GnsWinRateConfidence,
    double? InHandWinRateDelta,
    L12AnalyticsConfidenceInterval? InHandWinRateDeltaConfidence,
    double? BaselineWinRate,
    L12AnalyticsConfidenceInterval? BaselineWinRateConfidence,
    double? WinRateDelta,
    L12AnalyticsConfidenceInterval? WinRateDeltaConfidence,
    long DrawnMatches,
    long PlayedMatches,
    long DrawnSamples,
    long PlayedSamples,
    long ActivatedSamples,
    long SettledSamples,
    long ResolvedSamples,
    long NegatedSamples,
    long FizzledSamples,
    long ActivatedCount,
    long ResolvedCount,
    long NegatedCount,
    long FizzledCount,
    L12AnalyticsCoverage Coverage,
    L12AnalyticsSampleStructure? SampleStructure = null,
    L12AnalyticsStratifiedComparison? Comparison = null,
    L12CardAnalyticsUsage? Usage = null,
    // FactsLoaded describes the detailed usage funnel. Hand groups are present on both paths.
    bool FactsLoaded = true,
    long UnknownHandSamples = 0,
    long NotStartedSamples = 0)
{
    public long HandCoverageSamples => GihSamples + GnsSamples;
}

public sealed record L12CardAnalyticsPageSummary(
    long EligibleMatches,
    long SampleSize,
    double? BaselineWinRate,
    int MinimumSampleSize,
    string StatisticalUnit,
    L12AnalyticsCoverage Coverage,
    L12AnalyticsOutcomes? Outcomes = null,
    L12VersionScope? VersionScope = null);

public sealed record L12CardAnalyticsPage(
    IReadOnlyList<L12CardAnalyticsItem> Items,
    long Total,
    string? NextCursor,
    L12CardAnalyticsPageSummary Summary,
    int Page = 1,
    int PageSize = 50);

public sealed record L12CardAnalyticsBreakdown(
    string Dimension,
    string Value,
    long SampleSize,
    long EligibleSampleSize,
    long IncludedMatches,
    long Wins,
    double WinRate,
    L12AnalyticsConfidenceInterval WinRateConfidence,
    double? BaselineWinRate,
    L12AnalyticsConfidenceInterval? BaselineWinRateConfidence,
    double? WinRateDelta,
    L12AnalyticsConfidenceInterval? WinRateDeltaConfidence);

public sealed record L12CardAnalyticsQuantityBucket(
    int Quantity,
    long SampleSize,
    long Wins,
    double WinRate);

public sealed record L12CardAnalyticsTurnBucket(
    int Turn,
    long FirstDrawSamples,
    long FirstPlaySamples);

public sealed record L12CardAnalyticsMatchup(
    string MasterId,
    string OpponentMasterId,
    long SampleSize,
    long EligibleSampleSize,
    long Wins,
    double WinRate,
    L12AnalyticsConfidenceInterval WinRateConfidence,
    double? BaselineWinRate,
    L12AnalyticsConfidenceInterval? BaselineWinRateConfidence,
    double? WinRateDelta,
    L12AnalyticsConfidenceInterval? WinRateDeltaConfidence);

public sealed record L12CardAnalyticsDetail(
    L12CardAnalyticsItem Summary,
    IReadOnlyList<L12CardAnalyticsBreakdown> Breakdowns,
    IReadOnlyList<L12CardAnalyticsQuantityBucket> QuantityDistribution,
    IReadOnlyList<L12CardAnalyticsTurnBucket> TurnDistribution,
    IReadOnlyList<L12CardAnalyticsMatchup> Matchups,
    IReadOnlyList<L12AdminMatchSummary> RecentMatches,
    L12AnalyticsCoverage Coverage,
    // "insufficient-sample" means the card exists but has fewer eligible matches than the
    // requested threshold: the numbers are real, the breakdown lists are intentionally empty.
    // Absence of the card itself stays a 404 and must not be reported through this field.
    string? Reason = null,
    L12HandSources? HandSources = null,
    L12AnalyticsOutcomes? Outcomes = null,
    L12VersionScope? VersionScope = null);

// Seat/card counts. One original can arrive by several routes in the same game.
public sealed record L12HandSources(long OpeningDirect, long OpeningDraw, long Exchanged,
    long Redrawn, long Drawn, long Searched, long Returned, long Generated);

public sealed record L12MasterAnalyticsItem(
    string MasterId,
    long ParticipantSamples,
    long DistinctMatches,
    long DistinctDecks,
    double UsageRate,
    double DeckShare,
    long Wins,
    double WinRate,
    L12AnalyticsConfidenceInterval WinRateConfidence,
    double AverageDurationSeconds,
    long FirstSamples,
    double? FirstWinRate,
    long SecondSamples,
    double? SecondWinRate,
    long DistinctPlayers = 0,
    long KnownPlayerSamples = 0,
    long TopPlayerSamples = 0);

public sealed record L12MasterAnalyticsTrend(
    string Date,
    long Samples,
    long Wins,
    double WinRate);

public sealed record L12MasterMatchup(
    string MasterId,
    string OpponentMasterId,
    long Samples,
    long Wins,
    double? WinRate,
    long? FirstSamples = null, long? FirstWins = null,
    long? SecondSamples = null, long? SecondWins = null);

public sealed record L12PopularMasterDeck(
    string Signature,
    long Samples,
    long Wins,
    double WinRate,
    IReadOnlyList<L12DeckCardSnapshot> Cards);

public sealed record L12MasterAnalyticsReport(
    IReadOnlyList<L12MasterAnalyticsItem> Items,
    IReadOnlyList<L12MasterMatchup> Matchups,
    IReadOnlyList<L12MasterAnalyticsTrend> Trend,
    string? SelectedMasterId,
    IReadOnlyList<L12PopularMasterDeck> PopularDecks,
    L12CardAnalyticsPage? Cards,
    L12DisasterAnalyticsReport? Disasters = null,
    L12AnalyticsOutcomes? Outcomes = null,
    L12VersionScope? VersionScope = null,
    L12EnvironmentSummary? Environment = null);

public sealed record L12DisasterAnalyticsCoverage(long ParticipantSamples, long DistinctMatches,
    long UsableSamples, long UsableMatches, long UnknownSamples, long IncompleteSamples,
    long NotApplicableSamples);
public sealed record L12DisasterAnalyticsRow(string CardId, string Initiative, string Action, int Step,
    string Origin, long Opportunities, long Selections, long SelectedWins, long DistinctMatches,
    long SelectedMatches, double? SelectionRate, double? SelectedWinRate);
public sealed record L12DisasterAnalyticsPool(string Id, string Mode, IReadOnlyList<string> CardIds);
public sealed record L12DisasterAnalyticsReport(L12DisasterAnalyticsCoverage Coverage,
    IReadOnlyList<L12DisasterAnalyticsRow> Items, IReadOnlyList<L12DisasterAnalyticsPool> Pools,
    string? SelectedMasterId, string? Mode, string? PoolId, string? Origin,
    int MinimumWinRateSamples = 30, bool PoolsTruncated = false,
    bool PrivatePickGroupsHidden = false);
public sealed record L12DisasterSetupCard(string CardId, string Source, int? OwnerIndex);
public sealed record L12DisasterSetupDecision(int Step, string Action, int ActorIndex,
    string? Initiative, IReadOnlyList<string> CandidateCardIds, string? ChosenCardId, string? Origin,
    long OfferedSequence, long? ResolvedSequence);
public sealed record L12DisasterSetupSummary(string Coverage, string Status, string? Mode,
    int? FirstPlayer, string? PublicCardId, IReadOnlyList<L12DisasterSetupCard> Composition,
    IReadOnlyList<L12DisasterSetupDecision> Decisions, string? EffectVersion);

public sealed record L12ParticipationCounts(
    long Matches, long? Entries, long? Accounts, long? ActiveAccounts, long? ActiveEntries);

public sealed record L12DailyParticipation(
    L12ParticipationCounts Total, L12ParticipationCounts Ranked, L12ParticipationCounts Tournament);

public sealed record L12GlobalAnalyticsDay(
    string Date,
    long DailyActiveUsers,
    long WeeklyActiveUsers,
    long MonthlyActiveUsers,
    long DailyMatches,
    long WeeklyMatches,
    long MonthlyMatches,
    double AverageOnline,
    int PeakOnline,
    string? PeakOnlineAt,
    long NewUsers,
    long ReturningUsers,
    long PageViews,
    int SampleMinutes = 0,
    long NewRegisteredUsers = 0,
    long? MatchParticipants = 0,
    long? UniqueVisitors = null,
    L12DailyParticipation? Participation = null);

public sealed record L12GlobalPageView(string Key, string Name, long Views, long? UniqueVisitors = null);

/// <summary>按 UTC 自然日计算注册留存或活跃回访。观察日未结束或无账号记录时，人数及比例均为空。</summary>
public sealed record L12GlobalRetentionDay(
    string Date,
    long Cohort,
    long? NextDayRetained,
    double? NextDayRate,
    long? Day7Retained,
    double? Day7Rate);

public sealed record L12GlobalAnalyticsReport(
    string FromDate,
    string ToDate,
    IReadOnlyList<L12GlobalAnalyticsDay> Days,
    IReadOnlyList<L12GlobalPageView> PageViews,
    string TimeZone = "UTC",
    IReadOnlyList<L12GlobalRetentionDay>? Retention = null,
    string PageViewScopeNote = "",
    string? PageVisitMethod = null,
    IReadOnlyList<L12GlobalRetentionDay>? RegistrationRetention = null,
    string? RetentionThrough = null);
