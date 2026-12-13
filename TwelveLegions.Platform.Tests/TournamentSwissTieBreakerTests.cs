using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12SwissTieBreaker;
using Xunit.Abstractions;

namespace GrandUMI.Tests;

[Collection("Platform environment")]
public sealed class TournamentSwissTieBreakerTests(ITestOutputHelper output)
{
    private static L12AdminAuditContext Context() => new(Guid.NewGuid().ToString("N"), Reason: "Swiss tie test");

    [Theory]
    [InlineData("swiss", true)]
    [InlineData("swiss-cut", true)]
    [InlineData("single", false)]
    [InlineData("league", false)]
    public void OnlyNewSwissEventsOptInAndPreviewNeverPersists(string format, bool enabled)
    {
        using var f = new Fixture();
        var preview = f.Store.CreateTournament(f.Admin, f.Payload(format), Context(), false);
        Assert.DoesNotContain(preview.Id, f.Snapshot());
        var t = f.Create(format);
        var row = f.Row(t.Id);
        Assert.Equal(enabled, row.TryGetProperty("SwissTieVersion", out var version));
        if (enabled) Assert.Equal(1, version.GetInt32());
        Assert.False(row.TryGetProperty("SwissTieSeed", out _));
        Assert.DoesNotContain("SwissTie", JsonSerializer.Serialize(t));
        if (!enabled)
        {
            t = f.Join(t, 0);
            t = f.Join(t, 1);
            f.Store.StartTournament(f.Admin, t.Id, t.Version, Context(), true);
            Assert.DoesNotContain("SwissTie", f.Row(t.Id).GetRawText());
        }
    }

    [Fact]
    public void ImportedSwissEventHasNoNewFieldsEvenAfterResave()
    {
        using var f = new Fixture();
        var input = new L12LegacyTournamentInput("legacy-swiss", null, "历史瑞士赛", null, [],
            "registration", "swiss", "public", 8, null, "现行规则", "", "after", "season", "",
            50, 5, [], [], null, null, null);
        var preview = f.Store.ImportLegacyTournaments(f.Admin, new([input]), Context(), false);
        var imported = f.Store.ImportLegacyTournaments(f.Admin, new([input], preview.PreviewHash), Context(), true);
        var id = Assert.Single(imported.Tournaments).Id;
        f.Create("swiss");
        Assert.DoesNotContain("SwissTie", f.Row(id).GetRawText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpeningCommitsOnePrivateSeedWithTheSupplementedRosterAndSurvivesFailureAndRestore(bool automatic)
    {
        using var f = new Fixture(4);
        var t = f.Create("swiss", 2, automatic);
        t = f.Join(t, 0);
        t = f.Join(t, 1, ready: false);
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Join(t, 2));
        Assert.Equal(0, t.Counts.Waitlisted);
        var store = f.Store;
        if (automatic)
        {
            Assert.Equal(1, store.AdvanceAutomaticTournaments(f.Start.AddMinutes(-5)).Changed);
            Assert.Equal(1, store.AdvanceAutomaticTournaments(f.Start).Changed);
            t = store.Tournament(f.Admin, t.Id)!;
        }
        else t = global::TwelveLegions.Platform.Tests.TournamentSupplementTests.Open(store, f.Admin, t);
        t = global::TwelveLegions.Platform.Tests.TournamentSupplementTests.Join(store, f.Players[2], t);
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            global::TwelveLegions.Platform.Tests.TournamentSupplementTests.Join(store, f.Players[3], t));
        var initial = f.Snapshot();
        for (int i = 0; i < 3; ++i)
        {
            var preview = store.StartTournament(f.Admin, t.Id, t.Version, Context(), false);
            Assert.Single(preview.Rounds);
            Assert.DoesNotContain("SwissTie", JsonSerializer.Serialize(preview));
        }
        Assert.Equal(initial, f.Snapshot());
        Assert.DoesNotContain("SwissTieSeed", initial);

        void Commit()
        {
            if (automatic) Assert.Equal(1, store.AdvanceAutomaticTournaments(f.Start).Changed);
            else store.StartTournament(f.Admin, t.Id, t.Version, Context(), true);
        }

        store.StorageFailureInjector = step =>
        {
            if (step == "before-commit") throw new IOException("synthetic Swiss start failure");
        };
        try { Assert.ThrowsAny<IOException>(Commit); }
        finally { store.StorageFailureInjector = null; }
        Assert.Equal(initial, f.Snapshot());
        Assert.Empty(store.Tournament(f.Admin, t.Id)!.Rounds);
        Commit();
        var saved = store.Tournament(f.Admin, t.Id)!;
        var match = Assert.Single(Assert.Single(saved.Rounds).Matches);
        Assert.Equal(f.Players[0].Id, match.PlayerAAccountId);
        Assert.Equal(f.Players[2].Id, match.PlayerBAccountId);
        Assert.DoesNotContain(saved.Participants, p => p.AccountId == f.Players[3].Id);
        var seed = f.Seed(t.Id);
        Assert.Matches("^[0-9A-F]{32}$", seed);
        Assert.Equal(1, f.Row(t.Id).GetProperty("SwissTieVersion").GetInt32());

        if (automatic) Assert.Equal(0, store.AdvanceAutomaticTournaments(f.Start).Changed);
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            store.StartTournament(f.Admin, t.Id, t.Version, Context(), true));
        Assert.Equal(seed, f.Seed(t.Id));
        foreach (var viewer in f.Players.Append(f.Admin))
        {
            var json = JsonSerializer.Serialize(store.Tournament(viewer, t.Id));
            Assert.DoesNotContain("SwissTie", json);
            Assert.DoesNotContain(seed, json);
        }
        Assert.DoesNotContain(seed, JsonSerializer.Serialize(store.TournamentByCode(f.Admin, t.Code)));
        Assert.True(store.RehearseStorageRecovery().Success);
        using (var live = new SqliteConnection($"Data Source={f.Database};Mode=ReadOnly;Pooling=False"))
        using (var copy = new SqliteConnection($"Data Source={Path.Combine(f.Root, "copy.db")};Pooling=False"))
        {
            live.Open();
            copy.Open();
            live.BackupDatabase(copy);
        }
        foreach (var prefix in new[] { "platform", "copy" })
        {
            var reopened = f.Open(prefix + ".json");
            var round = reopened.Tournament(f.Admin, t.Id)!;
            Assert.Equal(match.Id, Assert.Single(Assert.Single(round.Rounds).Matches).Id);
            reopened.CheckInTournament(f.Players[2], t.Id, 1, new(null, true), round.Version, Context(), true);
            Assert.Equal(seed, f.Seed(t.Id, prefix + ".db"));
        }
        output.WriteLine($"automatic={automatic} previews=3 injectedRollback=ok restored=ok supplemented=ok");
    }

    [Fact]
    public async Task EngineResultsAndFirstRoundStillControlOfficialCutAcrossRestart()
    {
        using var f = new Fixture(4);
        var store = f.Store;
        var t = f.Create("swiss-cut", 4);
        for (int i = 0; i < 4; i++) t = f.Join(t, i);
        t = store.StartTournament(f.Admin, t.Id, t.Version, Context(), true);
        var seed = f.Seed(t.Id);
        var ids = f.Players.Select(p => p.Id).ToArray();
        Assert.Equal(ids, t.Rounds.Single().Matches.SelectMany(m => new[] { m.PlayerAAccountId, m.PlayerBAccountId! }));
        foreach (var p in f.Players)
            t = store.CheckInTournament(p, t.Id, 1, new(null, true), t.Version, Context(), true);
        t = store.StartTournamentRound(f.Admin, t.Id, 1, t.Version, Context(), true);
        await using (var recorder = new MatchRecorder(Path.Combine(f.Root, "matches.db")))
        {
            await recorder.InitializeAsync();
            using var surrender = JsonDocument.Parse("""{"type":"surrender"}""");
            foreach (var m in t.Rounds.Single().Matches)
            {
                var rooms = new L12RoomManager(f.Catalog, recorder, store);
                var a = Guid.NewGuid();
                var b = Guid.NewGuid();
                rooms.Connect(a, m.PlayerAAccountId, f.Players.Single(p => p.Id == m.PlayerAAccountId).Username);
                rooms.Connect(b, m.PlayerBAccountId!, f.Players.Single(p => p.Id == m.PlayerBAccountId).Username);
                await rooms.EnterTournamentMatchAsync(a, t.Id, m.Id);
                await rooms.EnterTournamentMatchAsync(b, t.Id, m.Id);
                await rooms.HandleActionAsync(b, surrender.RootElement);
            }
        }
        t = store.Tournament(f.Admin, t.Id)!;
        var played = t.Rounds.Single().Matches;
        Assert.All(played, m => Assert.Contains(m.Events, ev => ev.Kind == "game-result" &&
            ev.ActorId == "game-engine" && ev.RecordedMatchId == m.RecordedMatchId));
        var games = played.Select(m => new L12SwissRanking.Match(m.Id,
            new(1, "swiss", m.Status, m.PlayerAAccountId, m.PlayerBAccountId, m.Result),
            L12SwissRanking.Play.Confirmed)).ToArray();
        var firstFive = L12SwissRanking.Rank(ids, games, 1);
        Assert.Equal(2, firstFive.Groups.Count);
        Assert.Equal(1, firstFive.Cut(1).OpenPlaces);
        var candidate = Resolve(firstFive, t.Id, 1, seed);
        Assert.Equal(Status.Resolved, candidate.Status);
        Assert.Equal(0, candidate.Ranking.Cut(1).OpenPlaces);
        Assert.True(candidate.Ranking.Cut(2).Confirmed.SetEquals([ids[0], ids[2]]));
        Assert.Equal(Order(candidate.Ranking), t.FinalSwissStandings.Select(x => x.AccountId));
        var restarted = f.Open();
        var replay = Resolve(L12SwissRanking.Rank(ids.Reverse(), games.Reverse(), 1), t.Id, 1, f.Seed(t.Id));
        Assert.Equal(Order(candidate.Ranking), Order(replay.Ranking));
        var next = restarted.CreateNextRound(f.Admin, t.Id, t.Version, Context(), true);
        var final = Assert.Single(next.Rounds.Single(r => r.Stage == "elimination").Matches);
        Assert.Equal(t.FinalSwissStandings[0].AccountId, final.PlayerAAccountId);
        Assert.Equal(t.FinalSwissStandings[1].AccountId, final.PlayerBAccountId);
        Assert.Equal(seed, f.Seed(t.Id));
        output.WriteLine("engine=" + string.Join(",", played.Select(m => m.RecordedMatchId))
            + " privateOrderStable=true officialCutUnchanged=true");
    }

    private const string ExampleSeed = "000102030405060708090A0B0C0D0E0F";

    private static string[] Order(L12SwissRanking.Result ranking)
        => ranking.Groups.Select(g => Assert.Single(g.Players)).ToArray();

    [Fact]
    public void V1KnownOrderIsIndependentOfInputAndConfinedToTies()
    {
        string[] players = ["A", "B", "C", "D", "E"];
        var tied = L12SwissRanking.Rank(players, [], 0);
        var expected = new[] { "C", "E", "A", "D", "B" };
        Assert.Equal(expected, Order(Resolve(tied, "fixture", 1, ExampleSeed).Ranking));
        Assert.Equal(expected, Order(Resolve(L12SwissRanking.Rank(players.Reverse(), [], 0),
            "fixture", 1, ExampleSeed).Ranking));
        Assert.NotEqual(expected, Order(Resolve(tied, "another", 1, ExampleSeed).Ranking));
        Assert.NotEqual(expected, Order(Resolve(tied, "fixture", 1, new string('0', 32)).Ranking));
        Assert.Equal(1, tied.Cut(1).OpenPlaces);
        Assert.Equal(0, Resolve(tied, "fixture", 1, ExampleSeed).Ranking.Cut(1).OpenPlaces);
        var partial = L12SwissRanking.Rank(players,
            [new("one", new(1, "swiss", "completed", "B", "C", "player-a"), L12SwissRanking.Play.Confirmed)], 1);
        foreach (var seed in new[] { ExampleSeed, new string('0', 32) })
        {
            var result = Resolve(partial, "fixture", 1, seed);
            Assert.Equal("B", Order(result.Ranking)[0]);
            foreach (var group in partial.Groups.Where(g => g.Players.Count == 1))
                Assert.Same(group, result.Ranking.Groups[group.Rank - 1]);
            Assert.Equal(5, Order(result.Ranking).Distinct().Count());
        }
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(1, "")]
    [InlineData(1, "abc")]
    [InlineData(1, "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFG")]
    [InlineData(2, ExampleSeed)]
    [InlineData(null, ExampleSeed)]
    public void MissingCorruptAndUnknownSeedsLeaveTheCutUnresolved(int? version, string? seed)
    {
        var tied = L12SwissRanking.Rank(["B", "A"], [], 0);
        var result = Resolve(tied, "fixture", version, seed);
        Assert.Equal(Status.InvalidSeed, result.Status);
        Assert.Same(tied, result.Ranking);
        Assert.Equal(1, result.Ranking.Cut(1).OpenPlaces);
    }

    [Fact]
    public void LegacyCollisionAndUnverifiedPlayNeverUseAnAccountFallback()
    {
        var tied = L12SwissRanking.Rank(["B", "A"], [], 0);
        var legacy = Resolve(tied, "fixture", null, null);
        Assert.Equal(Status.Legacy, legacy.Status);
        Assert.Same(tied, legacy.Ranking);
        Assert.False(TryOrder([("B", new byte[32]), ("A", new byte[32])]));
        var prior = L12SwissRanking.Rank(["B", "A"],
            [new("pending", new(1, "swiss", "completed", "A", "B", "player-a"), L12SwissRanking.Play.Unknown)], 1);
        var review = Resolve(prior, "fixture", 1, ExampleSeed);
        Assert.Equal(Status.UnverifiedMatches, review.Status);
        Assert.Empty(review.Ranking.Cut(1).Confirmed);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    [InlineData(256)]
    public void AllTiedCostAndDistinctRankCount(int size)
    {
        var ids = Enumerable.Range(0, size).Select(i => $"id{i:D30}").ToArray();
        var prior = L12SwissRanking.Rank(ids, [], 0);
        var outcome = Resolve(prior, "fixture", 1, ExampleSeed);
        Assert.Equal(size, Order(outcome.Ranking).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, size), outcome.Ranking.Groups.Select(g => g.Rank));
        for (int i = 0; i < 25; i++) Resolve(prior, "fixture", 1, ExampleSeed);
        var samples = new double[100];
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < samples.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            Resolve(prior, "fixture", 1, ExampleSeed);
            samples[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }
        bytes = (GC.GetAllocatedBytesForCurrentThread() - bytes) / samples.Length;
        Array.Sort(samples);
        output.WriteLine(FormattableString.Invariant(
            $"size={size} median={samples[49]:F1}us p95={samples[94]:F1}us bytes={bytes}"));
    }

    private sealed class Fixture : IDisposable
    {
        internal readonly string Root = Directory.CreateTempSubdirectory("seed-").FullName;
        internal readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        internal readonly L12PlatformStore Store;
        internal readonly L12AccountView Admin;
        internal readonly L12AccountView[] Players;
        internal readonly DateTimeOffset Start = DateTimeOffset.UtcNow.AddMinutes(20);
        internal string Database => Path.Combine(Root, "platform.db");

        internal Fixture(int count = 2)
        {
            Store = Open();
            var owner = Store.Register("SeedOwner", "password-123").Account!;
            Assert.True(Store.SetRole(owner.Id, "admin"));
            Admin = Store.Accounts().Single(a => a.Id == owner.Id);
            Players = Enumerable.Range(0, count).Select(i => Store.Register($"SeedUser{i}", "password-123").Account!).ToArray();
        }

        internal L12PlatformStore Open(string file = "platform.json")
            => new(Path.Combine(Root, file), Catalog.PresetDecks, officialCards: Catalog.Cards);

        internal L12TournamentCreatePayload Payload(string format, int capacity = 2, bool automatic = false)
            => new("赛前签值", format, "public", capacity, Start, "现行规则", "", "after", "none", "", 50, 5,
                DisasterCardIds: [], CardRestrictions: [], SwissRounds: 1, CutSize: format == "swiss-cut" ? 2 : null,
                OperationMode: automatic ? "automated" : "managed");

        internal L12TournamentView Create(string format = "swiss", int capacity = 2, bool automatic = false)
            => Store.CreateTournament(Admin, Payload(format, capacity, automatic), Context(), true);

        internal L12TournamentView Join(L12TournamentView t, int i, bool ready = true)
        {
            var player = Players[i];
            t = Store.RegisterTournament(player, t.Id, new(), t.Version, Context(), true);
            if (!ready) return t;
            var deck = Store.Decks(player.Id).First();
            return Store.PreCheckInTournament(player, t.Id, new(deck.Name, "", deck.Id), t.Version, Context(), true);
        }

        internal string Snapshot(string file = "platform.db")
        {
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder {
                DataSource = Path.Combine(Root, file), Mode = SqliteOpenMode.ReadOnly, Pooling = false
            }.ToString());
            db.Open();
            using var query = db.CreateCommand();
            query.CommandText = "SELECT snapshot_json FROM platform_state WHERE singleton_id=1";
            return (string)query.ExecuteScalar()!;
        }

        internal JsonElement Row(string id, string file = "platform.db")
        {
            using var data = JsonDocument.Parse(Snapshot(file));
            return data.RootElement.GetProperty("Tournaments").EnumerateArray()
                .Single(t => t.GetProperty("Id").GetString() == id).Clone();
        }

        internal string Seed(string id, string file = "platform.db")
            => Row(id, file).GetProperty("SwissTieSeed").GetString()!;

        public void Dispose()
        {
            Store.StorageFailureInjector = null;
            SqliteConnection.ClearAllPools();
            Directory.Delete(Root, true);
        }
    }
}
