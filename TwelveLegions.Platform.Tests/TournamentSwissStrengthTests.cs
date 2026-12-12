using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;
using static TwelveLegions.Server.L12SwissStrength;

namespace GrandUMI.Tests;

[Collection("Platform environment")]
public sealed class TournamentSwissStrengthTests(ITestOutputHelper output)
{
    private static Table Game(int round, string a, string? b, string result = "player-a")
        => new(round, "swiss", "completed", a, b, result);

    [Fact]
    public void BothAveragesUseTheSameCutoffAndThePerOpponentFloor()
    {
        Table[] tables =
        [
            Game(1, "A", "B"), Game(1, "C", "D"),
            Game(2, "A", "C"), Game(2, "B", "D", "draw"),
            Game(3, "D", "A"), Game(3, "C", "B"),
            Game(2, "C", "A") with { Stage = "elimination" },
            Game(2, "D", "A") with { Status = "waiting" },
        ];
        var before = tables.ToArray();
        string[] ids = ["A", "B", "C", "D"];
        var scores = Calculate(ids, tables, 2);
        Assert.Equal(2, scores["A"].Wins);
        Assert.Equal(2, scores["B"].Played);
        Assert.Equal(new Rate(1, 3), scores["B"].WinRate);
        Assert.Equal(new Rate(1, 2), scores["C"].WinRate);
        // A met B (floor) and C (1/2). Both B and C met A (1) and D (floor).
        Assert.Equal(new Rate(5, 12), scores["A"].OpponentRate);
        Assert.Equal(new Rate(2, 3), scores["A"].OpponentsOpponentRate);
        Assert.Equal(new Rate(4, 9), Calculate(ids, tables, 3)["A"].OpponentRate);
        var reversed = Calculate(ids.Reverse(), tables.Reverse(), 2);
        foreach (var id in ids) Assert.Equal(scores[id], reversed[id]);
        Assert.Equal(before, tables);
    }

    [Fact]
    public void ByesAndAbsencesPreserveAwardedWinsButNeverCreateOpponents()
    {
        var scores = Calculate(["A", "B", "C", "D", "E", "F"],
        [
            Game(1, "A", "B", "player-b"), Game(1, "C", null, "bye"),
            Game(2, "A", null, "bye"), Game(2, "B", "C", "no-show-a"),
            Game(2, "D", "E", "double-no-show"), Game(3, "A", "E", "no-show-b"),
        ], 3);
        Assert.Equal(2, scores["A"].Wins);
        Assert.Equal(1, scores["A"].Played);
        Assert.Equal(new Rate(1, 3), scores["A"].WinRate);
        Assert.Equal(new Rate(1, 1), scores["A"].OpponentRate);
        Assert.Equal(1, scores["B"].Wins);
        Assert.Equal(new Rate(1, 1), scores["B"].WinRate);
        Assert.Equal(2, scores["C"].Wins);
        foreach (var id in new[] { "C", "D", "E", "F" })
        {
            Assert.Equal(0, scores[id].Played);
            Assert.Equal(new Rate(1, 3), scores[id].WinRate);
            Assert.Equal(new Rate(1, 3), scores[id].OpponentRate);
            Assert.Equal(new Rate(1, 3), scores[id].OpponentsOpponentRate);
        }
    }

    [Fact]
    public void RetiredOpponentsKeepTheirActualDenominators()
    {
        // B retires after round two. C plays all four. Each opponent gets one vote.
        var scores = Calculate(["A", "B", "C", "D", "E", "F"],
        [
            Game(1, "A", "B"), Game(1, "C", "D"),
            Game(2, "B", "D"), Game(2, "A", "C", "player-b"),
            Game(3, "C", "E"), Game(4, "C", "F", "draw"),
        ], 4);
        Assert.Equal(new Rate(1, 2), scores["B"].WinRate);
        Assert.Equal(new Rate(3, 4), scores["C"].WinRate);
        Assert.Equal(new Rate(5, 8), scores["A"].OpponentRate);
    }

    [Fact]
    public void EqualOpponentWinTotalsCanHaveDifferentOpponentRates()
    {
        // Both opponents of A and both opponents of B have two wins in total.
        // A faced a 2-2 and a 0-4. B faced two 1-1 players who then retired.
        var scores = Calculate(["A", "B", "C", "D", "E", "F", "G", "H"],
        [
            Game(1, "A", "C"), Game(1, "B", "E"), Game(1, "G", "D"), Game(1, "F", "H"),
            Game(2, "A", "D"), Game(2, "B", "F"), Game(2, "H", "C"), Game(2, "E", "G"),
            Game(3, "C", "D"), Game(4, "C", "G"), Game(4, "H", "D"),
        ], 4);
        Assert.Equal(scores["A"].Wins, scores["B"].Wins);
        Assert.Equal(scores["C"].Wins + scores["D"].Wins, scores["E"].Wins + scores["F"].Wins);
        Assert.Equal(new Rate(5, 12), scores["A"].OpponentRate);
        Assert.Equal(new Rate(1, 2), scores["B"].OpponentRate);
    }

    [Fact]
    public void EqualityAndComparisonDoNotUseDisplayRounding()
    {
        Assert.Equal(new Rate(1, 3), new Rate(3, 9));
        Assert.True(new Rate(1, 3).CompareTo(new Rate(33333, 100000)) > 0);
        Assert.True(new Rate(500001, 1000000).CompareTo(new Rate(1, 2)) > 0);
    }

    [Fact]
    public void IncompleteRostersAndUnrecognizedCompletedResultsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Calculate(["A"], [Game(1, "A", "B")], 1));
        Assert.Throws<ArgumentException>(() => Calculate(["A"], [Game(1, "A", "A")], 1));
        Assert.Throws<ArgumentException>(() => Calculate(["A", "B"], [Game(1, "A", "B", "unknown")], 1));
    }

    [Fact]
    public async Task EngineResultCanBeScoredWithoutChangingTheSavedTournament()
    {
        var root = Directory.CreateTempSubdirectory("swiss-").FullName;
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
                officialCards: catalog.Cards);
            var host = store.Register("SwissHost", "password-123").Account!;
            var player = store.Register("SwissPlayer", "password-123").Account!;
            var context = new L12AdminAuditContext("swiss-strength", "tournaments.manage");
            var item = store.CreateTournament(host, new L12TournamentCreatePayload("瑞士轮测试", "swiss",
                "public", 2, DateTimeOffset.UtcNow.AddHours(1), "S01/S02", "", "after", "season", "",
                50, 5, SwissRounds: 1), context, true);
            foreach (var account in new[] { host, player })
            {
                item = store.RegisterTournament(account, item.Id, new(), item.Version, context, true);
                var deck = store.Decks(account.Id).First();
                item = store.PreCheckInTournament(account, item.Id, new(deck.Name, "", deck.Id),
                    item.Version, context, true);
            }
            item = store.StartTournament(host, item.Id, item.Version, context, true);
            foreach (var account in new[] { host, player })
                item = store.CheckInTournament(account, item.Id, 1, new(null, true), item.Version, context, true);
            item = store.StartTournamentRound(host, item.Id, 1, item.Version, context, true);
            var tableId = Assert.Single(item.Rounds[0].Matches).Id;
            await using (var recorder = new MatchRecorder(Path.Combine(root, "matches.db")))
            {
                await recorder.InitializeAsync();
                var rooms = new L12RoomManager(catalog, recorder, store);
                var session = Guid.NewGuid();
                var other = Guid.NewGuid();
                rooms.Connect(session, host.Id, host.Username);
                rooms.Connect(other, player.Id, player.Username);
                await rooms.EnterTournamentMatchAsync(session, item.Id, tableId);
                await rooms.EnterTournamentMatchAsync(other, item.Id, tableId);
                using var surrender = JsonDocument.Parse("""{"type":"surrender"}""");
                await rooms.HandleActionAsync(session, surrender.RootElement);
            }

            var saved = store.Tournament(host, item.Id)!;
            var match = Assert.Single(saved.Rounds[0].Matches);
            Assert.Contains(match.Events, ev => ev.Kind == "game-result" && ev.ActorId == "game-engine");
            Assert.Equal("player-b", match.Result);
            Assert.Equal(0, saved.FinalSwissStandings.Single(s => s.AccountId == player.Id).OpponentScore);
            var baseline = JsonSerializer.Serialize(saved);
            var tables = saved.Rounds.SelectMany(round => round.Matches.Select(m => new Table(
                round.Number, round.Stage, m.Status, m.PlayerAAccountId, m.PlayerBAccountId, m.Result))).ToArray();
            var ids = saved.Participants.Select(p => p.AccountId).ToArray();
            string[] DatabaseFiles() => Directory.GetFiles(root, "*.db*").Order().ToArray();
            var files = DatabaseFiles();
            Assert.Contains(Path.Combine(root, "matches.db"), files);
            Assert.Contains(Path.Combine(root, "platform.db"), files);
            var before = files.Select(Digest).ToArray();
            for (var i = 0; i < 100; ++i)
            {
                var scores = Calculate(ids, tables, 1);
                Assert.Equal(1, scores[player.Id].Wins);
                Assert.Equal(new Rate(1, 3), scores[player.Id].OpponentRate);
                Assert.Equal(new Rate(1, 1), scores[host.Id].OpponentRate);
            }
            Assert.Equal(before, DatabaseFiles().Select(Digest).ToArray());
            Assert.Equal(baseline, JsonSerializer.Serialize(store.Tournament(host, item.Id)));
            output.WriteLine($"matchId={match.RecordedMatchId}, unchanged after 100 calls: {string.Join(", ", before)}");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData(8, 3)]
    [InlineData(16, 4)]
    [InlineData(32, 5)]
    [InlineData(64, 6)]
    [InlineData(256, 8)]
    public void EveryTableContributesExactlyTwoAppearances(int players, int rounds)
    {
        var ids = Enumerable.Range(0, players).Select(i => $"P{i}").ToArray();
        var tables = new List<Table>();
        for (var r = 1; r <= rounds; r++)
        for (var i = 0; i < players; i++)
        {
            var j = i ^ r;
            if (i < j) tables.Add(Game(r, ids[i], ids[j], (i + r) % 3 == 0 ? "player-b" : "player-a"));
        }
        var scores = Calculate(ids, tables, rounds);
        Assert.Equal(players, scores.Count);
        Assert.All(scores.Values, score => Assert.Equal(rounds, score.Played));
        Assert.Equal(tables.Count, scores.Values.Sum(score => score.Wins));

        // Diagnostic only. Do not make timing a pass criterion on shared CI hosts.
        for (var i = 0; i < 10; ++i) Calculate(ids, tables, rounds);
        var samples = new double[100];
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < samples.Length; ++i)
        {
            var start = Stopwatch.GetTimestamp();
            Calculate(ids, tables, rounds);
            samples[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }
        allocated = (GC.GetAllocatedBytesForCurrentThread() - allocated) / samples.Length;
        Array.Sort(samples);
        output.WriteLine($"players={players} rounds={rounds} tables={tables.Count} " +
            $"median={samples[49]:F1}us p95={samples[94]:F1}us allocated={allocated} B/call");
    }

    private static string Digest(string path)
    {
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return $"{Path.GetFileName(path)} {file.Length} B {Convert.ToHexString(SHA256.HashData(file))}";
    }
}
