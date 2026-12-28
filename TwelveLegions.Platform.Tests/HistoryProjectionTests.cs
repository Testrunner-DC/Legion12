using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

public sealed class HistoryProjectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 6, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void RecorderContractCannotCarryViewerSessionOrLegacyNameIntoFriendReads()
    {
        static string[] Fields<T>() => typeof(T).GetProperties().Select(x => x.Name)
            .Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "Scope", "TargetId", "TargetName" }, Fields<L12FriendHistoryQuery>());
        Assert.Equal(new[] { "ExcludedAccounts", "ExcludedMatches", "Season" }, Fields<L12StatisticsScope>());
        Assert.Equal(new[] { "AccountId", "LegacyPlayerName", "Range", "Scope" }, Fields<L12PlayerStatisticsQuery>());
        Assert.Equal(new[] { "AccountId", "RecentLimit", "RecentMatches", "Statistics", "Username" }, Fields<L12FriendHistoryView>());
        var method = typeof(MatchRecorder).GetMethod(nameof(MatchRecorder.ReadFriendHistoryAsync),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(method);
        Assert.Equal(new[] { typeof(L12FriendHistoryQuery), typeof(string), typeof(CancellationToken) },
            method.GetParameters().Select(p => p.ParameterType));
    }

    [Fact]
    public void AcceptanceRowsAreScopedAndDoNotRebuildOrRenamePersonalDecks()
    {
        var summary = new L12StatisticsSummary();
        var window = L12StatisticsWindow.ForPlayer("7d", null, Now);
        var stats = summary.View(window, []);
        L12RankingMatch Row(string id, int day, string account) =>
            new(id, "A", "B", "", Now.AddDays(day).ToString("O"), 1, "A", "B", 1, "a", "b", "other", account);
        var rows = new[] { Row("outside", -8, "me"), Row("wrong", -1, "someone"),
            Row("start", -7, "ME"), Row("end", 0, "me"), Row("later", 1, "me") };
        var merged = L12AcceptanceStatistics.Merge("me", stats, rows);
        Assert.Equal(2, merged.Ranked.Games);
        Assert.Equal(2, merged.Overall.FirstWins);
        Assert.Equal("b", Assert.Single(merged.Masters).MasterId);
        Assert.Equal(Now, merged.UpdatedAt);
        Assert.Same(stats.Decks, merged.Decks);
        Assert.Equal(0, stats.Overall.Games);
        Assert.Same(stats, L12AcceptanceStatistics.Merge("missing", stats, rows));
    }

    [Fact]
    public void BothQueriesKeepBoundaryTimesAndDifferentRangePolicies()
    {
        foreach (var end in new DateTimeOffset?[] { null, Now.AddDays(-1), Now, Now.AddDays(1) })
        foreach (var start in new DateTimeOffset?[] { null, Now.AddDays(-40).ToOffset(TimeSpan.FromHours(8)) })
        foreach (var range in new[] { "season", "7d", "30d" })
        {
            var season = new L12SeasonConfig("s", "s", "active", start, end);
            var own = L12StatisticsWindow.ForPlayer(" " + range.ToUpperInvariant() + " ", season, Now);
            var friend = L12StatisticsWindow.ForFriend(range, season, Now);
            Assert.Equal(own, friend);
            Assert.Equal(range == "season" ? "s" : null, own.SeasonId);
            Assert.Equal(range == "season" ? start?.ToUniversalTime() : Now.AddDays(range == "7d" ? -7 : -30), own.FromUtc);
            Assert.Equal(range == "season" && end < Now ? end : Now, own.UntilUtc);
            if (own.FromUtc.HasValue) Assert.Equal(TimeSpan.Zero, own.FromUtc.Value.Offset);
        }
        var blank = new L12SeasonConfig("", "", "", null, null);
        Assert.Equal(new L12StatisticsWindow("all", null, null, null), L12StatisticsWindow.ForPlayer(" ", null, Now));
        Assert.Throws<ArgumentException>(() => L12StatisticsWindow.ForFriend("all", blank, Now));
        Assert.Throws<ArgumentException>(() => L12StatisticsWindow.ForFriend("season", blank, Now));
        Assert.Equal("range", Assert.Throws<ArgumentException>(() => L12StatisticsWindow.ForPlayer("forever", null, Now)).ParamName);
        Assert.Equal("currentSeason", Assert.Throws<ArgumentException>(() => L12StatisticsWindow.ForPlayer("season", null, Now)).ParamName);
    }

    [Fact]
    public void IndependentConsumerCanAggregateWithoutStorageAndPreservesEveryOutcome()
    {
        foreach (var seat in new[] { 0, 1 })
        foreach (var winner in new int?[] { null, -1, 0, 1, 2 })
        foreach (var first in new int?[] { null, -1, 0, 1, 2 })
        foreach (var ranked in new[] { false, true })
        {
            var summary = new L12StatisticsSummary();
            summary.Add(new(seat, winner, first, ranked), Now.ToString("O"), "master", "name");
            var view = summary.View(L12StatisticsWindow.ForPlayer("7d", null, Now));
            var win = winner == seat ? 1 : 0;
            var expected = new L12PlayerStatLine(1, win, winner == 1 - seat ? 1 : 0,
                winner is 0 or 1 ? 0 : 1, first == seat ? 1 : 0, first == seat ? win : 0,
                first == 1 - seat ? 1 : 0, first == 1 - seat ? win : 0);
            Assert.Equal(expected, view.Overall);
            Assert.Equal(ranked ? expected : new L12PlayerStatLine(0,0,0,0,0,0,0,0), view.Ranked);
            var master = Assert.Single(view.Masters);
            Assert.Equal(view.Overall, master.Overall);
            Assert.Equal(view.Ranked, master.Ranked);
            Assert.Null(view.Decks);
        }
    }

    [Fact]
    public void AggregationPreservesFirstNameRankingOrderAndPersonalDeckBoundary()
    {
        var summary = new L12StatisticsSummary();
        Assert.True(summary.NeedsTimestamp);
        summary.Add(new(0, null, null, false), "invalid", "", "ignored");
        Assert.True(summary.NeedsTimestamp);
        summary.Add(new(1, 1, 1, false), Now.ToString("O"), "a", "");
        Assert.False(summary.NeedsTimestamp);
        summary.Add(new(0, 1, 1, false), Now.AddDays(-1).ToString("O"), "A", "old");
        summary.Add(new(0, 0, 0, true), Now.AddDays(-2).ToString("O"), "b", "B");
        var window = L12StatisticsWindow.ForPlayer("30d", null, Now);
        var view = summary.View(window);
        Assert.Equal(4, view.Overall.Games);
        Assert.Equal(Now, view.UpdatedAt);
        Assert.Equal(new[] { "b", "a" }, view.Masters.Select(m => m.MasterId));
        Assert.Equal("a", view.Masters[1].MasterName);
        Assert.Equal(2, view.Masters[1].Overall.Games);
        Assert.DoesNotContain("Decks", JsonSerializer.Serialize(view));
        Assert.NotNull(summary.View(window, []).Decks);
    }
}
