namespace TwelveLegions.Server;

public sealed record L12PlayerStatLine(int Games, int Wins, int Losses, int Draws,
    int FirstGames, int FirstWins, int SecondGames, int SecondWins);
public sealed record L12PlayerMasterStatistics(string MasterId, string MasterName,
    L12PlayerStatLine Overall, L12PlayerStatLine Ranked);
public sealed record L12PlayerDeckStatistics(string Name, string MasterId, string MasterName,
    L12PlayerStatLine Overall, L12PlayerStatLine Ranked);
public sealed record L12PlayerStatisticsView(L12PlayerStatLine Overall, L12PlayerStatLine Ranked,
    IReadOnlyList<L12PlayerMasterStatistics> Masters, DateTimeOffset? UpdatedAt,
    string Range = "all", DateTimeOffset? FromUtc = null, DateTimeOffset? UntilUtc = null,
    string? SeasonId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<L12PlayerDeckStatistics>? Decks = null);

public sealed record L12FriendHistoryMatch(string StartedUtc, string EndedUtc, string OpponentName,
    string MasterName, string OpponentMasterName, string ModeId, string Result);
public sealed record L12FriendHistoryView(string AccountId, string Username, L12PlayerStatisticsView Statistics,
    IReadOnlyList<L12FriendHistoryMatch> RecentMatches, int RecentLimit = 10);

// Authorization and revalidation remain with the platform. Only the actual
// read filters, target and public display name cross into the friend query.
internal readonly record struct L12StatisticsScope(IReadOnlyCollection<string> ExcludedMatches,
    IReadOnlyCollection<string> ExcludedAccounts, L12SeasonConfig Season);
internal readonly record struct L12PlayerStatisticsQuery(string AccountId, string LegacyPlayerName,
    string Range, L12StatisticsScope Scope);
internal readonly record struct L12FriendHistoryQuery(string TargetId, string TargetName, L12StatisticsScope Scope);
