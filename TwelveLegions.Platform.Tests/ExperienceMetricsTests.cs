using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class ExperienceMetricsTests(ITestOutputHelper output)
{
    [Fact]
    public void WriterPeaksKeepOneOperationAndCountOnlyReturnedCommits()
    {
        var metrics = new L12ExperienceMetrics();
        Parallel.For(1, 65, n => metrics.RecordWrite(MatchWriteKind.Append, 2 * n, 3 * n, n));
        metrics.RecordWrite(MatchWriteKind.Append, 999, 1, null);
        metrics.RecordWrite(MatchWriteKind.Start, 2, 99, null);
        var view = metrics.Snapshot();
        Assert.Equal(new L12MatchWritePeak(128, 192, 64), view.MatchWritePeaks["Append"]);
        Assert.Equal(new L12MatchWritePeak(2, 99, null), view.MatchWritePeaks["Start"]);
        Assert.Equal(65, view.Timings["write.Append.wait"].Take(11).Sum());
        Assert.Equal(1, view.Timings["write.Append.hold"][11]);
        Assert.Equal(64, view.Timings["write.Append.commit"].Take(11).Sum());
        Assert.False(view.Timings.ContainsKey("write.Start.commit"));
        Assert.False(view.MatchWritePeaks.ContainsKey("Complete"));
        Assert.Equal(2, view.MatchWritePeaks.Count);
    }

    [Fact]
    public void SlowWriteSamplesHaveCommonOffsetsAndBoundedConcurrentRetention()
    {
        var metrics = new L12ExperienceMetrics();
        long t = Stopwatch.GetTimestamp(), second = Stopwatch.Frequency;
        metrics.RecordSlowWrite(MatchWriteKind.Append, t, t, t, t, t, t, t + second / 1000);
        Assert.Empty(metrics.Snapshot().RecentSlowWrites);
        Parallel.For(0, 128, _ => metrics.RecordSlowWrite(MatchWriteKind.SiteActivity, t, t,
            t + second, t + 2 * second, t + 3 * second, t + 4 * second, t + 5 * second));
        var rows = metrics.Snapshot().RecentSlowWrites;
        if (!L12ExperienceMetrics.Enabled)
        {
            Assert.Empty(rows);
            return;
        }
        Assert.Equal(Enumerable.Range(97, 32).Select(i => (long)i), rows.Select(r => r.Sequence));
        Assert.All(rows, row =>
        {
            Assert.Equal("SiteActivity", row.Kind);
            Assert.Equal(0d, row.WaitMs);
            Assert.Equal(1000d, row.BeginOffsetMs);
            Assert.Equal(1000d, row.BeginMs);
            Assert.Equal(3000d, row.CommitOffsetMs);
            Assert.Equal(1000d, row.CommitMs);
            Assert.Equal(5000d, row.TotalMs);
        });
        metrics.RecordSlowWrite(MatchWriteKind.Start, t, t + second, t + second, t + second,
            t + 2 * second, 0, t + 3 * second);
        var interrupted = metrics.Snapshot().RecentSlowWrites.Last();
        Assert.Equal(1000d, interrupted.WaitMs);
        Assert.Equal(2000d, interrupted.CommitOffsetMs);
        Assert.Null(interrupted.CommitMs);
    }

    [Fact]
    public async Task WriterTimingsCoverRollbackRetryDuplicateAndCompletionWithoutIdentity()
    {
        using var f = new RankedIdentityFixture();
        var matchId = Guid.NewGuid().ToString("N");
        var game = new L12GameEngine(f.Catalog, matchId, "QA4000", 83125, ["甲", "乙"], [0, 1],
            skipPreparation: true, stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);
        var path = Path.Combine(Path.GetTempPath(), $"l12-write-{matchId}.db");
        try
        {
            await using var recorder = new MatchRecorder(path);
            recorder.AttachCatalog(f.Catalog);
            await recorder.InitializeAsync();
            static long Count(L12ExperienceView view, string key) =>
                view.Timings.GetValueOrDefault("write." + key)?.Take(11).Sum() ?? 0;
            var before = L12ExperienceMetrics.Current.Snapshot();
            recorder.StorageFailureInjector = stage =>
            {
                if (stage != "before-match-start-commit") return;
                Thread.Sleep(35); // Hold a real transaction beyond the 16 ms sampling threshold.
                throw new IOException("test rollback");
            };
            await Assert.ThrowsAsync<IOException>(() => recorder.StartAsync(game));
            var rollback = L12ExperienceMetrics.Current.Snapshot().RecentSlowWrites.Last(row => row.Kind == "Start");
            Assert.NotNull(rollback.BeginMs);
            Assert.Null(rollback.CommitOffsetMs);
            Assert.Null(rollback.CommitMs);
            recorder.StorageFailureInjector = null;
            await recorder.RecordSiteActivityAsync("activity-identity", "/rooms/private-telemetry", 1);
            await recorder.StartAsync(game);
            var command = new L12GmCommand("setLife", 0, Value: 10);
            var result = game.HandleGm(command);
            Assert.True(result.Accepted);
            var json = JsonSerializer.Serialize(command);
            await recorder.AppendAsync(game, 1, -1, json, result, "same-request");
            await recorder.AppendAsync(game, 1, -1, json, result, "same-request");
            Assert.Equal(game.ComputeStateHash(), (await recorder.LoadJournalEngineAsync(matchId))!.Engine.ComputeStateHash());
            game.ConcludeByAuthority(0, "test");
            await recorder.AppendAuthorityAsync(game, 2, "test");
            await recorder.CompleteAsync(game);
            var after = L12ExperienceMetrics.Current.Snapshot();
            long Delta(string key) => Count(after, key) - Count(before, key);
            Assert.Equal(1, Delta("SiteActivity.commit"));
            Assert.DoesNotContain("activity-identity", JsonSerializer.Serialize(after));
            Assert.DoesNotContain("private-telemetry", JsonSerializer.Serialize(after));
            Assert.Equal(2, Delta("Start.wait"));
            Assert.Equal(2, Delta("Start.hold"));
            Assert.Equal(1, Delta("Start.commit"));
            Assert.Equal(3, Delta("Append.commit"));
            Assert.Equal(1, Delta("Complete.commit"));
            Assert.DoesNotContain(matchId, JsonSerializer.Serialize(after));
            foreach (var peak in after.MatchWritePeaks.Values)
                if (peak.CommitMs.HasValue) Assert.InRange(peak.CommitMs.Value, 0, peak.HoldMs);
        }
        finally
        {
            using var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path}");
            Microsoft.Data.Sqlite.SqliteConnection.ClearPool(db);
            File.Delete(path);
        }
    }

    private static readonly byte[] V1 = Encoding.UTF8.GetBytes("""
        {"v":1,"msg":2,"parse":[1,1],"handler":[2,1],"bytes":500,"long":1,"frameMax":30000,"pending":[1,1,1],"ready":1,"elapsed":1}
        """);
    private static byte[] Batch()
    {
        var stages = Enumerable.Range(0, 7).Select(_ => new int[11]).ToArray();
        stages[2][6] = 1;
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            v = 2, msg = 1, parse = new[] {1, 1}, handler = new[] {1, 1}, bytes = 100,
            @long = 1, frameMax = 100, pending = new[] {1, 501, 501}, ready = 0, elapsed = 1,
            outcomes = new[] {1, 0, 0, 0, 0}, stages, visibility = new[] {1, 1}, lost = 0,
        });
    }

    [Fact]
    public void FixedSourcesAndNumericOnlyBatches()
    {
        _ = new L12ExperienceMetrics();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var metrics = new L12ExperienceMetrics();
        var size = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine("fixed instance bytes={0}", size);
        Assert.InRange(size, 1, 8 * 1024 * 1024);
        var batch = Batch();
        Parallel.Invoke(() => Assert.Equal(204, metrics.Receive(batch, 11)),
            () => Assert.Equal(204, metrics.Receive(batch, 12)));
        Assert.Equal(204, metrics.Receive(batch, 11));
        Assert.Equal(204, metrics.Receive(V1, 13));
        Assert.Equal(413, metrics.Receive(new byte[513], 14));
        foreach (var invalid in new[] { "null", "{}", "{", "{\"v\":2,\"lost\":-1}", "{\"v\":2,\"lost\":1,\"lost\":2}",
            Encoding.UTF8.GetString(batch).Replace("\"msg\":1", "\"msg\":\"secret\""),
            Encoding.UTF8.GetString(batch).Replace("\"msg\":1", "\"msg\":1e500"),
            Encoding.UTF8.GetString(batch).Replace("\"visibility\":[1,1]", "\"visibility\":[1]") })
            Assert.Equal(400, metrics.Receive(Encoding.UTF8.GetBytes(invalid), 14));
        var view = metrics.Snapshot();
        Assert.Equal(3, view.Client["received"]);
        Assert.Equal(1, view.Client["dropped"]);
        Assert.Equal(9, view.Client["rejected"]);
        Assert.Equal(1, view.Client["legacy"]);
        Assert.Equal(2, view.Client["accepted"]);
        Assert.Equal(100, view.Client["maxFrameMsV2"]);
        Assert.Equal(2, view.Timings["client.sendToAck"][6]);
        Assert.DoesNotContain("secret", JsonSerializer.Serialize(view));
    }

    [Fact]
    public async Task ActualEndpointIsBoundedAndReadRequiresPermission()
    {
        using var f = new RankedIdentityFixture();
        await using var recorder = new MatchRecorder(Path.Combine(Path.GetDirectoryName(f.Path)!, "experience.db"));
        await recorder.InitializeAsync();
        var manager = new L12RoomManager(f.Catalog, recorder, f.Store);
        await using var server = new L12WebSocketServer(manager, recorder, f.Store, f.Catalog);
        await server.StartAsync(0);
        try
        {
            using var http = new HttpClient { BaseAddress = new UriBuilder(Assert.Single(server.Addresses)) { Host = "127.0.0.1" }.Uri };
            const string path = "api/admin/runtime/status";
            using var denied = await http.GetAsync(path);
            Assert.False(denied.IsSuccessStatusCode);
            var before = L12ExperienceMetrics.Current.Snapshot().Client;
            async Task Check(byte[] bytes, HttpStatusCode code)
            {
                using var response = await http.PostAsync("api/perf/client", new ByteArrayContent(bytes));
                Assert.Equal(code, response.StatusCode);
            }
            await Check(Batch(), HttpStatusCode.NoContent);
            await Check("[]"u8.ToArray(), HttpStatusCode.BadRequest);
            await Check("""{"v":2,"\ud800":1}"""u8.ToArray(), HttpStatusCode.BadRequest);
            await Check([123, 34, 118, 34, 58, 50, 44, 34, 255, 34, 58, 49, 125], HttpStatusCode.BadRequest);
            await Check(new byte[513], HttpStatusCode.RequestEntityTooLarge);
            http.DefaultRequestHeaders.Authorization = new("Bearer", f.Store.Login("Admin", "L12master").Token);
            var status = await http.GetFromJsonAsync<L12RuntimeStatusView>(path);
            var read = Assert.IsType<L12ExperienceView>(status!.Experience);
            var peak = Assert.IsType<L12SavePeak>(read.Saves["Login"].Peak);
            Assert.True(peak.SnapshotBytes > 0 && peak.PrepareMs > 0 && peak.SqlWriteMs > 0);
            Assert.True(peak.StreamMs > 0 && peak.RollbackImageMs > 0 && peak.IndexAndAnchorMs > 0);
            Assert.InRange(peak.MergeAuditMs, double.Epsilon, peak.AdmissionAndAuditMs);
            Assert.InRange(Assert.IsType<double>(peak.BeginTransactionMs), 0, peak.AdmissionAndAuditMs);
            Assert.True(read.Timings["begin.Login"].Take(11).Sum() > 0);
            Assert.True(read.Saves["Login"].SuffixDecisions > 0);
            Assert.True(peak.ConnectionCloseMs > 0);
            Assert.True(read.Timings["close.Login"].Take(11).Sum() > 0);
            Assert.InRange(peak.ReusedAuditRows, 0, peak.AuditRows);
            Assert.InRange(peak.PrepareMs + peak.SqlWriteMs + peak.StreamMs + peak.RollbackImageMs + peak.SuffixAttemptMs
                + peak.IndexAndAnchorMs + peak.CommitMs + peak.OpenAndSchemaMs + peak.AdmissionAndAuditMs
                + peak.DomainSyncMs + peak.VerifyAndAppendMs + peak.ConnectionCloseMs.GetValueOrDefault(), 0, peak.TotalMs + 0.001);
            Assert.Equal(before["received"] + 1, read.Client["received"]);
            Assert.Equal(before["rejected"] + 4, read.Client["rejected"]);
        }
        finally { await server.StopAsync(); }
    }

    [Fact]
    public void OnlyActualTransactionsAreCountedAndRollbackSurvives()
    {
        using var f = new RankedIdentityFixture();
        long Count(string key) => L12ExperienceMetrics.Current.Snapshot().Saves.GetValueOrDefault(key)?.Attempts ?? 0;
        var account = f.CreateAccount("perfaccount");
        var login = Count("Login");
        var rejected = Count("LoginDenied");
        Assert.True(f.Store.Login(account.Username, "Password123!").Success);
        Assert.False(f.Store.Login(account.Username, "wrong").Success);
        Assert.Equal(login + 1, Count("Login"));
        Assert.Equal(rejected + 1, Count("LoginDenied"));
        var settings = Count("Settings");
        var mode = f.Store.ResponsePreference(account.Id);
        f.Store.ApplyResponsePreference(account.Id, mode, "test-operation");
        f.Store.ApplyResponsePreference(account.Id, mode, "test-operation");
        Assert.Equal(settings + 1, Count("Settings"));
        var entry = Count("PrivateDeck");
        var preset = f.Catalog.PresetDecks[0];
        var deck = new L12PresetDeckDefinition
        {
            Name = "独立测量", MasterId = preset.MasterId, CardIds = preset.CardIds,
            MoraleIds = preset.MoraleIds, SpecialIds = preset.SpecialIds,
        };
        var created = f.Store.CreateDeck(account.Id, deck);
        Assert.True(created.Success, created.Status);
        Assert.Equal("revision_conflict", f.Store.UpdateDeck(account.Id, created.Deck!.Id, 999, deck).Status);
        Assert.Equal(entry + 1, Count("PrivateDeck"));
        var admin = Count("Admin");
        f.Store.ExecuteAdminTransaction(() =>
        {
            f.Store.UpdateAudioPreferences(account.Id, new(MusicEnabled: false));
            return f.Store.ExecuteAdminTransaction(() => f.Store.UpdateAudioPreferences(account.Id, new(MusicEnabled: true)));
        });
        Assert.Equal(admin + 1, Count("Admin"));
        Assert.Equal(settings + 1, Count("Settings"));
        var previous = L12ExperienceMetrics.Current.Snapshot().Saves["Settings"];
        var previousClose = L12ExperienceMetrics.Current.Snapshot().Timings["close.Settings"];
        f.Store.StorageFailureInjector = point => { if (point == "before-commit") throw new IOException("synthetic"); };
        Assert.Throws<L12PlatformStorageUnavailableException>(() => f.Store.UpdateAudioPreferences(account.Id, new(MusicEnabled: false)));
        f.Store.StorageFailureInjector = null;
        var row = L12ExperienceMetrics.Current.Snapshot().Saves["Settings"];
        Assert.Equal(previous.Failures + 1, row.Failures);
        var closed = L12ExperienceMetrics.Current.Snapshot().Timings["close.Settings"];
        Assert.Equal(previousClose[..^2].Sum() + 1, closed[..^2].Sum());
        Assert.Equal(previousClose[^2], closed[^2]); // rollback succeeded, Dispose did not fail
        Assert.Same(previous.Peak, row.Peak);
        Assert.Equal(previous.Rows, row.Rows);
        Assert.True(row.SnapshotBytes > 0 && row.Rows > 0 && row.AllocatedBytes > 0);
        Assert.True(f.Store.Login(account.Username, "Password123!").Account!.AudioPreferences!.MusicEnabled);
    }

    [Fact]
    public void SaveAdmissionAndSuffixDecisionsHaveIndependentDenominators()
    {
        var metrics = new L12ExperienceMetrics();
        void Save(string? outcome, bool success = true, bool committed = true, bool began = true)
            => metrics.Saved(SaveEntry.Login, new(true, 15, true, 1), success, 0, 0, -1, -1, -1, committed,
                new L12SavePhases { SuffixOutcome = outcome, BeginTransaction = 12, BeginSucceeded = began });
        foreach (var outcome in new[] { "no-anchor", "no-proof", "no-space", "ineligible",
            "history-changed", "patched", "header", "checksum", "length", "unsupported" }) Save(outcome);
        Save(null);
        Save("no-proof", false, false, false);
        Save("no-space", false, true);
        Save("patched", false, false);
        metrics.Saved(SaveEntry.Settings, new(true, 1, true, 1), false, 0, 0, -1, -1, -1, false, default);
        var view = metrics.Snapshot();
        var row = view.Saves["Login"];
        Assert.Equal(10, row.SuffixDecisions);
        Assert.Equal(1, row.SuffixMissingAnchor);
        Assert.Equal(1, row.SuffixMissingProof);
        Assert.Equal(1, row.SuffixIneligible);
        Assert.Equal(1, row.SuffixNoSpace);
        Assert.Equal(1, row.SuffixPatched);
        Assert.Equal(1, row.HistoryCorrectionCommits);
        Assert.Equal(4, row.SuffixValidationFallbacks);
        var begin = view.Timings["begin.Login"];
        Assert.Equal(14, begin.Take(11).Sum());
        Assert.Equal(1, begin[11]);
        Assert.False(view.Timings.ContainsKey("begin.Settings"));
    }

    [Fact]
    public void HistoryCorrectionsCountOnlySuccessfulCommittedSavesPerEntry()
    {
        var metrics = new L12ExperienceMetrics();
        void Record(bool success, bool committed, int written, SaveEntry entry = SaveEntry.Login)
            => metrics.Saved(entry, new(true, 1, true, 1), success, 1, 100, -1, -1, 1, committed,
                new L12SavePhases { SuffixOutcome = "history-changed", HistoryBytesCompared = 100, HistoryBytesWritten = written });

        Parallel.For(0, 100, n => Record(true, true, n));
        Record(false, true, 91); // Post-commit failure is not a successful operation.
        Record(false, false, 92);
        Record(true, false, 93);
        Record(true, true, 0, SaveEntry.Settings);
        var view = metrics.Snapshot();
        var row = view.Saves["Login"];
        Assert.Equal(100, row.SuffixDecisions);
        Assert.Equal(100, row.HistoryCorrectionCommits);
        Assert.Equal(100, row.EqualLengthHistoryCommits);
        Assert.Equal(10000, row.EqualLengthHistoryBytesCompared);
        Assert.Equal(4950, row.EqualLengthHistoryBytesWritten);
        Assert.Equal(1, view.Saves["Settings"].EqualLengthHistoryCommits);
        Assert.Equal(0, view.Saves["Settings"].EqualLengthHistoryBytesWritten);
    }

    [Fact]
    public void PeakKeepsOneSuccessfulSavePerEntryAcrossConcurrentUpdates()
    {
        var metrics = new L12ExperienceMetrics();
        void Record(int n, bool success, bool committed, SaveEntry entry = SaveEntry.Login)
            => metrics.Saved(entry, new(true, n, true, 1), success, 1, n * 10, -1, n * 11,
                n / 3d, committed, new L12SavePhases
                {
                    SqlWrite = n / 4d, Stream = n / 5d, DomainSync = n / 10d,
                    ConnectionClose = n == 900 ? null : n / 20d,
                    ConnectionCloseFailed = n == 800, // committed, but disposing the connection failed
                    ReusedHistory = true, SuffixBytesWritten = n,
                    SuffixTimings = new(134217728, 1, n / 10d, 2, 3, null),
                });
        Parallel.For(1, 501, n => Record(n, true, true));
        Record(800, false, true);
        Record(900, false, false);
        Record(1000, true, true, SaveEntry.Settings);
        var view = metrics.Snapshot();
        var peak = Assert.IsType<L12SavePeak>(view.Saves["Login"].Peak);
        Assert.Equal(500, peak.TotalMs);
        Assert.Equal(5000, peak.SnapshotBytes);
        Assert.Null(peak.WalBeforeBytes);
        Assert.Equal(5500, peak.WalAfterBytes);
        Assert.Equal(125, peak.SqlWriteMs);
        Assert.Equal(100, peak.StreamMs);
        Assert.Equal(500 / 3d, peak.CommitMs);
        Assert.Equal(1000, view.Saves["Settings"].Peak!.TotalMs);
        Assert.Equal(2, view.Saves["Login"].Failures);
        Assert.Equal(50, peak.DomainSyncMs);
        Assert.Equal(25d, peak.ConnectionCloseMs);
        Assert.Equal(501L, view.Timings["close.Login"].Take(11).Sum());
        Assert.Equal(1L, view.Timings["close.Login"][11]);
        Assert.True(peak.ReusedHistory);
        Assert.Equal(500, peak.SuffixBytesWritten);
        var patch = Assert.IsType<L12SuffixTimings>(peak.SuffixTimings);
        Assert.Equal(50, patch.BodyValidationMs);
        Assert.Null(patch.HistoryJoinMs);
        // 800 committed before its operation failed. 900 did not commit.
        Assert.Equal(501, view.Saves["Login"].SuffixCommits);
        Assert.Equal(501, view.Saves["Login"].ReusedHistories);
        Assert.Equal(126050, view.Saves["Login"].SuffixBytesWritten);
    }

    [Fact]
    public async Task ProjectionAndOuterSendDeadlineStaySeparate()
    {
        var metrics = L12ExperienceMetrics.Current;
        long[] Series(string name) => metrics.Snapshot().Timings.GetValueOrDefault(name) ?? new long[13];
        var player = Series("Sandbox.Player");
        var sends = Series("Sandbox.Send");
        var start = Stopwatch.GetTimestamp();
        await Task.Delay(80);
        L12ExperienceMetrics.Elapsed(ExperienceMode.Sandbox, ExperienceStage.Player, start);
        Assert.Equal(player.Skip(2).Take(9).Sum() + 1, Series("Sandbox.Player").Skip(2).Take(9).Sum());
        Assert.Equal(sends, Series("Sandbox.Send"));
        var direct = typeof(L12WebSocketServer).GetMethod("SendDirectAsync", BindingFlags.Static | BindingFlags.NonPublic)!
            .CreateDelegate<Func<WebSocket, L12SnapshotWireCodec, L12PresenceSnapshotWireCodec,
                object, L12SyntheticTransportSample?, CancellationToken, Task>>();
        using var socket = new SlowSocket();
        var fault = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var lane = new L12OutboundConnection((body, token) =>
            direct(socket, new(), new(), body, null, token), e => fault.TrySetResult(e), TimeSpan.FromMilliseconds(100));
        Assert.True(lane.TryEnqueue(new L12QueuedPayload("{}"u8.ToArray(), true, true)
            { Mode = ExperienceMode.Sandbox, QueuedAt = Stopwatch.GetTimestamp() }));
        Assert.IsAssignableFrom<OperationCanceledException>(await fault.Task.WaitAsync(TimeSpan.FromSeconds(3)));
        var result = Series("Sandbox.Send");
        Assert.Equal(sends.Take(11).Sum() + 1, result.Take(11).Sum());
        Assert.Equal(sends[11] + 1, result[11]);
        Assert.Equal(sends[12] + 1, result[12]);
    }

    private sealed class SlowSocket : WebSocket
    {
        public override WebSocketState State => WebSocketState.Open;
        public override WebSocketCloseStatus? CloseStatus => null;
        public override string? CloseStatusDescription => null;
        public override string? SubProtocol => null;
        public override ValueTask SendAsync(ReadOnlyMemory<byte> buffer, WebSocketMessageType type, bool end,
            CancellationToken token = default) => new(Task.Delay(Timeout.Infinite, token));
        public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType type, bool end, CancellationToken token)
            => throw new NotSupportedException();
        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken token)
            => throw new NotSupportedException();
        public override void Abort() { }
        public override void Dispose() { }
        public override Task CloseAsync(WebSocketCloseStatus code, string? reason, CancellationToken token) => Task.CompletedTask;
        public override Task CloseOutputAsync(WebSocketCloseStatus code, string? reason, CancellationToken token) => Task.CompletedTask;
    }
}
