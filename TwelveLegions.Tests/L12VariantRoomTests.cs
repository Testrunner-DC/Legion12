using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class L12VariantRoomTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static async Task<(L12RoomManager Manager, MatchRecorder Recorder)> NewManagerAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), "l12-variant-room", Guid.NewGuid().ToString("N"));
        var recorder = new MatchRecorder(Path.Combine(directory, "matches.db"));
        await recorder.InitializeAsync();
        var now = DateTimeOffset.UtcNow;
        var manager = new L12RoomManager(
            L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data")),
            recorder,
            utcNow: () => now);
        return (manager, recorder);
    }

    [Fact]
    public async Task DoubleDragonRoomStateMasksOtherDecksAndRejectsFifth()
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var names = new[] { "甲", "乙", "丙", "丁", "戊" };
        for (var i = 0; i < 5; i++) manager.Connect(ids[i], names[i]);

        var created = manager.CreateRoom(ids[0], new L12RoomOptions { VariantId = "doubleDragon" });
        var code = StateOf(created, ids[0]).GetProperty("roomCode").GetString()!;
        manager.JoinRoom(ids[1], code);
        manager.JoinRoom(ids[2], code);
        var joined = manager.JoinRoom(ids[3], code);
        Rejected(manager.JoinRoom(ids[4], code));

        var seen = new HashSet<string>();
        foreach (var message in joined)
        {
            var state = StateOf(message);
            Assert.Equal("roomState", state.GetProperty("type").GetString());
            Assert.Equal(code, state.GetProperty("roomCode").GetString());
            Assert.False(state.GetProperty("started").GetBoolean());
            var yourIndex = state.GetProperty("yourPlayerIndex").GetInt32();
            Assert.Equal(ids[yourIndex], message.SessionId);
            seen.Add(message.SessionId.ToString()!);

            var variant = state.GetProperty("variant");
            Assert.Equal("doubleDragon", variant.GetProperty("variantId").GetString());
            Assert.Equal(4, variant.GetProperty("capacity").GetInt32());
            Assert.True(variant.GetProperty("revision").GetInt64() >= 0);
            Assert.Equal(new[] { 0, 2, 1, 3 }, Seats(state));
            var sides = variant.GetProperty("sides").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            Assert.Equal(4, sides.Length);
            Assert.All(sides, side => Assert.InRange(side, 0, 1));

            var players = state.GetProperty("players").EnumerateArray().ToArray();
            Assert.Equal(4, players.Length);
            foreach (var player in players)
            {
                var index = player.GetProperty("playerIndex").GetInt32();
                Assert.Equal(names[index], player.GetProperty("name").GetString());
                Assert.False(player.GetProperty("ready").GetBoolean());
                Assert.True(player.GetProperty("connected").GetBoolean());
                Assert.True(player.TryGetProperty("customDeck", out _));
                Assert.True(player.TryGetProperty("deckName", out _));
            }
            AssertDeckMasking(state);
        }
        Assert.Equal(4, seen.Count);
    }

    [Fact]
    public async Task NonHostLeaveCompressesIndexesAndKeepsOriginalSeat()
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var host = Guid.NewGuid(); var guest = Guid.NewGuid(); var third = Guid.NewGuid(); var fourth = Guid.NewGuid();
        manager.Connect(host, "甲"); manager.Connect(guest, "乙");
        manager.Connect(third, "丙"); manager.Connect(fourth, "丁");
        var created = manager.CreateRoom(host, new L12RoomOptions { VariantId = "doubleDragon" });
        var code = StateOf(created, host).GetProperty("roomCode").GetString()!;
        manager.JoinRoom(guest, code); manager.JoinRoom(third, code); manager.JoinRoom(fourth, code);

        manager.LeaveRoom(guest);
        var rejoinedId = Guid.NewGuid();
        manager.Connect(rejoinedId, "戊");
        var rejoined = manager.JoinRoom(rejoinedId, code);
        var state = StateOf(rejoined, rejoinedId);

        var indexes = state.GetProperty("players").EnumerateArray()
            .Select(p => p.GetProperty("playerIndex").GetInt32()).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { 0, 1, 2, 3 }, indexes);
        Assert.Equal("甲", NameAtSeat(state, 0));
        Assert.Equal("丙", NameAtSeat(state, 1));
        Assert.Equal("戊", NameAtSeat(state, 2));
        Assert.Equal("丁", NameAtSeat(state, 3));
        Assert.Equal(new[] { 0, 1, 3, 2 }, Seats(state));
    }

    [Fact]
    public async Task MoveSeatRejectsStaleAndOccupiedSeatAndResetsReady()
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var host = Guid.NewGuid(); var guest = Guid.NewGuid();
        manager.Connect(host, "甲"); manager.Connect(guest, "乙");
        var created = manager.CreateRoom(host, new L12RoomOptions { VariantId = "doubleDragon" });
        var code = StateOf(created, host).GetProperty("roomCode").GetString()!;
        var joined = manager.JoinRoom(guest, code);
        var state = StateOf(joined, guest);
        var revision = Revision(state);
        Assert.Equal(new[] { 0, -1, 1, -1 }, Seats(state));
        await manager.SetReadyAsync(host, true);
        await manager.SetReadyAsync(guest, true);

        Rejected(manager.MoveSeat(guest, 1, revision - 1));
        manager.MoveSeat(guest, 1, revision);
        var moved = StateOf(await manager.RecoveryStateAsync(guest), guest);
        Assert.Equal(new[] { 0, 1, -1, -1 }, Seats(moved));
        var movedGuest = moved.GetProperty("players").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "乙");
        Assert.False(movedGuest.GetProperty("ready").GetBoolean());
        Rejected(manager.MoveSeat(host, 1, Revision(moved)));
        Rejected(manager.MoveSeat(guest, 2, Revision(moved) - 1));
    }

    [Fact]
    public async Task UpdateRoomOptionsRejectsShrinkAndNonHostThenAllowsThree()
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var host = Guid.NewGuid(); var second = Guid.NewGuid(); var third = Guid.NewGuid(); var fourth = Guid.NewGuid();
        manager.Connect(host, "甲"); manager.Connect(second, "乙");
        manager.Connect(third, "丙"); manager.Connect(fourth, "丁");
        var created = manager.CreateRoom(host, new L12RoomOptions { VariantId = "doubleDragon" });
        var code = StateOf(created, host).GetProperty("roomCode").GetString()!;
        manager.JoinRoom(second, code); manager.JoinRoom(third, code);
        var full = StateOf(manager.JoinRoom(fourth, code), host);
        var revision = Revision(full);

        Rejected(manager.UpdateRoomOptions(second, new L12RoomOptions { VariantId = "deity", SeatRevision = revision }));
        Rejected(manager.UpdateRoomOptions(host, new L12RoomOptions { VariantId = "deity", SeatRevision = revision }));

        var (threeManager, threeRecorder) = await NewManagerAsync();
        await using var threeCleanup = threeRecorder;
        var h = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        threeManager.Connect(h, "甲"); threeManager.Connect(b, "乙"); threeManager.Connect(c, "丙");
        var created3 = threeManager.CreateRoom(h, new L12RoomOptions { VariantId = "doubleDragon" });
        var code3 = StateOf(created3, h).GetProperty("roomCode").GetString()!;
        threeManager.JoinRoom(b, code3);
        var threeState = StateOf(threeManager.JoinRoom(c, code3), h);
        var threeRevision = Revision(threeState);

        Rejected(threeManager.UpdateRoomOptions(b, new L12RoomOptions { VariantId = "deity", SeatRevision = threeRevision }));
        threeManager.UpdateRoomOptions(h, new L12RoomOptions { VariantId = "deity", SeatRevision = threeRevision });
        var changed = StateOf(await threeManager.RecoveryStateAsync(h), h);
        var variant = changed.GetProperty("variant");
        Assert.Equal("deity", variant.GetProperty("variantId").GetString());
        Assert.Equal(3, variant.GetProperty("capacity").GetInt32());
        var seats = Seats(changed);
        Assert.Equal(3, seats.Length);
        Assert.Equal(new[] { 0, 1, 2 }, seats.OrderBy(x => x).ToArray());
        var sides = variant.GetProperty("sides").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        Assert.Equal(3, sides.Length);
        Assert.All(sides, side => Assert.InRange(side, 0, 1));
    }

    [Fact]
    public async Task ReconnectSameAccountKeepsOriginalSeatAndMasksOtherDecks()
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var accounts = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var names = new[] { "甲", "乙", "丙", "丁" };
        for (var i = 0; i < 4; i++) manager.Connect(ids[i], accounts[i].ToString("N"), names[i]);
        var created = manager.CreateRoom(ids[0], new L12RoomOptions { VariantId = "doubleDragon" });
        var code = StateOf(created, ids[0]).GetProperty("roomCode").GetString()!;
        manager.JoinRoom(ids[1], code); manager.JoinRoom(ids[2], code);
        var before = StateOf(manager.JoinRoom(ids[3], code), ids[3]);
        var expectedSeats = Seats(before);

        for (var i = 2; i < 4; i++)
        {
            var oldSeat = Array.IndexOf(expectedSeats, i);
            Assert.True(oldSeat >= 0);
            manager.Disconnect(ids[i]);
            var claim = await manager.ConnectAsync(Guid.NewGuid(), accounts[i].ToString("N"), names[i]);
            var recovered = StateOf(await manager.RecoveryStateAsync(claim.SessionId), claim.SessionId);
            Assert.Equal(i, recovered.GetProperty("yourPlayerIndex").GetInt32());
            var player = recovered.GetProperty("players").EnumerateArray()
                .Single(p => p.GetProperty("name").GetString() == names[i]);
            Assert.Equal(i, player.GetProperty("playerIndex").GetInt32());
            Assert.True(player.GetProperty("connected").GetBoolean());
            Assert.Equal(names[i], NameAtSeat(recovered, oldSeat));
            Assert.Equal(expectedSeats, Seats(recovered));
            AssertDeckMasking(recovered);
        }
    }

    [Fact]
    public async Task StandardRoomHasNoVariantAndRejectsThirdSeatOrInvalidVariant()
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var host = Guid.NewGuid(); var second = Guid.NewGuid(); var third = Guid.NewGuid(); var other = Guid.NewGuid();
        manager.Connect(host, "甲"); manager.Connect(second, "乙");
        manager.Connect(third, "丙"); manager.Connect(other, "丁");
        var created = manager.CreateRoom(host);
        var state = StateOf(created, host);
        Assert.False(state.TryGetProperty("variant", out var variant) &&
            variant.ValueKind is JsonValueKind.Object or JsonValueKind.Array);
        var code = state.GetProperty("roomCode").GetString()!;
        manager.JoinRoom(second, code);
        Rejected(manager.JoinRoom(third, code));
        Rejected(manager.CreateRoom(other, new L12RoomOptions { VariantId = "bogus" }));
    }

    private static L12CustomDeckSubmission Deck(L12Catalog catalog, bool unique)
    {
        var preset = catalog.PresetDecks[0];
        var replacements = new Queue<string>(catalog.Cards.Values
            .Where(c => c.CardType == "legion" && c.Faction == "universal"
                && c.Id.StartsWith("S02-") && !preset.CardIds.Contains(c.Id))
            .SelectMany(c => Enumerable.Repeat(c.Id, 3)));
        var deck = new L12CustomDeckSubmission
        {
            Name = unique ? "乙组" : "甲组", MasterId = preset.MasterId,
            CardIds = preset.CardIds.Select(id => unique && catalog.Cards[id].Faction == "universal"
                ? replacements.Dequeue() : id).ToList(),
            MoraleIds = [.. preset.MoraleIds], SpecialIds = [.. preset.SpecialIds]
        };
        Assert.True(L12DeckValidator.TryValidate(catalog, deck, out _, out var why), why);
        return deck;
    }

    [Theory]
    [InlineData("none")]
    [InlineData("random")]
    public async Task IncompatibleDisasterOptionsFailBeforeRoomCreation(string mode)
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var id = Guid.NewGuid();
        manager.Connect(id, "甲");
        Rejected(manager.CreateRoom(id, new L12RoomOptions { VariantId = "doubleDragon", DisasterMode = mode }));
        var state = StateOf(manager.CreateRoom(id, new L12RoomOptions { DisasterMode = mode }), id);
        Assert.Equal(mode, state.GetProperty("options").GetProperty("disasterMode").GetString());
    }

    [Fact]
    public async Task DoubleDragonReadyReordersPhysicalSeatsAndMasksAllOtherHands()
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var ids = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
        for (int i = 0; i < 4; i++) manager.Connect(ids[i], $"成员{i}");
        var code = StateOf(manager.CreateRoom(ids[0], new L12RoomOptions { VariantId = "doubleDragon" }), ids[0])
            .GetProperty("roomCode").GetString();
        foreach (var id in ids.Skip(1)) manager.JoinRoom(id, code);
        Assert.Contains(await manager.SetReadyAsync(ids[0], true), m =>
            StateOf(m).GetProperty("type").GetString() == "deckRejected"
            && StateOf(m).GetProperty("message").GetString()!.Contains("通用卡牌"));
        for (int i = 0; i < 4; i++) manager.SelectCustomDeck(ids[i], Deck(catalog, i >= 2));
        foreach (var id in ids.Take(3)) await manager.SetReadyAsync(id, true);
        var started = await manager.SetReadyAsync(ids[3], true);
        var frames = started.Where(m => StateOf(m).GetProperty("type").GetString() == "gameState").ToArray();
        Assert.Equal(4, frames.Length);
        foreach (var m in frames)
        {
            var state = StateOf(m).GetProperty("state");
            var seat = state.GetProperty("you").GetInt32();
            Assert.Equal(ids[new[] { 0, 2, 1, 3 }[seat]], m.SessionId);
            var players = state.GetProperty("players");
            Assert.Equal(4, players.GetArrayLength());
            for (int i = 0; i < 4; i++)
                Assert.Equal(i == seat, players[i].TryGetProperty("hand", out _));
        }
    }

    [Fact]
    public async Task DeityRoomSignalsStayPrivateAndSurrenderRequiresConsent()
    {
        var (manager, recorder) = await NewManagerAsync();
        await using var cleanup = recorder;
        var solo = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid();
        manager.Connect(solo, "单人"); manager.Connect(a, "甲"); manager.Connect(b, "乙");
        var created = manager.CreateRoom(solo, new L12RoomOptions { VariantId = "deity" });
        var code = StateOf(created, solo).GetProperty("roomCode").GetString();
        manager.JoinRoom(a, code);
        manager.JoinRoom(b, code);
        Assert.Contains(await manager.SetReadyAsync(a, true), m =>
            StateOf(m).GetProperty("type").GetString() == "deckRejected"
            && StateOf(m).GetProperty("message").GetString()!.Contains("通用卡牌"));
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
        manager.SelectCustomDeck(a, Deck(catalog, false));
        manager.SelectCustomDeck(b, Deck(catalog, true));
        await manager.SetReadyAsync(solo, true);
        await manager.SetReadyAsync(a, true);
        var started = await manager.SetReadyAsync(b, true);
        var teamFrames = started.Where(m => StateOf(m).GetProperty("type").GetString() == "teamState").ToArray();
        Assert.Equal(2, teamFrames.Length);
        Assert.DoesNotContain(teamFrames, m => m.SessionId == solo);
        var match = StateOf(teamFrames[0]).GetProperty("matchId").GetString()!;
        Rejected(await manager.TeamActionAsync(solo, match, "signal:wait", 0));
        Rejected(await manager.TeamActionAsync(a, "old", "offer", 0));
        var signal = await manager.TeamActionAsync(a, match, "signal:defend", 0);
        Assert.Equal(2, signal.Count);
        Assert.All(signal, m => Assert.NotEqual(solo, m.SessionId));
        Assert.Equal("signal:defend", StateOf(signal[0]).GetProperty("state").GetProperty("notice").GetProperty("code").GetString());
        var proposal = await manager.TeamActionAsync(a, match, "offer", 0);
        Assert.Equal(2, proposal.Count);
        Assert.Equal(1, StateOf(proposal[0]).GetProperty("state").GetProperty("offerBy").GetInt32());
        Rejected(await manager.TeamActionAsync(a, match, "accept", 1));
        var refused = await manager.TeamActionAsync(b, match, "decline", 1);
        Assert.Equal(2, refused.Count);
        Assert.Equal(JsonValueKind.Null, StateOf(refused[0]).GetProperty("state").GetProperty("offerBy").ValueKind);
        Rejected(await manager.TeamActionAsync(b, match, "accept", 1));
        var denied = await manager.HandleActionAsync(a, JsonSerializer.SerializeToElement(new { type = "surrender" }));
        Assert.Contains(denied, m => StateOf(m).GetProperty("type").GetString() == "actionRejected");
        await manager.TeamActionAsync(b, match, "offer", 2);
        var accepted = await manager.TeamActionAsync(a, match, "accept", 3);
        var ended = accepted.Where(m => StateOf(m).GetProperty("type").GetString() == "gameState").ToArray();
        Assert.Equal(3, ended.Length);
        Assert.All(ended, m => Assert.Equal(0, StateOf(m).GetProperty("state").GetProperty("winner").GetInt32()));
    }

    private static void Rejected(IReadOnlyList<OutgoingMessage> messages)
        => Assert.Contains(messages, m => StateOf(m).GetProperty("type").GetString() == "error");

    private static JsonElement StateOf(OutgoingMessage message)
        => JsonSerializer.SerializeToElement(message.Payload, Web);

    private static JsonElement StateOf(IEnumerable<OutgoingMessage> messages, Guid sessionId)
        => StateOf(Assert.Single(messages, m => m.SessionId == sessionId
            && StateOf(m).GetProperty("type").GetString() == "roomState"));

    private static long Revision(JsonElement state) =>
        state.GetProperty("variant").GetProperty("revision").GetInt64();

    private static int[] Seats(JsonElement state) =>
        state.GetProperty("variant").GetProperty("seats").EnumerateArray()
            .Select(x => x.GetInt32()).ToArray();

    private static string NameAtSeat(JsonElement state, int seat)
    {
        var index = state.GetProperty("variant").GetProperty("seats")[seat].GetInt32();
        foreach (var player in state.GetProperty("players").EnumerateArray())
        {
            if (player.GetProperty("playerIndex").GetInt32() == index)
                return player.GetProperty("name").GetString()!;
        }
        throw new InvalidOperationException($"No player at seat {seat}");
    }

    private static void AssertDeckMasking(JsonElement state)
    {
        var yourIndex = state.GetProperty("yourPlayerIndex").GetInt32();
        foreach (var player in state.GetProperty("players").EnumerateArray())
        {
            var index = player.GetProperty("playerIndex").GetInt32();
            var deckIndex = player.GetProperty("deckIndex").GetInt32();
            if (index == yourIndex) Assert.True(deckIndex >= 0);
            else Assert.Equal(-1, deckIndex);
        }
    }
}
