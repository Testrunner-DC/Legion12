using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit.Abstractions;

namespace GrandUMI.Tests;

[Collection("Platform environment")]
public sealed class TournamentFinishTests(ITestOutputHelper output)
{
    private static L12AdminAuditContext Context() => new(Guid.NewGuid().ToString("N"), Reason: "Tournament finish test");

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static L12TournamentView Start(Fixture f, string format, string visibility = "public", int rounds = 1)
    {
        var t = f.Store.CreateTournament(f.Admin, f.Payload(format, f.Players.Length)
            with { RegistrationVisibility = visibility, SwissRounds = rounds }, Context(), true);
        for (var i = 0; i < f.Players.Length; i++) t = f.Join(t, i);
        return f.Store.StartTournament(f.Admin, t.Id, t.Version, Context(), true);
    }

    private static L12TournamentView Rule(Fixture f, L12TournamentView t, string result = "player-a")
    {
        foreach (var m in t.Rounds.Last().Matches.Where(m => m.PlayerBAccountId is not null))
            t = f.Store.ApplyTournamentRuling(f.Admin, t.Id, m.Id,
                new("result", null, result, "test result"), t.Version, Context(), true);
        return f.Store.Tournament(f.Admin, t.Id)!;
    }

    private static string[] Digests(Fixture f) => Directory.GetFiles(f.Root, "platform*")
        .Where(p => !p.EndsWith("-shm")).Order().Select(p => Path.GetFileName(p) + ":" +
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))).ToArray();

    [Fact]
    public async Task SwissSecondWinsFinalAcrossAllViewsWithoutChangingSnapshot()
    {
        using var f = new Fixture(4);
        var store = f.Store;
        var t = Start(f, "swiss-cut");
        await using var recorder = new MatchRecorder(Path.Combine(f.Root, "matches.db"));
        await recorder.InitializeAsync();
        using var surrender = JsonDocument.Parse("""{"type":"surrender"}""");
        var games = new List<string?>();
        for (var round = 1; round <= 2; round++)
        {
            if (round == 2)
            {
                store.CreateNextRound(f.Admin, t.Id, t.Version, Context(), true);
                t = store.Tournament(f.Admin, t.Id)!;
                Assert.All(t.Participants, p => Assert.Null(p.Finish?.FinalRank));
                Assert.Equal(2, t.Participants.Count(p => p.Finish?.Stage == "not-qualified"));
            }
            var matches = t.Rounds.Last().Matches;
            foreach (var p in f.Players.Where(p => matches.Any(m =>
                         m.PlayerAAccountId == p.Id || m.PlayerBAccountId == p.Id)))
                t = store.CheckInTournament(p, t.Id, round, new(null, true), t.Version, Context(), true);
            t = store.StartTournamentRound(f.Admin, t.Id, round, t.Version, Context(), true);
            foreach (var m in matches)
            {
                var rooms = new L12RoomManager(f.Catalog, recorder, store);
                var a = Guid.NewGuid();
                var b = Guid.NewGuid();
                rooms.Connect(a, m.PlayerAAccountId, f.Players.Single(p => p.Id == m.PlayerAAccountId).Username);
                rooms.Connect(b, m.PlayerBAccountId!, f.Players.Single(p => p.Id == m.PlayerBAccountId).Username);
                await rooms.EnterTournamentMatchAsync(a, t.Id, m.Id);
                await rooms.EnterTournamentMatchAsync(b, t.Id, m.Id);
                await rooms.HandleActionAsync(round == 1 ? b : a, surrender.RootElement);
            }
            t = store.Tournament(f.Admin, t.Id)!;
            games.AddRange(t.Rounds.Last().Matches.Select(m => m.RecordedMatchId));
        }
        Assert.Equal(3, games.Count);
        Assert.All(games, id => Assert.False(string.IsNullOrEmpty(id)));
        var before = JsonSerializer.Serialize(t.FinalSwissStandings);
        t = store.CompleteTournament(f.Admin, t.Id, t.Version, Context(), true);
        var winner = f.Players.Single(p => p.Id == t.FinalSwissStandings[1].AccountId);
        var digests = Digests(f);
        Assert.NotEmpty(digests);
        using var measurement = L12PlatformStore.BeginSyntheticStorageMeasurement();
        var player = store.TournamentByCode(winner, t.Code)!;
        var staff = store.Tournament(f.Admin, t.Id)!;
        var guest = store.PublicTournamentByCode(t.Code)!;
        var career = store.TournamentCareer(winner);
        var entry = Assert.Single(career.Items);
        Assert.Null(Assert.Single(store.TournamentCareer(f.Admin).Items).Finish);
        Assert.Equal(1, entry.FinalRank);
        Assert.True(entry.Finish is { SwissRank: 2, FinalRank: 1 });
        Assert.Equal(entry.Finish, guest.Participants.Single(p => p.Name == winner.Username).Finish);
        Assert.Equal(entry.Finish, player.Participants.Single(p => p.AccountId == winner.Id).Finish);
        Assert.Equal(entry.Finish, staff.Participants.Single(p => p.AccountId == winner.Id).Finish);
        Assert.True(staff.Participants.Single(p => p.Finish!.SwissRank == 1).Finish is { FinalRank: 2 });
        Assert.Equal(before, JsonSerializer.Serialize(staff.FinalSwissStandings));
        Assert.All(f.Players, p => Assert.DoesNotContain(p.Id, JsonSerializer.Serialize(guest)));
        var io = measurement.Complete();
        Assert.Equal(0, io.SqlitePageWrites + io.MirrorBytes + io.InstrumentationErrors);
        Assert.Equal(digests, Digests(f));
        output.WriteLine($"games={string.Join(",", games)} unchanged={digests.Length} files, selects={io.SelectStatements}, writes=0");
    }

    [Fact]
    public void RealNonPowerOfTwoBracketIncludesByesButOnlyAwardsTwoPlaces()
    {
        using var f = new Fixture(7);
        var t = Start(f, "single");
        Assert.Single(t.Rounds[0].Matches, m => m.PlayerBAccountId is null);
        for (var i = 1; i <= 3; i++)
        {
            Assert.All(t.Participants, p => Assert.Null(p.Finish?.FinalRank));
            t = Rule(f, t);
            if (i < 3)
            {
                f.Store.CreateNextRound(f.Admin, t.Id, t.Version, Context(), true);
                t = f.Store.Tournament(f.Admin, t.Id)!;
            }
        }
        var results = t.Participants.Select(p => p.Finish!).ToArray();
        Assert.All(results, r => Assert.Null(r.SwissRank));
        Assert.Equal(3, results.Count(r => r is { Stage: "eliminated", FieldSize: 8, FinalRank: null }));
        Assert.Equal(2, results.Count(r => r is { Stage: "eliminated", FieldSize: 4, FinalRank: null }));
        Assert.Equal(new[] { 1, 2 }, results.Where(r => r.FinalRank.HasValue).Select(r => r.FinalRank!.Value).Order());
        var final = t.Rounds.Last().Matches.Single();
        var champion = f.Players.Single(p => p.Id == final.PlayerAAccountId);
        Assert.Equal(1, Assert.Single(f.Store.TournamentCareer(champion).Items).FinalRank);
        f.Store.RequestTournamentRematch(f.Admin, t.Id, final.Id, new("replay"), t.Version, Context(), true);
        t = f.Store.Tournament(f.Admin, t.Id)!;
        Assert.All(t.Participants, p => Assert.Null(p.Finish!.FinalRank));
        Assert.Null(Assert.Single(f.Store.TournamentCareer(champion).Items).FinalRank);
        t = Rule(f, t, "player-b");
        Assert.Equal(2, Assert.Single(f.Store.TournamentCareer(champion).Items).FinalRank);
        f.Store.CreateTournamentJudgeCase(champion, t.Id, new(final.Id, "result", "normal", "verify"),
            t.Version, Context(), true);
        t = f.Store.Tournament(f.Admin, t.Id)!;
        Assert.All(t.Participants, p => Assert.Null(p.Finish!.FinalRank));
    }

    [Fact]
    public void SwissSnapshotChangesFromProvisionalToOfficialAndRestrictedNamesStayRestricted()
    {
        using var f = new Fixture(4);
        var t = Rule(f, Start(f, "swiss", "staff", 2));
        Assert.All(t.Participants, p => Assert.True(p.Finish is { Stage: "provisional", SwissRound: 1, FinalRank: null }));
        t = Rule(f, f.Store.CreateNextRound(f.Admin, t.Id, t.Version, Context(), true));
        var guest = f.Store.PublicTournamentByCode(t.Code)!;
        Assert.Empty(guest.Participants);
        Assert.DoesNotContain("finish", JsonSerializer.Serialize(guest, Web));
        Assert.Equal(4, t.Participants.Count);
        Assert.All(Assert.Single(f.Store.Tournaments(f.Admin).Items).Participants, p => Assert.Null(p.Finish));
        var refreshed = Assert.Single(f.Store.Tournaments(f.Admin, finishId: t.Id).Items);
        Assert.Equal(t.Participants.Select(p => p.Finish), refreshed.Participants.Select(p => p.Finish));
        foreach (var p in f.Players)
        {
            var self = Assert.Single(f.Store.Tournament(p, t.Id)!.Participants);
            Assert.Equal(p.Id, self.AccountId);
            var limited = Assert.Single(f.Store.Tournaments(p, finishId: t.Id).Items);
            Assert.Equal(self.Finish, Assert.Single(limited.Participants).Finish);
            var rank = t.FinalSwissStandings.Single(s => s.AccountId == p.Id).Rank;
            Assert.Equal(rank, self.Finish!.FinalRank);
            Assert.Equal(rank, Assert.Single(f.Store.TournamentCareer(p).Items).FinalRank);
        }
        Assert.Throws<L12TournamentScopeException>(() => f.Store.TournamentCareer(f.Players[0], f.Players[1].Id));
    }

    [Fact]
    public void DroppedWinnerDoesNotPromoteAByeToChampion()
    {
        using var f = new Fixture(4);
        var t = Rule(f, Start(f, "single"));
        var winner = f.Players.Single(p => p.Id == t.Rounds[0].Matches[0].PlayerAAccountId);
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Store.DropTournament(winner, t.Id, t.Version, Context(), true));
        TournamentCompatibilitySample.HistoricalDrop(f.Store, t.Id, winner.Id);
        f.Store.CreateNextRound(f.Admin, t.Id, t.Version, Context(), true);
        t = f.Store.Tournament(f.Admin, t.Id)!;
        Assert.Equal("bye", Assert.Single(t.Rounds.Last().Matches).Result);
        Assert.All(t.Participants, p => Assert.Null(p.Finish!.FinalRank));
        Assert.True(Assert.Single(f.Store.TournamentCareer(winner).Items).Finish is { Exit: "dropped", FieldSize: 4 });
    }

    [Fact]
    public void CompleteCommandAndIdempotentReplayNeverPersistDerivedFinishes()
    {
        using var f = new Fixture();
        var t = Rule(f, Start(f, "single"));
        var id = Guid.NewGuid().ToString("N");
        var command = new L12AdminCommandEnvelope<string>(id, id, "tournament.complete", f.Admin,
            DateTimeOffset.UtcNow, $"tournament:{t.Id}", "finish", false, t.Version, t.Id,
            Context() with { CommandId = id, IdempotencyKey = id, ExpectedVersion = t.Version });
        var bus = new L12AdminCommandBus(f.Store);
        L12AdminCommandResult<L12TournamentView> End() =>
            bus.Execute(command, L12Permission.TournamentsManage, current =>
                L12AdminCommandResult<L12TournamentView>.Ok(f.Store.CompleteTournament(current.Actor,
                    t.Id, t.Version, current.AuditContext, true)), scopedAuthorization: _ => true);
        var original = End();
        Assert.True(original.Success, original.Message);
        var replay = End();
        Assert.True(replay.Success && replay.Replayed);
        foreach (var response in new[] { original, replay })
        {
            Assert.All(response.Value!.Participants, p => Assert.Null(p.Finish));
            var saved = response.Command!.Result!.Value.GetRawText();
            Assert.DoesNotContain("\"finish\"", saved);
            Assert.Equal(JsonSerializer.Serialize(response.Value, Web), saved);
        }
        Assert.Contains(f.Open().Tournament(f.Admin, t.Id)!.Participants, p => p.Finish?.FinalRank == 1);
    }

    [Fact]
    public void LegacyWithoutResultsDoesNotInventPlaces()
    {
        using var f = new Fixture();
        var input = new L12LegacyTournamentInput("legacy-single", null, "历史单败", null, [],
            "completed", "single", "public", 8, null, "现行规则", "", "after", "season", "",
            50, 5, [new(f.Players[0].Username)], [], null, null, null);
        var preview = f.Store.ImportLegacyTournaments(f.Admin, new([input]), Context(), false);
        var t = Assert.Single(f.Store.ImportLegacyTournaments(f.Admin, new([input], preview.PreviewHash), Context(), true).Tournaments);
        Assert.Null(Assert.Single(t.Participants).Finish);
        var detail = f.Store.Tournament(f.Admin, t.Id)!;
        Assert.True(Assert.Single(detail.Participants).Finish is { Stage: "unknown", FinalRank: null });
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    [InlineData(256)]
    public void FullPublicResponseSizeAndReadCost(int size)
    {
        // Inject a synthetic Swiss snapshot and complete bracket into this test's isolated in-memory store.
        using var f = new Fixture(0);
        var data = typeof(L12PlatformStore).GetProperty("_data", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(f.Store)!;
        var rows = (System.Collections.IList)data.GetType().GetProperty("Tournaments")!.GetValue(data)!;
        var ids = Enumerable.Range(1, size).Select(i => $"player-{i}").ToArray();
        var standings = ids.Select((id, i) => new { AccountId = id, RoundNumber = 1, Rank = i + 1 }).ToArray();
        var rounds = new List<object>();
        var field = ids;
        var cut = Math.Min(8, size);
        while (field.Length >= 2)
        {
            var number = rounds.Count + 1;
            var matches = field.Chunk(2).Select((pair, i) => new { Table = i + 1, Status = "completed",
                PlayerAAccountId = pair[0], PlayerBAccountId = pair[1], Result = "player-a" }).ToArray();
            rounds.Add(new { Number = number, Stage = number == 1 ? "swiss" : "elimination",
                Status = "completed", StandingsCapturedAt = DateTimeOffset.UnixEpoch,
                Standings = number == 1 ? standings : [], Matches = matches });
            field = number == 1 ? ids.Take(cut).ToArray() : matches.Select(m => m.PlayerAAccountId).ToArray();
        }
        var json = JsonSerializer.Serialize(new { Format = "swiss-cut", CutSize = cut, Status = "completed",
            Code = "BTEST", MaxPlayers = size, Participants = ids.Select(id => new { AccountId = id }),
            FinalSwissStandings = standings, Rounds = rounds });
        rows.Add(JsonSerializer.Deserialize(json, rows.GetType().GenericTypeArguments[0]));
        L12PublicTournamentDetailView Read() => f.Store.PublicTournamentByCode("BTEST")!;
        var view = Read();
        Assert.Equal(size, view.Participants.Count);
        var baseline = view with { Participants = view.Participants.Select(p => p with { Finish = null }).ToArray() };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(view, Web).Length;
        var delta = bytes - JsonSerializer.SerializeToUtf8Bytes(baseline, Web).Length;
        Assert.InRange(delta, size * 20, size * 120);
        using var measurement = L12PlatformStore.BeginSyntheticStorageMeasurement();
        for (var i = 0; i < 8; i++) Read();
        const int n = 100;
        var started = Stopwatch.GetTimestamp();
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < n; i++) Read();
        var average = (GC.GetAllocatedBytesForCurrentThread() - allocated) / n;
        var us = Stopwatch.GetElapsedTime(started).TotalMicroseconds / n;
        var io = measurement.Complete();
        Assert.Equal(0, io.Connections + io.SelectStatements + io.SqlitePageWrites + io.InstrumentationErrors);
        output.WriteLine($"size={size} bytes={bytes} delta={delta} readUs={us:F2} alloc={average} selects=0 writes=0");
    }

    private sealed class Fixture : IDisposable
    {
        internal readonly string Root = Directory.CreateTempSubdirectory("finish-").FullName;
        internal readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        internal readonly L12PlatformStore Store;
        internal readonly L12AccountView Admin;
        internal readonly L12AccountView[] Players;
        internal readonly DateTimeOffset Start = DateTimeOffset.UtcNow.AddMinutes(20);
        internal string Database => Path.Combine(Root, "platform.db");

        internal Fixture(int count = 2)
        {
            Store = Open();
            var owner = Store.Register("FinishOwner", "password-123").Account!;
            Assert.True(Store.SetRole(owner.Id, "admin"));
            Admin = Store.Accounts().Single(a => a.Id == owner.Id);
            Players = Enumerable.Range(0, count).Select(i => Store.Register($"FinishUser{i}", "password-123").Account!).ToArray();
        }

        internal L12PlatformStore Open(string file = "platform.json")
            => new(Path.Combine(Root, file), Catalog.PresetDecks, officialCards: Catalog.Cards);

        internal L12TournamentCreatePayload Payload(string format, int capacity = 2, bool automatic = false)
            => new("星火邀请赛", format, "public", capacity, Start, "现行规则", "", "after", "none", "", 50, 5,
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

        public void Dispose()
        {
            Store.StorageFailureInjector = null;
            SqliteConnection.ClearAllPools();
            Directory.Delete(Root, true);
        }
    }
}
