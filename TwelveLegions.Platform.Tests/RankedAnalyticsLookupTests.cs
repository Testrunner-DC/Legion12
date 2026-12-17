using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class RankedAnalyticsLookupTests
{
    [Fact]
    public void LargeProjectionMatchesIndividualDecisionsAndRefreshesOnNextRead()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var data = typeof(L12PlatformStore).GetProperty("_data", flags)!.GetValue(store)!;
        var check = typeof(L12PlatformStore).GetMethod("IsRankedMatchExcludedLocked", flags)!;
        var master = f.Catalog.Cards.Values.First(card => card.CardType == "master" && card.Id != "S01-02M2");
        var now = DateTimeOffset.UtcNow;
        var source = Enumerable.Range(0, 256).Select(i => new L12RankingMatch($"round{i}", "A", "B",
            now.AddHours(-2).ToString("O"), now.AddHours(-1).ToString("O"), 0, master.NameZh,
            master.NameZh, 0, master.Id, master.Id)).ToArray();

        void Add(string field, params (string Key, object Value)[] props)
        {
            var rows = (System.Collections.IList)data.GetType().GetProperty(field)!.GetValue(data)!;
            var type = rows.GetType().GetGenericArguments()[0];
            var row = Activator.CreateInstance(type, nonPublic: true)!;
            foreach (var (key, value) in props) type.GetProperty(key)!.SetValue(row, value);
            rows.Add(row);
        }
        void AssertEligible(int expected)
        {
            var direct = source.Count(row => !(bool)check.Invoke(store, [row.MatchId])!);
            Assert.Equal(expected, direct);
            Assert.Equal(direct, store.RankedAnalytics(source, "7d", now).Summary.Matches);
        }

        AssertEligible(256);
        Add("RankedSeasonResetRepairs", ("TransitionMatchIds", new List<string> { "ROUND1" }));
        Add("RankedHeldRewards", ("MatchId", "ROUND2"));
        Add("RankedIntegrityDecisions", ("Id", "case3"), ("Revision", 1L), ("Disposition", "confirmed"),
            ("MatchIds", new List<string> { "Round3", "round4" }));
        Add("RankedIntegrityDecisions", ("Scope", "account"), ("Disposition", "confirmed"),
            ("MatchIds", new List<string> { "round5" }));
        AssertEligible(252);
        Add("RankedIntegrityDecisions", ("RevokesDecisionId", "CASE3"), ("Disposition", "revoked"),
            ("Revision", 2L), ("MatchIds", new List<string> { "round3", "round4" }));
        Add("RankedIntegrityDecisions", ("Disposition", "normal"), ("Revision", 3L),
            ("MatchIds", new List<string> { "round2" }));
        AssertEligible(255);
        Add("RankedIntegrityDecisions", ("Disposition", "review"), ("Revision", 4L),
            ("MatchIds", new List<string> { "round2", "round6" }));
        AssertEligible(254);
    }

    [Fact]
    public void SeasonPagePreservesFactionTitlesOrderingAndViewerRankBeyondCutoff()
    {
        using var f = new RankedIdentityFixture();
        var alpha = f.CreateAccount("rankalpha");
        var beta = f.CreateAccount("rankbeta");
        var gamma = f.CreateAccount("rankgamma");
        var outsider = f.CreateAccount("rankout");
        f.CommitProfile(gamma.Id, "order", 9000, 10);
        f.CommitProfile(beta.Id, "order", 9000, 10);
        f.CommitProfile(alpha.Id, "chaos", 10000, 10);
        f.CommitProfile(outsider.Id, "order", 11000, 0);
        var page = f.Store.RankedLeaderboard(limit: 1, viewerAccountId: gamma.Id.ToUpperInvariant());
        Assert.Equal(new[] { "rankalpha", "rankgamma" }, page.Select(row => row.Username));
        Assert.Equal(new[] { 1, 3 }, page.Select(row => row.Rank));
        Assert.Equal(3, f.Store.LastLeaderboardIndexUpdates);
        Assert.False(f.Store.LastSeasonIndexHit);
        var revision = f.Store.Version;
        Assert.True(f.Store.Login("rankalpha", "Password123!").Success);
        Assert.True(f.Store.Version > revision);
        var faction = f.Store.RankedLeaderboard("ORDER");
        Assert.True(f.Store.LastSeasonIndexHit);
        Assert.Equal(0, f.Store.LastLeaderboardIndexUpdates);
        Assert.Equal(new[] { "rankbeta", "rankgamma" }, faction.Select(row => row.Username));
        Assert.Equal(faction[1].Titles, page[1].Titles);
        Assert.Equal(2, faction[1].Rank);
        f.CommitProfile(gamma.Id, "order", 12000, 10);
        Assert.Equal("rankgamma", f.Store.RankedLeaderboard().First().Username);
        Assert.False(f.Store.LastSeasonIndexHit);
        Assert.Equal(1, f.Store.LastLeaderboardIndexUpdates);
        Assert.True(f.Store.LastSeasonIndexAdjusted);
        Assert.Equal("rankbeta", f.Store.RankedLeaderboard("order", 1, beta.Id).Last().Username);
        Assert.True(f.Store.LastSeasonIndexHit);
        f.CommitProfile(gamma.Id, "chaos", 12000, 10);
        Assert.Equal("rankbeta", Assert.Single(f.Store.RankedLeaderboard("order")).Username);
        Assert.False(f.Store.LastSeasonIndexAdjusted);
        Assert.False(f.Store.LastSeasonIndexHit);
        Assert.Equal(0, f.Store.LastLeaderboardIndexUpdates);
        f.CommitProfile(gamma.Id, "order", 12000, 0);
        Assert.Equal(2, f.Store.RankedLeaderboard().Count);
        Assert.Equal(1, f.Store.LastLeaderboardIndexUpdates);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwentyThousandMatchesResolveEachDistinctIdentityOnlyOnce(bool legacyNames)
    {
        using var f = new RankedIdentityFixture();
        var firstLogin = f.Store.Register("lkfirst", "Password123!");
        var secondLogin = f.Store.Register("lksecond", "Password123!");
        Assert.True(firstLogin.Success, firstLogin.Message);
        Assert.True(secondLogin.Success, secondLogin.Message);
        var first = firstLogin.Account!;
        var second = secondLogin.Account!;
        var masters = f.Catalog.Cards.Values.Where(card => card.CardType == "master" && card.Id != "S01-02M2")
            .OrderBy(card => card.Id, StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        Assert.Equal(2, masters.Length);
        var now = DateTimeOffset.UtcNow;
        var source = Enumerable.Range(0, 20_000).Select(index => new L12RankingMatch(
            "lookup-" + index, "first", "second", now.AddHours(-2).ToString("O"), now.AddHours(-1).ToString("O"),
            index % 2, masters[0].NameZh, masters[1].NameZh, index % 2,
            legacyNames ? null : masters[0].Id, legacyNames ? null : masters[1].Id,
            index % 2 == 0 ? first.Id : first.Id.ToUpperInvariant(), second.Id)).ToArray();
        var lookups = new Dictionary<string, int>(StringComparer.Ordinal);
        f.Store.RankedAnalyticsLookupObserver = kind => lookups[kind] = lookups.GetValueOrDefault(kind) + 1;
        var result = f.Store.RankedAnalytics(source, "7d", now);
        Assert.Equal(20_000, result.Summary.Matches);
        Assert.Equal(2, result.Summary.ActiveMasters);
        Assert.All(result.Masters, row => Assert.Equal(20_000, row.Games));
        Assert.Equal(2, lookups.GetValueOrDefault("master"));
        Assert.Equal(2, lookups.GetValueOrDefault("account"));
        lookups.Clear();
        var players = f.Store.RankedIntervalLeaderboard(source, "7d", observedAt: now);
        Assert.Equal(20_000, players.Sum(row => row.Wins));
        Assert.Equal(2, lookups.GetValueOrDefault("master"));
        Assert.Equal(2, lookups.GetValueOrDefault("account"));
    }

    [Fact]
    public void RequestLocalLookupsKeepLegacyIdentitySemanticsAndRefreshAccountAuthority()
    {
        using var f = new RankedIdentityFixture();
        var firstResult = f.Store.Register("lkfirst", "Password123!");
        var secondResult = f.Store.Register("lksecond", "Password123!");
        Assert.True(firstResult.Success, firstResult.Message);
        Assert.True(secondResult.Success, secondResult.Message);
        var first = firstResult.Account!; var second = secondResult.Account!;
        var master = f.Catalog.Cards.Values.First(card => card.CardType == "master" && card.Id != "S01-02M2");
        var now = DateTimeOffset.UtcNow;
        L12RankingMatch Match(string id) => new(id, "old-name-a", "old-name-b",
            now.AddHours(-2).ToString("O"), now.AddHours(-1).ToString("O"), 0,
            master.NameZh, master.NameZh, 0, master.Id, master.Id, first.Id, second.Id);
        var valid = Match("valid");
        var source = new[] { valid, valid with { MatchId = "VALID", Winner = 1 },
            Match("legacy") with { MasterId0 = null, MasterId1 = null },
            Match("unknown-account") with { AccountId0 = "unknown-historical-id" },
            Match("missing-account") with { AccountId0 = null },
            Match("bad-explicit") with { MasterId0 = "unknown-master" },
            Match("blank-explicit") with { MasterId0 = "" },
            Match("bad-legacy") with { MasterId0 = null, Master0 = "unknown-name" },
            Match("wrong-namespace") with { MasterId0 = null, Master0 = master.Id },
            Match("bad-clock") with { StartedUtc = "broken" } };
        var firstRead = f.Store.RankedAnalytics(source, "7d", now);
        Assert.Equal(4, firstRead.Summary.Matches);
        Assert.Equal(8, Assert.Single(firstRead.Masters).Games);
        Assert.Equal(4, Assert.Single(firstRead.Masters).Wins);
        f.Store.SetAccountDisabled(f.Admin, first.Id, true, "synthetic disable", f.Context, true);
        Assert.Equal(2, f.Store.RankedAnalytics(source, "7d", now).Summary.Matches);
        f.Store.SetAccountDisabled(f.Admin, first.Id, false, "synthetic enable", f.Context, true);
        Assert.Equal(4, f.Store.RankedAnalytics(source, "7d", now).Summary.Matches);
        // A name-only/null-account row cannot earn a stable-account interval credit.
        Assert.Equal(3, f.Store.RankedIntervalLeaderboard(source, "7d", observedAt: now).Sum(row => row.Wins));
        // Re-reading the same source is not a settled cache or a write to the underlying matches.
        Assert.Equal(0, valid.Winner);
        Assert.Equal(1, source[1].Winner);
    }
}
