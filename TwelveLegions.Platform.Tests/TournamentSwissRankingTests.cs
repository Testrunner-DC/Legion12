using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;
using static TwelveLegions.Server.L12SwissRanking;
using Table = TwelveLegions.Server.L12SwissStrength.Table;

namespace GrandUMI.Tests;

[Collection("Platform environment")]
public sealed class TournamentSwissRankingTests(ITestOutputHelper output)
{
    private static Match Game(int round, string a, string? b, string result = "player-a",
        Play evidence = Play.Confirmed)
        => new($"{round}-{a}", new Table(round, "swiss", "completed", a, b, result), evidence);

    private static readonly Match[] Cycle =
    [
        Game(1, "A", "B"), Game(1, "C", "D"),
        Game(2, "C", "A"), Game(2, "B", "D"),
        Game(3, "B", "C"), Game(3, "A", "D"),
    ];

    private static string[] Order(Result result)
        => result.Groups.Select(group => Assert.Single(group.Players)).ToArray();

    [Fact]
    public void ThreeWayCycleSurvivesEveryRosterAndTablePermutation()
    {
        // The existing pairing seeds remain A=1, B=2, C=3, D=4. They are never tie breakers.
        var permutations = Permute(Cycle).ToArray();
        var count = 0;
        foreach (var roster in Permute(new[] { "A", "B", "C", "D" }))
        foreach (var matches in permutations)
        {
            var result = Rank(roster, matches, 3);
            Assert.Equal(new[] { "C", "A", "B", "D" }, Order(result));
            Assert.Equal(new[] { 9, 4, 1, 14 }, Order(result).Select(id => result.LossSquares[id]));
            Assert.True(result.Cut(2).Confirmed.SetEquals(["C", "A"]));
            Assert.Equal(0, result.Cut(2).OpenPlaces);
            count++;
        }
        Assert.Equal(24 * 720, count);
        output.WriteLine($"E3 permutations={count} order=C,A,B,D cut=C,A");
    }

    private static IEnumerable<T[]> Permute<T>(T[] values)
    {
        if (values.Length == 0) yield return [];
        for (int i = 0; i < values.Length; i++)
        {
            var rest = values.Where((_, index) => index != i).ToArray();
            foreach (var tail in Permute(rest)) yield return [values[i], .. tail];
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OpponentLayersCannotBeOverturnedByLaterLosses(bool differentFirstLayer)
    {
        // Both A and D won once. A lost in round 1, D in round 3.
        // When B lost to G, only the second layer separates A from D.
        Match[] matches =
        [
            Game(1, "C", "A"), Game(1, "D", "E"),
            Game(2, "A", "B"), Game(2, "H", "E"),
            Game(3, "F", "D"), Game(3, "B", "G", differentFirstLayer ? "player-a" : "player-b"),
            Game(4, "F", "H")
        ];
        var ids = new[] { "A", "B", "C", "D", "E", "F", "G", "H" };
        var scores = L12SwissStrength.Calculate(ids, matches.Select(m => m.Game), 4);
        Assert.Equal(scores["A"].Wins, scores["D"].Wins);
        if (differentFirstLayer)
            Assert.True(scores["A"].OpponentRate.CompareTo(scores["D"].OpponentRate) > 0);
        else
        {
            Assert.Equal(scores["A"].OpponentRate, scores["D"].OpponentRate);
            Assert.True(scores["A"].OpponentsOpponentRate.CompareTo(scores["D"].OpponentsOpponentRate) > 0);
        }
        var result = Rank(ids.Reverse(), matches.Reverse(), 4);
        int Position(string id) => result.Groups.Single(g => g.Players.Contains(id)).Rank;
        Assert.True(Position("A") < Position("D"));
        Assert.True(Position("F") < Position("A"));
    }

    [Fact]
    public void FinalAdjudicationAloneSuppliesWinnerEvenWhenTheEnginePlayed()
    {
        // This is a current table snapshot, not the earlier engine result.
        var played = Game(2, "a", "b");
        var adjudicated = played with { Game = played.Game with { Result = "player-b" } };
        Assert.Equal("a", Order(Rank(["a", "b"], [played], 2))[0]);
        var changed = Rank(["a", "b"], [adjudicated], 2);
        Assert.Equal("b", Order(changed)[0]);
        Assert.Equal(4, changed.LossSquares["a"]);
        Assert.Equal(0, changed.LossSquares["b"]);
    }

    [Fact]
    public void DirectWinBeatsHigherLossSquareAndUnverifiedPlayCannotDecideCut()
    {
        // Two groups of two. A beat B despite losing earlier. D likewise beat C.
        Match[] matches =
        [
            Game(1, "C", "A"), Game(1, "B", "D"),
            Game(2, "A", "D"), Game(2, "B", "C"),
            Game(3, "B", "A", "player-b"), Game(3, "D", "C"),
        ];
        var result = Rank(["B", "C", "D", "A"], matches.Reverse(), 3);
        Assert.Equal(new[] { "A", "B", "D", "C" }, Order(result));
        Assert.Equal(1, result.LossSquares["A"]);
        Assert.Equal(9, result.LossSquares["B"]);
        Assert.All(result.Groups, g => Assert.Equal(Decision.HeadToHead, g.Decision));

        // A winner code alone is insufficient evidence of play.
        var match = matches[4];
        var unknown = Rank(["A", "B", "C", "D"], matches.Take(4)
            .Append(match with { Evidence = Play.Unknown }).Append(matches[5]), 3);
        Assert.Contains(match.Id, unknown.NeedsReview);
        Assert.Empty(unknown.Cut(1).Confirmed);
        Assert.Equal(1, unknown.Cut(1).OpenPlaces);
    }

    [Fact]
    public void DoNotReenterHeadToHeadAfterSplittingAGroupByLossSquares()
    {
        // All four have one win and identical rates. A beat B, but 3²+4² = 5².
        Match[] matches =
        [
            Game(3, "C", "A"), Game(3, "B", "D", "draw"),
            Game(4, "D", "A"), Game(4, "B", "C"),
            Game(5, "A", "B"), Game(5, "C", "D", "draw"),
        ];
        foreach (var ids in Permute(new[] { "A", "B", "C", "D" }))
        {
            var result = Rank(ids, matches, 5);
            Assert.Equal(new[] { 1, 3, 4 }, result.Groups.Select(g => g.Rank));
            Assert.Equal(25, result.LossSquares["A"]);
            Assert.Equal(25, result.LossSquares["B"]);
            var cut = result.Cut(1);
            Assert.Empty(cut.Confirmed);
            Assert.True(cut.Pending.SetEquals(["A", "B"]));
            Assert.Equal(1, cut.OpenPlaces);
            Assert.True(result.Cut(2).Confirmed.SetEquals(["A", "B"]));
            Assert.Empty(result.Cut(2).Pending);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DrawOrMissingEncounterUsesLossSquares(bool draw)
    {
        var matches = new List<Match> { Game(2, "C", "A"), Game(3, "D", "B") };
        if (draw) matches.Add(Game(1, "A", "B", "draw"));
        var result = Rank(["A", "B", "C", "D"], matches, 3);
        Assert.True(result.Groups[0].Players.SetEquals(["C", "D"]));
        Assert.Equal("B", Assert.Single(result.Groups[1].Players));
        Assert.Equal("A", Assert.Single(result.Groups[2].Players));
        Assert.Equal(Decision.LossSquares, result.Groups[1].Decision);
        Assert.True(result.Cut(3).Confirmed.SetEquals(["B", "C", "D"]));
    }

    [Theory]
    [InlineData("no-show-a", "A", "B")]
    [InlineData("no-show-b", "B", "A")]
    [InlineData("player-b", "A", "B")]
    public void UnplayedAwardsAreNotDirectWins(string decision, string absent, string present)
    {
        var result = Rank(["B", "A"], [
            Game(2, "A", "B", decision, Play.NotPlayed), Game(3, absent, null, "bye")
        ], 3);
        Assert.Equal(4, result.LossSquares[absent]);
        Assert.Equal(0, result.LossSquares[present]);
        Assert.Equal(absent, Order(result)[0]);
        Assert.Equal(Decision.LossSquares, result.Groups[0].Decision);
    }

    [Fact]
    public void DoubleAbsenceAndIncompleteOrLaterTablesHaveNoEffect()
    {
        var result = Rank(["z", "a"], [
            Game(1, "z", "a", "double-no-show", Play.Unknown),
            Game(2, "a", "z") with { Game = new(2, "elimination", "completed", "a", "z", "player-a") },
            Game(3, "z", "a") with { Game = new(3, "swiss", "waiting", "z", "a", null) },
            Game(4, "a", "z")
        ], 3);
        Assert.All(result.LossSquares.Values, value => Assert.Equal(0, value));
        Assert.True(Assert.Single(result.Groups).Players.SetEquals(["z", "a"]));
        Assert.Empty(result.NeedsReview);
        Assert.Equal(1, result.Cut(1).OpenPlaces);
        Assert.Empty(result.Cut(0).Confirmed);
        Assert.Throws<ArgumentOutOfRangeException>(() => result.Cut(3));
    }

    [Fact]
    public void ReplaySupersedesOldResultEvenWhileWaitingAndDuplicateSnapshotsCountOnce()
    {
        var old = Game(3, "A", "B");
        var waiting = old with { Replay = 1, Game = old.Game with { Result = null, Status = "waiting" } };
        var final = old with { Replay = 1, Game = old.Game with { Result = "player-b" } };
        foreach (var order in Permute(new[] { old, waiting }))
        {
            var result = Rank(["A", "B"], order, 3);
            Assert.All(result.LossSquares.Values, x => Assert.Equal(0, x));
            Assert.Empty(result.Cut(1).Confirmed);
        }
        foreach (var order in Permute(new[] { old, final, final }))
        {
            var result = Rank(["A", "B"], order, 3);
            Assert.Equal("B", Assert.Single(result.Cut(1).Confirmed));
            Assert.Equal(9, result.LossSquares["A"]);
            Assert.Equal(0, result.LossSquares["B"]);
        }
    }

    [Fact]
    public void ConflictingResultsAndDoubleBookingsNeverUseInputOrder()
    {
        var one = Game(1, "A", "B");
        foreach (var other in new[] {
            one with { Game = one.Game with { Result = "player-b" } },
            Game(1, "C", "A"), Game(2, "B", "A"),
            one with { Id = "other" }, one with { Replay = 1, Game = one.Game with { PlayerB = "C" } }
        })
        foreach (var order in Permute(new[] { one, other }))
            Assert.Throws<ArgumentException>(() => Rank(["A", "B", "C"], order, 2));
    }

    [Fact]
    public async Task SixEngineGamesResolveTheCycleWithoutRewritingTheOriginalStandings()
    {
        var root = Directory.CreateTempSubdirectory("rank-").FullName;
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
                officialCards: catalog.Cards);
            var players = new[] { "A", "B", "C", "D" }.ToDictionary(name => name,
                name => store.Register("SwissRank" + name, "password-123").Account!);
            var host = players["A"];
            var context = new L12AdminAuditContext("swiss-ranking", "tournaments.manage");
            var item = store.CreateTournament(host, new L12TournamentCreatePayload("同分回归", "swiss",
                "public", 4, DateTimeOffset.UtcNow.AddHours(1), "S01/S02", "", "after", "season", "",
                50, 5, SwissRounds: 3), context, true);
            foreach (var account in players.Values)
            {
                item = store.RegisterTournament(account, item.Id, new(), item.Version, context, true);
                var deck = store.Decks(account.Id).First();
                item = store.PreCheckInTournament(account, item.Id, new(deck.Name, "", deck.Id),
                    item.Version, context, true);
            }
            item = store.StartTournament(host, item.Id, item.Version, context, true);
            var names = players.ToDictionary(kv => kv.Value.Id, kv => kv.Key);
            Assert.Equal(players.Keys, item.Participants.OrderBy(p => p.Seed).Select(p => names[p.AccountId]));
            await using (var recorder = new MatchRecorder(Path.Combine(root, "matches.db")))
            {
                await recorder.InitializeAsync();
                using var surrender = JsonDocument.Parse("""{"type":"surrender"}""");
                for (var r = 1; r <= 3; ++r)
                {
                    if (r > 1) item = store.CreateNextRound(host, item.Id, item.Version, context, true);
                    foreach (var p in players.Values)
                        item = store.CheckInTournament(p, item.Id, r, new(null, true), item.Version, context, true);
                    item = store.StartTournamentRound(host, item.Id, r, item.Version, context, true);
                    foreach (var m in item.Rounds.Single(x => x.Number == r).Matches)
                    {
                        var a = names[m.PlayerAAccountId];
                        var b = names[m.PlayerBAccountId!];
                        var expected = Assert.Single(Cycle, x => x.Game.Round == r &&
                            ((x.Game.PlayerA == a && x.Game.PlayerB == b) || (x.Game.PlayerA == b && x.Game.PlayerB == a)));
                        var rooms = new L12RoomManager(catalog, recorder, store);
                        var left = Guid.NewGuid();
                        var right = Guid.NewGuid();
                        rooms.Connect(left, players[a].Id, players[a].Username);
                        rooms.Connect(right, players[b].Id, players[b].Username);
                        await rooms.EnterTournamentMatchAsync(left, item.Id, m.Id);
                        await rooms.EnterTournamentMatchAsync(right, item.Id, m.Id);
                        await rooms.HandleActionAsync(expected.Game.PlayerA == a ? right : left, surrender.RootElement);
                        item = store.Tournament(host, item.Id)!;
                    }
                    Assert.Equal("completed", item.Rounds.Single(x => x.Number == r).Status);
                }
                Assert.Equal(6, (await recorder.ListMatchesAsync()).Count);
            }
            var saved = store.Tournament(host, item.Id)!;
            var (ids, tables) = (saved.Participants.Select(p => p.AccountId).ToArray(),
                saved.Rounds.SelectMany(r => r.Matches.Select(m =>
                {
                    Assert.Contains(m.Events, e => e.Kind == "game-result" && e.ActorId == "game-engine"
                        && e.RecordedMatchId == m.RecordedMatchId && e.Result == m.Result);
                    return new Match(m.Id, new(r.Number, r.Stage, m.Status, m.PlayerAAccountId,
                        m.PlayerBAccountId, m.Result), Play.Confirmed, m.ReplayNumber);
                })).ToArray());
            var played = saved.Rounds.SelectMany(r => r.Matches).Select(m => m.RecordedMatchId).ToArray();
            Assert.All(played, id => Assert.False(string.IsNullOrWhiteSpace(id)));
            Assert.Equal(6, played.Distinct().Count());
            Assert.Equal(4, saved.FinalSwissStandings.Count);
            var original = JsonSerializer.Serialize(saved);
            string[] Files() => Directory.GetFiles(root, "*.db*").Order().Select(Digest).ToArray();
            var before = Files();
            var c = saved.FinalSwissStandings.Single(x => names[x.AccountId] == "C");
            var aStanding = saved.FinalSwissStandings.Single(x => names[x.AccountId] == "A");
            var comparison = store.TournamentRankingExplanation(null, item.Code, 3,
                Math.Min(c.Rank, aStanding.Rank), Math.Max(c.Rank, aStanding.Rank))!;
            Assert.Equal("loss-squares", comparison.OfficialBasis);
            Assert.Equal(new[] { "C", "A", "B", "D" }, saved.FinalSwissStandings.Select(x => names[x.AccountId]));
            Assert.Equal("multi", comparison.Trial.Direct);
            Assert.Equal(3, comparison.Trial.GroupSize);
            Assert.Equal("loss-squares", comparison.Trial.Basis);
            Assert.Equal(c.Rank, comparison.Trial.HigherRank);
            Assert.Equal(9, (c.Rank < aStanding.Rank ? comparison.Trial.First : comparison.Trial.Second)!.LossSquares);
            Assert.Equal(4, (c.Rank < aStanding.Rank ? comparison.Trial.Second : comparison.Trial.First)!.LossSquares);
            Assert.Equal("5/9", comparison.Trial.First!.OpponentRate);
            Assert.Equal(comparison.Trial.First.OpponentsOpponentRate, comparison.Trial.Second!.OpponentsOpponentRate);
            Assert.Null(store.TournamentRankingExplanation(host, item.Code, 4, 1, 2));
            output.WriteLine("T08 cycle " + JsonSerializer.Serialize(comparison));
            Assert.Contains(before, line => line.StartsWith("matches.db "));
            Assert.Contains(before, line => line.StartsWith("platform.db "));
            for (var i = 0; i < 100; i++)
            {
                var result = Rank(ids, tables, 3);
                Assert.Equal(new[] { "C", "A", "B", "D" }, Order(result).Select(id => names[id]));
                Assert.True(result.Cut(2).Confirmed.SetEquals([players["C"].Id, players["A"].Id]));
            }
            Assert.Equal(before, Files());
            Assert.Equal(original, JsonSerializer.Serialize(store.Tournament(host, item.Id)));
            output.WriteLine("engine=" + string.Join(",", played));
            output.WriteLine("old=" + string.Join(",", saved.FinalSwissStandings.Select(x => names[x.AccountId]))
                + " candidate=C,A,B,D calls=100 unchanged=" + string.Join(", ", before));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }

    private static string Digest(string path)
    {
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return $"{Path.GetFileName(path)} {file.Length} B {Convert.ToHexString(SHA256.HashData(file))}";
    }

    [Theory]
    [InlineData(8, 3)]
    [InlineData(16, 4)]
    [InlineData(32, 5)]
    [InlineData(64, 6)]
    [InlineData(256, 8)]
    public void MeasureAgainstStrengthOnlyOnTheSameSchedule(int players, int rounds)
    {
        var ids = Enumerable.Range(0, players).Select(i => $"P{i}").ToArray();
        var matches = new List<Match>();
        for (var r = 1; r <= rounds; ++r)
        for (var i = 0; i < players; ++i)
        {
            var j = i ^ r;
            if (i < j) matches.Add(Game(r, ids[i], ids[j], (i + r) % 3 == 0 ? "player-b" : "player-a"));
        }
        var tables = matches.Select(x => x.Game).ToArray();
        var result = Rank(ids, matches, rounds);
        Assert.Equal(players, result.Groups.Sum(g => g.Players.Count));
        Assert.Equal(Enumerable.Range(1, rounds).Sum(r => r * r * (players / 2)), result.LossSquares.Values.Sum());
        Assert.Equal(players / 2, result.Cut(players / 2).Confirmed.Count + result.Cut(players / 2).OpenPlaces);
        var a = Measure(() => L12SwissStrength.Calculate(ids, tables, rounds));
        var b = Measure(() => Rank(ids, matches, rounds));
        output.WriteLine($"players={players} rounds={rounds} tables={tables.Length} T01[{a}] T01+T02[{b}]");
    }

    private static string Measure(Action calculate)
    {
        for (var i = 0; i < 25; i++) calculate();
        var samples = new double[100];
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < samples.Length; ++i)
        {
            var start = Stopwatch.GetTimestamp();
            calculate();
            samples[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }
        allocated = (GC.GetAllocatedBytesForCurrentThread() - allocated) / samples.Length;
        Array.Sort(samples);
        return FormattableString.Invariant($"median={samples[49]:F1}us p95={samples[94]:F1}us bytes={allocated}");
    }
}
