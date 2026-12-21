using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PresenceSnapshotDeltaTests
{
    private static readonly JsonSerializerOptions WireJson = new(JsonSerializerDefaults.Web);
    private readonly ITestOutputHelper _output;

    public PresenceSnapshotDeltaTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData("\"1\"")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("1.5")]
    [InlineData("9223372036854775808")]
    [InlineData("[]")]
    public void MalformedRevisionFallsBackWithoutThrowingOrPoisoningGoodBaseline(string revision)
    {
        var malformed = Encoding.UTF8.GetBytes("{\"type\":\"presenceSnapshot\",\"resource\":\"presence\","
            + "\"epoch\":\"epoch-a\",\"revision\":" + revision + ",\"items\":[]}");
        var codec = new L12PresenceSnapshotWireCodec();
        codec.SetDeltaEnabled(true);
        codec.Prepare(Queue(malformed)).Commit();
        var good = codec.Prepare(Queue(Snapshot(2, Entries(12))));
        Assert.False(good.IsDelta);
        good.Commit();

        var invalidCurrent = codec.Prepare(Queue(malformed));
        Assert.False(invalidCurrent.IsDelta);
        Assert.Same(malformed, invalidCurrent.Payload);
        invalidCurrent.Commit();
        var changed = Entries(12);
        changed[0]["activity"] = "room";
        var next = codec.Prepare(Queue(Snapshot(3, changed)));
        Assert.True(next.IsDelta);
        Assert.Equal(2, Root(next)["baseRevision"]!.GetValue<long>());
    }

    [Fact]
    public void SeventyEntryPayloadMeasurementsPreserveExactProjectedSnapshot()
    {
        foreach (var scenario in new[] { "revision-only", "one-change", "add-remove-reorder", "all-change" })
        {
            var codec = new L12PresenceSnapshotWireCodec();
            codec.SetDeltaEnabled(true);
            var beforeEntries = Entries(70, "recipient-only");
            var before = Snapshot(10, beforeEntries);
            codec.Prepare(Queue(before)).Commit();
            var afterEntries = Entries(70, "recipient-only");
            if (scenario == "one-change") afterEntries[17]["activity"] = "room";
            if (scenario == "add-remove-reorder")
            {
                afterEntries.RemoveAt(11);
                var added = (JsonObject)beforeEntries[11].DeepClone();
                added["accountId"] = "new-account";
                afterEntries.Insert(3, added);
                (afterEntries[20], afterEntries[21]) = (afterEntries[21], afterEntries[20]);
            }
            if (scenario == "all-change")
                foreach (var item in afterEntries) item["activity"] = "playing";
            var after = Snapshot(11, afterEntries);
            var prepared = codec.Prepare(Queue(after));
            JsonNode reconstructed;
            if (prepared.IsDelta)
            {
                var delta = Root(prepared);
                var items = JsonNode.Parse(before)!["items"]!.AsArray()
                    .ToDictionary(item => item!["accountId"]!.GetValue<string>(), item => item!.DeepClone());
                foreach (var removed in delta["removedAccountIds"]!.AsArray())
                    Assert.True(items.Remove(removed!.GetValue<string>()));
                foreach (var upsert in delta["upserts"]!.AsArray())
                    items[upsert!["accountId"]!.GetValue<string>()] = upsert.DeepClone();
                reconstructed = new JsonObject
                {
                    ["type"] = "presenceSnapshot", ["resource"] = "presence",
                    ["epoch"] = delta["epoch"]!.DeepClone(), ["revision"] = delta["revision"]!.DeepClone(),
                    ["items"] = new JsonArray(delta["order"]!.AsArray()
                        .Select(id => items[id!.GetValue<string>()]).ToArray()),
                };
            }
            else reconstructed = JsonNode.Parse(prepared.Payload)!;
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(after), reconstructed));
            Assert.Equal(scenario != "all-change", prepared.IsDelta);
            Assert.DoesNotContain("other-recipient", Encoding.UTF8.GetString(prepared.Payload));
            _output.WriteLine("presence-bytes scenario={0} entries=70 full={1} wire={2} delta={3}",
                scenario, after.Length, prepared.Payload.Length, prepared.IsDelta);
        }
    }

    [Fact]
    public void NegotiatedConnectionUsesOrderedEntryDeltaAfterSuccessfulFull()
    {
        var codec = new L12PresenceSnapshotWireCodec();
        codec.SetDeltaEnabled(true);
        var before = Snapshot(7, Entries(12));
        var initial = codec.Prepare(Queue(before));
        Assert.False(initial.IsDelta);
        initial.Commit();

        var entries = Entries(12);
        entries[5]["activity"] = "room";
        (entries[2], entries[3]) = (entries[3], entries[2]);
        var current = Snapshot(11, entries);
        var wire = codec.Prepare(Queue(current));

        Assert.True(wire.IsDelta);
        var delta = JsonNode.Parse(wire.Payload)!.AsObject();
        Assert.Equal("presenceDelta", delta["type"]!.GetValue<string>());
        Assert.Equal(7, delta["baseRevision"]!.GetValue<long>());
        Assert.Equal(11, delta["revision"]!.GetValue<long>());
        Assert.Empty(delta["removedAccountIds"]!.AsArray());
        Assert.Single(delta["upserts"]!.AsArray());
        Assert.Equal(entries.Select(item => item["accountId"]!.GetValue<string>()),
            delta["order"]!.AsArray().Select(item => item!.GetValue<string>()));
        Assert.True(wire.Payload.Length < current.Length);
    }

    [Fact]
    public void FailedSendDoesNotAdvanceBaselineAndForcedFullDoes()
    {
        var codec = new L12PresenceSnapshotWireCodec();
        codec.SetDeltaEnabled(true);
        var initial = codec.Prepare(Queue(Snapshot(1, Entries(12))));
        initial.Commit();

        var revision2 = Entries(12);
        revision2[0]["activity"] = "matching";
        var failed = codec.Prepare(Queue(Snapshot(2, revision2)));
        Assert.True(failed.IsDelta);
        Assert.Equal(1, Root(failed)["baseRevision"]!.GetValue<long>());

        var revision3 = Entries(12);
        revision3[1]["activity"] = "room";
        var retry = codec.Prepare(Queue(Snapshot(3, revision3)));
        Assert.True(retry.IsDelta);
        Assert.Equal(1, Root(retry)["baseRevision"]!.GetValue<long>());

        var forced = codec.Prepare(Queue(Snapshot(4, revision3), forceFull: true));
        Assert.False(forced.IsDelta);
        forced.Commit();
        revision3[2]["activity"] = "playing";
        var afterForced = codec.Prepare(Queue(Snapshot(5, revision3)));
        Assert.True(afterForced.IsDelta);
        Assert.Equal(4, Root(afterForced)["baseRevision"]!.GetValue<long>());
    }

    [Fact]
    public void LegacyColdMalformedAndLargerDeltaAllFallBackToFull()
    {
        var legacy = new L12PresenceSnapshotWireCodec();
        Assert.False(legacy.Prepare(Queue(Snapshot(1, Entries(2)))).IsDelta);

        var cold = new L12PresenceSnapshotWireCodec();
        cold.SetDeltaEnabled(true);
        Assert.False(cold.Prepare(Queue(Snapshot(1, Entries(2)))).IsDelta);

        var malformed = new L12PresenceSnapshotWireCodec();
        malformed.SetDeltaEnabled(true);
        var bad = malformed.Prepare(new L12QueuedPayload(
            JsonSerializer.SerializeToUtf8Bytes(new { type = "presenceSnapshot", resource = "presence",
                epoch = "epoch-a", revision = 1, items = new[] { new { username = "missing-id" } } }),
            false, false, true));
        bad.Commit();
        Assert.False(malformed.Prepare(Queue(Snapshot(2, Entries(2)))).IsDelta);

        var small = new L12PresenceSnapshotWireCodec();
        small.SetDeltaEnabled(true);
        var first = small.Prepare(Queue(Snapshot(1, Entries(1))));
        first.Commit();
        var changed = Entries(1);
        changed[0]["activity"] = "playing";
        Assert.False(small.Prepare(Queue(Snapshot(2, changed))).IsDelta);
    }

    [Fact]
    public void PersonalizedBaselinesNeverCrossConnections()
    {
        var first = new L12PresenceSnapshotWireCodec();
        var second = new L12PresenceSnapshotWireCodec();
        first.SetDeltaEnabled(true);
        second.SetDeltaEnabled(true);
        var firstItems = Entries(12, "first-only");
        var secondItems = Entries(12, "second-only");
        first.Prepare(Queue(Snapshot(1, firstItems))).Commit();
        second.Prepare(Queue(Snapshot(1, secondItems))).Commit();
        firstItems[0]["activity"] = "room";
        secondItems[0]["activity"] = "matching";

        var firstWire = first.Prepare(Queue(Snapshot(2, firstItems)));
        var secondWire = second.Prepare(Queue(Snapshot(2, secondItems)));
        Assert.True(firstWire.IsDelta);
        Assert.True(secondWire.IsDelta);
        Assert.Contains("first-only", System.Text.Encoding.UTF8.GetString(firstWire.Payload));
        Assert.DoesNotContain("second-only", System.Text.Encoding.UTF8.GetString(firstWire.Payload));
        Assert.Contains("second-only", System.Text.Encoding.UTF8.GetString(secondWire.Payload));
        Assert.DoesNotContain("first-only", System.Text.Encoding.UTF8.GetString(secondWire.Payload));
    }

    [Fact]
    public void EpochOrNonIncreasingRevisionForcesFullAndReestablishesBaseline()
    {
        var codec = new L12PresenceSnapshotWireCodec();
        codec.SetDeltaEnabled(true);
        var first = codec.Prepare(Queue(Snapshot(8, Entries(12))));
        first.Commit();
        Assert.False(codec.Prepare(Queue(Snapshot(8, Entries(12)))).IsDelta);
        var restarted = codec.Prepare(Queue(Snapshot(1, Entries(12), "epoch-b")));
        Assert.False(restarted.IsDelta);
        restarted.Commit();
        var changed = Entries(12);
        changed[4]["activity"] = "room";
        var afterRestart = codec.Prepare(Queue(Snapshot(2, changed, "epoch-b")));
        Assert.True(afterRestart.IsDelta);
        Assert.Equal(1, Root(afterRestart)["baseRevision"]!.GetValue<long>());
    }

    [Fact]
    public void RepeatedSuccessfulHelloConfigurationClearsAnEqualCapabilityBaseline()
    {
        var codec = new L12PresenceSnapshotWireCodec();
        codec.SetDeltaEnabled(true);
        var initial = codec.Prepare(Queue(Snapshot(1, Entries(12))));
        initial.Commit();
        var changed = Entries(12);
        changed[0]["activity"] = "room";
        Assert.True(codec.Prepare(Queue(Snapshot(2, changed))).IsDelta);
        codec.SetDeltaEnabled(true);
        Assert.False(codec.Prepare(Queue(Snapshot(2, changed))).IsDelta);

        var stale = codec.Prepare(Queue(Snapshot(3, changed)));
        codec.SetDeltaEnabled(true);
        stale.Commit();
        Assert.False(codec.Prepare(Queue(Snapshot(4, changed))).IsDelta);
    }

    [Fact]
    public async Task RealSendFaultAndQueueRejectionNeverPublishAPresenceBaseline()
    {
        var failedCodec = new L12PresenceSnapshotWireCodec();
        failedCodec.SetDeltaEnabled(true);
        var sendAttempted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (var failing = new L12OutboundConnection((payload, _) =>
        {
            var prepared = failedCodec.Prepare(Assert.IsType<L12QueuedPayload>(payload));
            sendAttempted.TrySetResult();
            throw new IOException($"synthetic send failure before commit: {prepared.Payload.Length}");
        }))
        {
            Assert.True(failing.TryEnqueue(Queue(Snapshot(1, Entries(12)))));
            await sendAttempted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        }
        Assert.False(failedCodec.Prepare(Queue(Snapshot(2, Entries(12)))).IsDelta);

        var queueCodec = new L12PresenceSnapshotWireCodec();
        queueCodec.SetDeltaEnabled(true);
        var initial = queueCodec.Prepare(Queue(Snapshot(1, Entries(12))));
        initial.Commit();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var preparedCount = 0;
        await using var blocked = new L12OutboundConnection(async (payload, _) =>
        {
            if (payload is L12QueuedPayload queued)
            {
                Interlocked.Increment(ref preparedCount);
                queueCodec.Prepare(queued).Commit();
            }
            started.TrySetResult();
            await release.Task;
        });
        Assert.True(blocked.TryEnqueue(new object()));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
        for (var index = 0; index < L12OutboundConnection.MaximumQueuedMessages; index++)
            Assert.True(blocked.TryEnqueue(new object()));
        var rejectedEntries = Entries(12);
        rejectedEntries[0]["activity"] = "room";
        Assert.False(blocked.TryEnqueue(Queue(Snapshot(2, rejectedEntries))));
        Assert.Equal(0, Volatile.Read(ref preparedCount));
        release.TrySetResult();
        await blocked.CompleteAsync();
        var next = queueCodec.Prepare(Queue(Snapshot(3, rejectedEntries)));
        Assert.True(next.IsDelta);
        Assert.Equal(1, Root(next)["baseRevision"]!.GetValue<long>());
    }

    [Fact]
    public async Task HelloAdvertisesSameCapturedPresenceRevisionAsInitialSnapshot()
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-presence-hello-race-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var previousHost = Environment.GetEnvironmentVariable("L12_LISTEN_HOST");
        L12WebSocketServer? server = null;
        MatchRecorder? recorder = null;
        ClientWebSocket? socket = null;
        using var releaseHello = new ManualResetEventSlim();
        try
        {
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            recorder = new MatchRecorder(Path.Combine(root, "matches.db"));
            await recorder.InitializeAsync();
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks);
            var account = store.Register("presence99", "password-123");
            Assert.True(account.Success);
            server = new L12WebSocketServer(new L12RoomManager(catalog, recorder, store), recorder, store, catalog);
            var capturedRevision = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
            server.PresenceHelloRevisionCapturedForTests = revision =>
            {
                capturedRevision.TrySetResult(revision);
                if (!releaseHello.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("Test did not release the captured presence hello revision.");
            };
            await server.StartAsync(0);
            var uri = new UriBuilder(Assert.Single(server.Addresses)) { Scheme = "ws", Path = "/ws" }.Uri;

            socket = new ClientWebSocket();
            await socket.ConnectAsync(uri, CancellationToken.None);
            await SendAsync(socket, new
            {
                type = "hello",
                authToken = account.Token!,
                capabilities = new { requestIds = true, deltaGameState = true, presenceDeltaV1 = true },
            });
            var captured = await capturedRevision.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var revisionField = typeof(L12WebSocketServer).GetField(
                "_presenceResourceRevision", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(revisionField);
            Assert.Equal(captured, Assert.IsType<long>(revisionField.GetValue(server)));
            revisionField.SetValue(server, captured + 1);
            Assert.Equal(captured + 1, Assert.IsType<long>(revisionField.GetValue(server)));
            releaseHello.Set();
            server.PresenceHelloRevisionCapturedForTests = null;

            await ReceiveTypeAsync(socket, "session");
            var versions = await ReceiveTypeAsync(socket, "resourceVersions");
            var initialPresence = await ReceivePresenceAsync(socket,
                message => message["type"]?.GetValue<string>() == "presenceSnapshot");
            var advertisedRevision = versions["revisions"]!["presence"]!.GetValue<long>();
            var initialRevision = initialPresence["revision"]!.GetValue<long>();
            Assert.Equal(captured, initialRevision);
            Assert.Equal(captured, advertisedRevision);

            var currentRevision = Assert.IsType<long>(revisionField.GetValue(server));
            await SendAsync(socket, new { type = "syncPresence" });
            var forcedFull = await ReceivePresenceAsync(socket,
                message => message["type"]?.GetValue<string>() == "presenceSnapshot");
            Assert.Equal(currentRevision, forcedFull["revision"]!.GetValue<long>());
        }
        finally
        {
            releaseHello.Set();
            if (server is not null) server.PresenceHelloRevisionCapturedForTests = null;
            socket?.Abort();
            if (server is not null)
            {
                await server.StopAsync();
                await server.DisposeAsync();
            }
            if (recorder is not null) await recorder.DisposeAsync();
            SqliteConnection.ClearAllPools();
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", previousHost);
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task PresenceOnlyExposesSelfAndConfirmedFriendsAcrossHttpHelloAndSync()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var viewer = store.Register("watchme", "password-123");
        var friend = store.Register("playwith", "password-123");
        var stranger = store.Register("stranger", "password-123");
        var pending = store.Register("requested", "password-123");
        var blocked = store.Register("blocked", "password-123");
        var me = viewer.Account!.Id;
        var peer = friend.Account!.Id;
        Assert.True(store.SendFriendRequest(me, peer).Success);
        Assert.True(store.ResolveFriendRequest(peer, me, true).Success);
        Assert.True(store.SendFriendRequest(me, pending.Account!.Id).Success);
        Assert.True(store.BlockAccount(me, blocked.Account!.Id).Success);
        await using var recorder = new MatchRecorder(Path.Combine(Path.GetDirectoryName(f.Path)!, "social.db"));
        await recorder.InitializeAsync();
        var rooms = new L12RoomManager(f.Catalog, recorder, store);
        await using var server = new L12WebSocketServer(rooms, recorder, store, f.Catalog);
        await server.StartAsync(0);
        var endpoint = new Uri(Assert.Single(server.Addresses));
        var uri = new UriBuilder(endpoint) { Scheme = "ws", Path = "/ws" }.Uri;
        var sockets = new List<ClientWebSocket>();
        try
        {
            foreach (var other in new[] { friend, stranger, pending, blocked })
                sockets.Add((await ConnectAsync(uri, other.Token!, presenceDelta: false)).Socket);
            var self = await ConnectAsync(uri, viewer.Token!, presenceDelta: true);
            sockets.Add(self.Socket);
            void Verify(JsonArray items, bool accepted)
            {
                Assert.Equal(accepted ? 2 : 1, items.Count);
                var own = Assert.Single(items.Where(row => row!["accountId"]!.GetValue<string>() == me))!;
                Assert.Equal(5, own["onlineCount"]!.GetValue<int>());
                if (!accepted) return;
                var visible = Assert.Single(items.Where(row => row!["accountId"]!.GetValue<string>() == peer))!;
                Assert.Equal("accepted", visible["friendStatus"]!.GetValue<string>());
                Assert.True(visible["canInvite"]!.GetValue<bool>());
            }
            Assert.Equal(5, rooms.OnlineAccountIds().Count);
            Assert.Equal(rooms.RuntimeStats().OnlineAccountCount, rooms.OnlineAccountIds().Count);
            Verify(self.InitialPresence["items"]!.AsArray(), true);
            using var http = new HttpClient { BaseAddress = endpoint };
            using (var denied = await http.GetAsync("api/presence"))
                Assert.Equal(System.Net.HttpStatusCode.Unauthorized, denied.StatusCode);
            http.DefaultRequestHeaders.Authorization = new("Bearer", viewer.Token);
            async Task<JsonArray> ReadHttp() => JsonNode.Parse(await http.GetStringAsync("api/presence"))!.AsArray();
            Verify(await ReadHttp(), true);
            // Name lookup is for adding a friend, never for discovering presence.
            var results = JsonNode.Parse(await http.GetStringAsync("api/players?search=stranger"))!.AsArray();
            var found = Assert.Single(results)!.AsObject();
            Assert.Equal(stranger.Account!.Id, found["accountId"]!.GetValue<string>());
            Assert.False(found.ContainsKey("online"));
            Assert.False(found.ContainsKey("activity"));
            Assert.False(found.ContainsKey("roomCode"));
            Assert.True(store.RemoveFriend(me, peer));
            Verify(await ReadHttp(), false);
            await SendAsync(self.Socket, new { type = "syncPresence" });
            var sync = await ReceivePresenceAsync(self.Socket, message =>
                message["type"]?.GetValue<string>() == "presenceSnapshot" && message["items"]!.AsArray().Count == 1);
            Verify(sync["items"]!.AsArray(), false);
        }
        finally
        {
            foreach (var socket in sockets) socket.Dispose();
            await server.StopAsync();
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task LoopbackNegotiationLegacySyncAndReconnectKeepFullFallbacks(bool reuseOrder, bool delayLastHello)
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-presence-delta-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var previousHost = Environment.GetEnvironmentVariable("L12_LISTEN_HOST");
        L12WebSocketServer? server = null;
        MatchRecorder? recorder = null;
        var sockets = new List<ClientWebSocket>();
        var capturePending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCapture = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            recorder = new MatchRecorder(Path.Combine(root, "matches.db"));
            await recorder.InitializeAsync();
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks);
            var accounts = Enumerable.Range(0, 9)
                .Select(index => store.Register($"presence{index:D2}", "password-123"))
                .ToArray();
            Assert.All(accounts, account => Assert.True(account.Success));
            // Both receiving accounts must be friends of every entry in this delta/legacy fixture.
            for (int viewer = 0; viewer < 2; viewer++)
                for (int index = viewer + 1; index < accounts.Length; index++)
                {
                    var from = accounts[viewer].Account!.Id;
                    var to = accounts[index].Account!.Id;
                    Assert.True(store.SendFriendRequest(from, to).Success);
                    Assert.True(store.ResolveFriendRequest(to, from, true).Success);
                }
            server = new L12WebSocketServer(new L12RoomManager(catalog, recorder, store), recorder, store, catalog);
            // Drive the real activity lane within the loopback test deadline.
            // The scheduler test below the transport layer verifies the full production windows.
            server.PresenceDelayForTests = (duration, token) =>
                Task.Delay(duration < TimeSpan.FromSeconds(10) ? TimeSpan.FromMilliseconds(25) : duration, token);
            if (delayLastHello)
            {
                // Keep the last hello invalidation outstanding until both full
                // syncs have arrived and a real room exists. A following refresh
                // may have no targets, so this first capture must be newer.
                server.BeforePresenceCaptureForTests = (sequence, cancellation) =>
                {
                    if (sequence != accounts.Length) return Task.CompletedTask;
                    capturePending.TrySetResult();
                    return releaseCapture.Task.WaitAsync(cancellation);
                };
            }
            await server.StartAsync(0);
            var uri = new UriBuilder(Assert.Single(server.Addresses)) { Scheme = "ws", Path = "/ws" }.Uri;

            var negotiated = await ConnectAsync(uri, accounts[0].Token!, presenceDelta: true, reuseOrder: reuseOrder);
            sockets.Add(negotiated.Socket);
            Assert.True(negotiated.Session["capabilities"]!["presenceDeltaV1"]!.GetValue<bool>());
            Assert.Equal(reuseOrder, negotiated.Session["capabilities"]!["presenceOrderReuseV1"]!.GetValue<bool>());
            Assert.Equal("presenceSnapshot", negotiated.InitialPresence["type"]!.GetValue<string>());
            var legacy = await ConnectAsync(uri, accounts[1].Token!, presenceDelta: false);
            sockets.Add(legacy.Socket);
            Assert.False(legacy.Session["capabilities"]!["presenceDeltaV1"]!.GetValue<bool>());
            for (var index = 2; index < accounts.Length; index++)
            {
                var peer = await ConnectAsync(uri, accounts[index].Token!, presenceDelta: false);
                sockets.Add(peer.Socket);
            }

            if (delayLastHello) await capturePending.Task.WaitAsync(TimeSpan.FromSeconds(8));
            await SendAsync(negotiated.Socket, new { type = "syncPresence" });
            var negotiatedFull = await ReceivePresenceAsync(negotiated.Socket,
                message => message["type"]?.GetValue<string>() == "presenceSnapshot"
                    && message["items"]!.AsArray().Count == accounts.Length);
            var fullRevision = negotiatedFull["revision"]!.GetValue<long>();
            await SendAsync(legacy.Socket, new { type = "syncPresence" });
            var legacyFull = await ReceivePresenceAsync(legacy.Socket,
                message => message["type"]?.GetValue<string>() == "presenceSnapshot"
                    && message["items"]!.AsArray().Count == accounts.Length);

            await SendAsync(sockets[2], new { type = "createRoom" });
            if (delayLastHello)
            {
                await ReceiveTypeAsync(sockets[2], "roomState");
                releaseCapture.TrySetResult();
            }
            var expectedBaseRevision = fullRevision;
            var roomAccountId = accounts[2].Account!.Id;
            var receivedItems = negotiatedFull["items"]!.AsArray().ToDictionary(
                item => item!["accountId"]!.GetValue<string>(), item => item!.DeepClone());
            var receivedOrder = negotiatedFull["items"]!.AsArray().Select(item => item!["accountId"]!.GetValue<string>()).ToArray();
            JsonArray? ApplyDelta(JsonObject message)
                {
                    var revision = message["revision"]!.GetValue<long>();
                    if (revision <= expectedBaseRevision) return null;
                    Assert.Equal("presenceDelta", message["type"]!.GetValue<string>());
                    Assert.Equal(expectedBaseRevision, message["baseRevision"]!.GetValue<long>());
                    Assert.Equal(negotiatedFull["epoch"]!.GetValue<string>(), message["epoch"]!.GetValue<string>());
                    expectedBaseRevision = revision;
                    foreach (var removed in message["removedAccountIds"]!.AsArray())
                        Assert.True(receivedItems.Remove(removed!.GetValue<string>()));
                    foreach (var item in message["upserts"]!.AsArray())
                        receivedItems[item!["accountId"]!.GetValue<string>()] = item.DeepClone();
                    string[] order;
                    if (message["orderFromBaseline"]?.GetValue<bool>() == true)
                    {
                        Assert.True(reuseOrder); Assert.False(message.ContainsKey("order"));
                        order = receivedOrder.Where(receivedItems.ContainsKey).ToArray();
                    }
                    else order = message["order"]!.AsArray().Select(id => id!.GetValue<string>()).ToArray();
                    Assert.Equal(receivedItems.Count, order.Length);
                    Assert.Equal(order.Length, order.Distinct(StringComparer.Ordinal).Count());
                    var rebuilt = new JsonArray(order.Select(id => receivedItems[id].DeepClone()).ToArray());
                    receivedOrder = order;
                    return rebuilt;
                }
            var delta = await ReceivePresenceAsync(negotiated.Socket,
                message =>
                {
                    var rebuilt = ApplyDelta(message);
                    // A valid revision-only notification can precede the room update.
                    // Consume and check its baseline; wait for the actual target change
                    // under the receiver's original single eight-second deadline.
                    return rebuilt is not null && rebuilt.Any(item =>
                        item!["accountId"]!.GetValue<string>() == roomAccountId
                        && item["activity"]!.GetValue<string>() == "inRoom");
                });
            Assert.Equal("presenceDelta", delta["type"]!.GetValue<string>());
            Assert.NotEmpty(delta["upserts"]!.AsArray());
            Assert.Equal(reuseOrder, delta["orderFromBaseline"]?.GetValue<bool>() == true);
            Assert.Equal(!reuseOrder, delta.ContainsKey("order"));
            var legacyRefresh = await ReceivePresenceAsync(legacy.Socket,
                message => message["type"]?.GetValue<string>() == "presenceSnapshot"
                    && message["revision"]!.GetValue<long>() > legacyFull["revision"]!.GetValue<long>()
                    && message["items"]!.AsArray().Any(item =>
                        item!["accountId"]!.GetValue<string>() == roomAccountId
                        && item["activity"]!.GetValue<string>() == "inRoom"));
            Assert.Equal("presenceSnapshot", legacyRefresh["type"]!.GetValue<string>());

            // Disconnecting a real room participant must remove their identity,
            // not retransmit every survivor's order or lose the committed baseline.
            sockets[2].Abort();
            var removal = await ReceivePresenceAsync(negotiated.Socket, message =>
            {
                var rebuilt = ApplyDelta(message);
                return rebuilt is not null && !receivedItems.ContainsKey(roomAccountId);
            });
            Assert.Contains(removal["removedAccountIds"]!.AsArray(), id => id!.GetValue<string>() == roomAccountId);
            Assert.Equal(accounts.Length - 1, receivedItems.Count);
            Assert.Equal(reuseOrder, removal["orderFromBaseline"]?.GetValue<bool>() == true);
            Assert.Equal(!reuseOrder, removal.ContainsKey("order"));
            await ReceivePresenceAsync(legacy.Socket, message =>
                message["type"]?.GetValue<string>() == "presenceSnapshot"
                    && message["items"]!.AsArray().Count == accounts.Length - 1
                    && message["items"]!.AsArray().All(item => item!["accountId"]!.GetValue<string>() != roomAccountId));

            await SendAsync(negotiated.Socket, new { type = "syncPresence" });
            Assert.Equal("presenceSnapshot", (await ReceivePresenceAsync(negotiated.Socket,
                message => message["type"]?.GetValue<string>() == "presenceSnapshot"))["type"]!.GetValue<string>());

            negotiated.Socket.Abort();
            var reconnected = await ConnectAsync(uri, accounts[0].Token!, presenceDelta: true, reuseOrder: reuseOrder);
            sockets.Add(reconnected.Socket);
            Assert.Equal("presenceSnapshot", reconnected.InitialPresence["type"]!.GetValue<string>());
        }
        finally
        {
            releaseCapture.TrySetResult();
            foreach (var socket in sockets) socket.Abort();
            if (server is not null)
            {
                await server.StopAsync();
                await server.DisposeAsync();
            }
            if (recorder is not null) await recorder.DisposeAsync();
            SqliteConnection.ClearAllPools();
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", previousHost);
            Directory.Delete(root, true);
        }
    }

    private static L12QueuedPayload Queue(byte[] payload, bool forceFull = false)
        => new(payload, false, false, true, forceFull);

    private static JsonObject Root(L12PreparedWirePayload payload)
        => JsonNode.Parse(payload.Payload)!.AsObject();

    private static byte[] Snapshot(long revision, IReadOnlyList<JsonObject> entries, string epoch = "epoch-a")
        => JsonSerializer.SerializeToUtf8Bytes(new JsonObject
        {
            ["type"] = "presenceSnapshot",
            ["resource"] = "presence",
            ["epoch"] = epoch,
            ["revision"] = revision,
            ["items"] = new JsonArray(entries.Select(entry => entry.DeepClone()).ToArray()),
        });

    private static List<JsonObject> Entries(int count, string marker = "shared")
        => Enumerable.Range(0, count).Select(index => new JsonObject
        {
            ["accountId"] = $"account-{index:D2}",
            ["username"] = $"player-{index:D2}",
            ["online"] = true,
            ["activity"] = "idle",
            ["roomCode"] = null,
            ["canInvite"] = true,
            ["canSpectate"] = false,
            ["actionReason"] = new string('x', 80),
            ["friendStatus"] = marker,
            ["friendDirection"] = "none",
        }).ToList();

    private static async Task<(ClientWebSocket Socket, JsonObject Session, JsonObject InitialPresence)> ConnectAsync(
        Uri uri, string token, bool presenceDelta, bool reuseOrder = false)
    {
        var socket = new ClientWebSocket();
        await socket.ConnectAsync(uri, CancellationToken.None);
        await SendAsync(socket, new
        {
            type = "hello",
            authToken = token,
            capabilities = new { requestIds = true, deltaGameState = true, presenceDeltaV1 = presenceDelta, presenceOrderReuseV1 = reuseOrder },
        });
        var session = await ReceiveTypeAsync(socket, "session");
        var presence = await ReceivePresenceAsync(socket);
        return (socket, session, presence);
    }

    private static async Task SendAsync(ClientWebSocket socket, object payload)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, WireJson);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private static async Task<JsonObject> ReceiveTypeAsync(ClientWebSocket socket, string type)
        => await ReceiveAsync(socket, message => message["type"]?.GetValue<string>() == type);

    private static async Task<JsonObject> ReceivePresenceAsync(ClientWebSocket socket,
        Func<JsonObject, bool>? predicate = null)
        => await ReceiveAsync(socket, message => (message["type"]?.GetValue<string>() is "presenceSnapshot" or "presenceDelta")
            && (predicate is null || predicate(message)));

    private static async Task<JsonObject> ReceiveAsync(ClientWebSocket socket, Func<JsonObject, bool> predicate)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var buffer = new byte[32 * 1024];
        while (true)
        {
            using var stream = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer, cancellation.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                    throw new InvalidOperationException("WebSocket closed before the expected presence message.");
                stream.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);
            var message = JsonNode.Parse(Encoding.UTF8.GetString(stream.ToArray()))!.AsObject();
            if (predicate(message)) return message;
        }
    }
}
