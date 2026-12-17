using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class RankedAnalyticsRangeTests
{
    [Fact]
    public async Task OnlyWaitingScansShareRowsAndReadTheNewDatabaseState()
    {
        var path = Path.Combine(Path.GetTempPath(), $"l12-queued-{Guid.NewGuid():N}.db");
        try
        {
            await using var recorder = new MatchRecorder(path);
            await recorder.InitializeAsync();
            await using var db = new SqliteConnection($"Data Source={path};Pooling=False");
            await db.OpenAsync();
            using var command = db.CreateCommand();
            command.CommandText = """
                INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                    started_utc,ended_utc,winner,mode_id,storage_version,first_player)
                VALUES('m','QA',1,'A','B','[]','[]','2026-06-01T11:00:00Z','2026-06-01T12:00:00Z',0,'ranked',2,0);
                """;
            await command.ExecuteNonQueryAsync();

            var timeout = TimeSpan.FromSeconds(10);
            var secondReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int scans = 0;
            recorder.RankedScanCompletedObserver = () =>
            {
                var index = Interlocked.Increment(ref scans);
                if (index > 2) return Task.CompletedTask;
                (index == 1 ? firstReady : secondReady).SetResult();
                return release.Task.WaitAsync(timeout);
            };
            var first = recorder.ListRankedAnalyticsMatchesAsync();
            await firstReady.Task.WaitAsync(timeout);
            var second = recorder.ListRankedAnalyticsMatchesAsync();
            await secondReady.Task.WaitAsync(timeout);
            try
            {
                command.CommandText = "UPDATE matches SET player_0='新名' WHERE match_id='m';";
                await command.ExecuteNonQueryAsync();
                Assert.Equal("新名", Assert.Single(await recorder.ListRankedAnalyticsMatchesAsync(1)).Player0);
                var waiting = Enumerable.Range(0, 16)
                    .Select(i => recorder.ListRankedAnalyticsMatchesAsync(20_000 + i)).ToArray();
                Assert.All(waiting, task => Assert.False(task.IsCompleted));
                release.SetResult();
                Assert.Equal("A", Assert.Single(await first.WaitAsync(timeout)).Player0);
                Assert.Equal("A", Assert.Single(await second.WaitAsync(timeout)).Player0);
                var batches = await Task.WhenAll(waiting).WaitAsync(timeout);
                Assert.All(batches, rows => Assert.Equal("新名", Assert.Single(rows).Player0));
                Assert.Equal(3, scans);
                var list = Assert.IsAssignableFrom<IList<L12RankingMatch>>(batches[0]);
                Assert.Throws<NotSupportedException>(() => list[0] = list[0] with { Player0 = "篡改" });
                command.CommandText = "UPDATE matches SET error='excluded';";
                await command.ExecuteNonQueryAsync();
                Assert.Empty(await recorder.ListRankedAnalyticsMatchesAsync().WaitAsync(timeout));
                Assert.Equal(4, scans);
            }
            finally { release.TrySetResult(); }
        }
        finally { try { File.Delete(path); } catch (IOException) { } }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedRankedScanReleasesTheNextBatch(bool cancel)
    {
        var path = Path.Combine(Path.GetTempPath(), $"l12-scan-failure-{Guid.NewGuid():N}.db");
        try
        {
            await using var recorder = new MatchRecorder(path);
            await recorder.InitializeAsync();
            var timeout = TimeSpan.FromSeconds(10);
            var fail = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int scans = 0;
            var secondReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            recorder.RankedScanCompletedObserver = () =>
            {
                var index = Interlocked.Increment(ref scans);
                if (index > 2) return Task.CompletedTask;
                (index == 1 ? firstReady : secondReady).SetResult();
                return fail.Task.WaitAsync(timeout);
            };
            var first = recorder.ListRankedAnalyticsMatchesAsync();
            await firstReady.Task.WaitAsync(timeout);
            var second = recorder.ListRankedAnalyticsMatchesAsync();
            await secondReady.Task.WaitAsync(timeout);
            var next = recorder.ListRankedAnalyticsMatchesAsync();
            var more = recorder.ListRankedAnalyticsMatchesAsync();
            if (cancel)
            {
                fail.SetCanceled();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(timeout));
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second.WaitAsync(timeout));
            }
            else
            {
                fail.SetException(new InvalidDataException("scan failed"));
                await Assert.ThrowsAsync<InvalidDataException>(() => first.WaitAsync(timeout));
                await Assert.ThrowsAsync<InvalidDataException>(() => second.WaitAsync(timeout));
            }
            Assert.Empty(await next.WaitAsync(timeout));
            Assert.Empty(await more.WaitAsync(timeout));
            Assert.Equal(3, scans);
        }
        finally { try { File.Delete(path); } catch (IOException) { } }
    }

    [Fact]
    public async Task MixedSettlementsKeepInstantOrderAndStableTiesAtCutoff()
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-window-mixed-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var database = Path.Combine(root, "matches.db");
            await using var recorder = new MatchRecorder(database);
            await recorder.InitializeAsync();
            var end = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
            await using (var db = new SqliteConnection($"Data Source={database}"))
            {
                await db.OpenAsync();
                foreach (var (id, minutes, applied) in new[] { ("legacy-new", 1, false), ("legacy-tie", 2, false),
                    ("modern-tie", 2, true), ("modern-old", 3, true) })
                {
                    var start = end.AddMinutes(-minutes);
                    if (applied) start = start.ToOffset(TimeSpan.FromHours(8));
                    using var command = db.CreateCommand();
                    command.CommandText = """
                        INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                            started_utc,ended_utc,winner,mode_id,account_0,account_1,storage_version,first_player)
                        VALUES($id,'QA',1,'A','B','[]','[]',$start,$end,0,'ranked','A','B',2,0);
                        INSERT INTO match_participants(match_id,player_index,account_id,display_name,master_id,deck_name)
                        VALUES($id,0,'A','A','M1','one'),($id,1,'B','B','M2','two');
                        """;
                    command.Parameters.AddWithValue("$id", id);
                    command.Parameters.AddWithValue("$start", start.ToString("O"));
                    command.Parameters.AddWithValue("$end", end.ToString("O"));
                    await command.ExecuteNonQueryAsync();
                    if (!applied) continue;
                    var payload = new L12RankedSettlementEnvelope(2, id, "A", "B", "M1", "M2", 0,
                        start, end, 15, "normal", "", "", SeasonId: "S01");
                    var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload);
                    command.CommandText = """
                        INSERT INTO ranked_settlement_outbox(match_id,payload_json,payload_hash,status,created_utc)
                        VALUES($id,$json,$hash,'applied',$end);
                        """;
                    command.Parameters.AddWithValue("$json", System.Text.Encoding.UTF8.GetString(bytes));
                    command.Parameters.AddWithValue("$hash",
                        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant());
                    await command.ExecuteNonQueryAsync();
                }
            }

            string[] expected = ["legacy-new", "legacy-tie", "modern-tie", "modern-old"];
            foreach (var limit in new[] { 1, 2, 3, 4, 20_000 })
            {
                var actual = await recorder.ListRankedAnalyticsMatchesAsync(limit);
                Assert.Equal(expected.Take(limit), actual.Select(row => row.MatchId));
            }
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task RepeatedReadsRecheckHashCurrentFieldsAndQuarantine()
    {
        var path = Path.Combine(Path.GetTempPath(), $"l12-verified-{Guid.NewGuid():N}.db");
        try
        {
            await using var recorder = new MatchRecorder(path);
            await recorder.InitializeAsync();
            await using var db = new SqliteConnection($"Data Source={path};Pooling=False");
            await db.OpenAsync();
            async Task Execute(string sql)
            {
                using var command = db.CreateCommand();
                command.CommandText = sql;
                await command.ExecuteNonQueryAsync();
            }

            await Execute("""
                INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                    started_utc,ended_utc,winner,mode_id,account_0,account_1,storage_version,first_player)
                VALUES('m','QA',1,'A','B','[]','[]','2026-06-01T11:00:00Z','2026-06-01T12:00:00Z',0,'ranked','A','B',2,0);
                INSERT INTO match_participants(match_id,player_index,account_id,display_name,master_id,deck_name)
                VALUES('m',0,'A','A','M1','one'),('m',1,'B','B','M2','two');
                """);
            var end = DateTimeOffset.Parse("2026-06-01T12:00:00Z");
            var payload = new L12RankedSettlementEnvelope(2, "m", "A", "B", "M1", "M2", 0,
                end.AddHours(-1), end, 15, "normal", "", "", SeasonId: "S01");
            async Task Replace(L12RankedSettlementEnvelope row)
            {
                var json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(row);
                using var command = db.CreateCommand();
                command.CommandText = """
                    INSERT OR REPLACE INTO ranked_settlement_outbox(match_id,payload_json,payload_hash,status,created_utc)
                    VALUES('m',$json,$hash,'applied','2026-06-01T12:00:00Z')
                    """;
                command.Parameters.AddWithValue("$json", System.Text.Encoding.UTF8.GetString(json));
                command.Parameters.AddWithValue("$hash", Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(json)));
                await command.ExecuteNonQueryAsync();
            }

            await Replace(payload);
            Assert.Single(await recorder.ListRankedAnalyticsMatchesAsync());
            await Execute("UPDATE matches SET player_0='改名',first_player=1");
            var renamed = Assert.Single(await recorder.ListRankedAnalyticsMatchesAsync());
            Assert.Equal("改名", renamed.Player0);
            Assert.Equal(1, renamed.FirstPlayer);
            foreach (var (change, undo) in new[]
            {
                ("UPDATE matches SET account_0='C'", "UPDATE matches SET account_0='A'"),
                ("UPDATE match_participants SET master_id='M3' WHERE player_index=1",
                 "UPDATE match_participants SET master_id='M2' WHERE player_index=1"),
                ("UPDATE matches SET winner=1", "UPDATE matches SET winner=0"),
                ("UPDATE ranked_settlement_outbox SET status='pending'", "UPDATE ranked_settlement_outbox SET status='applied'"),
                ("INSERT INTO ranked_recovery_quarantine VALUES('m','review','2026-06-01T12:00:00Z')",
                 "DELETE FROM ranked_recovery_quarantine"),
                ("UPDATE ranked_settlement_outbox SET payload_json=payload_json||' '",
                 "UPDATE ranked_settlement_outbox SET payload_json=rtrim(payload_json)")
            })
            {
                await Execute(change);
                Assert.Empty(await recorder.ListRankedAnalyticsMatchesAsync());
                await Execute(undo);
                Assert.Equal(renamed, Assert.Single(await recorder.ListRankedAnalyticsMatchesAsync()));
            }

            await Replace(payload with { ConclusionKind = "invalid" });
            Assert.Empty(await recorder.ListRankedAnalyticsMatchesAsync());
            await Replace(payload with { SeasonId = "" });
            Assert.Empty(await recorder.ListRankedAnalyticsMatchesAsync());
            await Replace(payload with { SeasonId = new string('S', 1200), StartedAt = end.AddMinutes(-10) });
            var rows = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
                Task.Run(() => recorder.ListRankedAnalyticsMatchesAsync())));
            Assert.All(rows, result => Assert.Equal(end.AddMinutes(-10).ToString("O"), Assert.Single(result).StartedUtc));
        }
        finally
        {
            try { File.Delete(path); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task RawWindowDefaultAndUpperClampStopAtTwentyThousandRawCandidates()
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-window-large-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var database = Path.Combine(root, "matches.db");
            await using var recorder = new MatchRecorder(database);
            await recorder.InitializeAsync();
            var now = new DateTimeOffset(2026, 10, 28, 12, 0, 0, TimeSpan.Zero);
            await using (var connection = new SqliteConnection($"Data Source={database}"))
            {
                await connection.OpenAsync();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    WITH RECURSIVE rows(n) AS (SELECT 1 UNION ALL SELECT n+1 FROM rows WHERE n<21001)
                    INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                      started_utc,ended_utc,winner,mode_id)
                    SELECT 'raw-'||n,'QA',1,'A','B','[]','[]',$now,$now,0,'ranked' FROM rows;
                    """;
                command.Parameters.AddWithValue("$now", now.ToString("O"));
                Assert.Equal(21_001, await command.ExecuteNonQueryAsync());
            }
            var observed = new List<long>();
            recorder.RankedWindowCandidateCountObserver = observed.Add;
            Assert.False(await recorder.IsRankedAnalyticsWindowCompleteAsync(now.AddDays(-1)));
            Assert.False(await recorder.IsRankedAnalyticsWindowCompleteAsync(now.AddDays(-1), 20_001));
            Assert.Equal([20_000L, 20_000L], observed);
        }
        finally { try { Directory.Delete(root, recursive: true); } catch (IOException) { } }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(20_001)]
    public async Task RawWindowStopsAtClampedLimitWithoutChangingCandidateEligibility(int requestedLimit)
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-window-cap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var database = Path.Combine(root, "matches.db");
            await using var recorder = new MatchRecorder(database);
            await recorder.InitializeAsync();
            var now = new DateTimeOffset(2026, 10, 28, 12, 0, 0, TimeSpan.Zero);
            await using (var connection = new SqliteConnection($"Data Source={database}"))
            {
                await connection.OpenAsync();
                foreach (var id in new[] { "legacy", "applied", "offset-boundary", "empty-error", "pending", "failed",
                    "outbox-error", "quarantine", "missing-participant", "invalid-winner", "match-error", "bad-date",
                    "older", "casual", "unfinished" })
                {
                    using var command = connection.CreateCommand();
                    command.CommandText = """
                        INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                          started_utc,ended_utc,winner,mode_id,error)
                        VALUES($id,'QA',1,'A','B','[]','[]',$start,$end,$winner,$mode,$error);
                        INSERT INTO match_participants(match_id,player_index,display_name,deck_name)
                          VALUES($id,0,'A','QA');
                        """;
                    command.Parameters.AddWithValue("$id", id);
                    command.Parameters.AddWithValue("$start", id switch {
                        "bad-date" => "not-a-date", "older" => now.AddDays(-2).ToString("O"),
                        "offset-boundary" => now.AddDays(-1).ToOffset(TimeSpan.FromHours(8)).ToString("O"),
                        _ => now.AddHours(-1).ToString("O") });
                    command.Parameters.AddWithValue("$end", id == "unfinished" ? DBNull.Value : now.ToString("O"));
                    command.Parameters.AddWithValue("$winner", id == "invalid-winner" ? 2 : 0);
                    command.Parameters.AddWithValue("$mode", id == "casual" ? "casual" : "ranked");
                    command.Parameters.AddWithValue("$error", id == "match-error" ? "broken" : "");
                    await command.ExecuteNonQueryAsync();
                    command.Parameters.Clear();
                    command.Parameters.AddWithValue("$id", id);
                    if (id != "missing-participant")
                    {
                        command.CommandText = "INSERT INTO match_participants(match_id,player_index,display_name,deck_name) VALUES($id,1,'B','QA')";
                        await command.ExecuteNonQueryAsync();
                    }
                    if (id is "applied" or "pending" or "failed" or "outbox-error" or "quarantine" or "missing-participant")
                    {
                        command.CommandText = "INSERT INTO ranked_settlement_outbox(match_id,payload_json,payload_hash,status,last_error,created_utc) VALUES($id,'{}','bad',$status,$error,$now)";
                        command.Parameters.AddWithValue("$status", id is "pending" or "failed" ? id : "applied");
                        command.Parameters.AddWithValue("$error", id == "outbox-error" ? "broken" : "");
                        command.Parameters.AddWithValue("$now", now.ToString("O"));
                        await command.ExecuteNonQueryAsync();
                    }
                    if (id == "quarantine")
                    {
                        command.CommandText = "INSERT INTO ranked_recovery_quarantine(match_id,reason,created_utc) VALUES($id,'QA',$now)";
                        await command.ExecuteNonQueryAsync();
                    }
                }
            }
            var observed = new List<long>();
            recorder.RankedWindowCandidateCountObserver = observed.Add;
            var complete = await recorder.IsRankedAnalyticsWindowCompleteAsync(now.AddDays(-1), requestedLimit);
            var limit = Math.Clamp(requestedLimit, 1, 20_000);
            Assert.Equal(4 < limit, complete);
            Assert.Equal([Math.Min(4L, limit)], observed);
            // Raw completeness includes the applied row even though its payload cannot validate.
            Assert.DoesNotContain(await recorder.ListRankedAnalyticsMatchesAsync(20), row => row.MatchId == "applied");
        }
        finally { try { Directory.Delete(root, recursive: true); } catch (IOException) { } }
    }

    [Fact]
    public async Task RawWindowLimitFailsClosedEvenWhenDamagedPayloadShrinksVisibleRows()
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-ranking-source-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var database = Path.Combine(root, "matches.db");
            await using var recorder = new MatchRecorder(database);
            await recorder.InitializeAsync();
            var now = DateTimeOffset.UtcNow;

            async Task Record(string id, DateTimeOffset started)
            {
                var engine = new L12GameEngine(catalog, id, "QA", 77, ["甲", "乙"], [0, 1],
                    skipPreparation: true);
                await recorder.StartAsync(engine.State, "ranked", "first", "second");
                engine.ConcludeByAuthority(0, "测试结束");
                await recorder.CompleteAsync(engine);
                await using var connection = new SqliteConnection($"Data Source={database}");
                await connection.OpenAsync();
                using var command = connection.CreateCommand();
                command.CommandText = "UPDATE matches SET started_utc=$start,ended_utc=$end,storage_version=2 WHERE match_id=$id";
                command.Parameters.AddWithValue("$id", id);
                command.Parameters.AddWithValue("$start", started.ToString("O"));
                command.Parameters.AddWithValue("$end", started.AddMinutes(1).ToString("O"));
                await command.ExecuteNonQueryAsync();
            }

            await Record("recent-valid", now.AddDays(-1));
            await Record("older-damaged", now.AddDays(-10));
            await using (var connection = new SqliteConnection($"Data Source={database}"))
            {
                await connection.OpenAsync();
                using var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO ranked_settlement_outbox(match_id,payload_json,payload_hash,status,created_utc) VALUES('older-damaged','{}','bad-hash','applied',$now)";
                command.Parameters.AddWithValue("$now", now.ToString("O"));
                await command.ExecuteNonQueryAsync();
            }

            Assert.Single(await recorder.ListRankedAnalyticsMatchesAsync(2));
            Assert.False(await recorder.IsRankedAnalyticsWindowCompleteAsync(now.AddDays(-30), 2));
            Assert.False(await recorder.IsRankedAnalyticsWindowCompleteAsync(now.AddDays(-10), 2));
            Assert.True(await recorder.IsRankedAnalyticsWindowCompleteAsync(now.AddDays(-7), 2));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void RollingPlayerBoardUsesWindowMatchesAndVerifiedSettlementsButCurrentIdentity()
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-ranking-players-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var masters = catalog.PresetDecks.Select(deck => deck.MasterId).Distinct().Take(2).ToArray();
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
                officialCards: catalog.Cards);
            var admin = store.Login("Admin", "L12master").Account!;
            var first = store.Register("windowone", "password-123").Account!;
            var second = store.Register("windowtwo", "password-123").Account!;
            var noFact = store.Register("windownone", "password-123").Account!;
            var noFactOpponent = store.Register("windowother", "password-123").Account!;
            store.SelectRankedFaction(first.Id, "order");
            store.SelectRankedFaction(second.Id, "chaos");

            var source = new List<L12RankingMatch>();
            var priorAt = DateTimeOffset.UtcNow.AddDays(-2);
            L12RankingMatch Match(string id, string account0, string account1, DateTimeOffset at) =>
                new(id, "first", "second", at.ToString("O"), at.ToString("O"), 0,
                    "", "", 0, masters[0], masters[1], account0, account1);
            const string olderId = "older-season-thirty-days";
            store.SettleRankedMatch(olderId, first.Id, second.Id, 1);
            source.Add(Match(olderId, first.Id, second.Id, priorAt.AddDays(-18)) with { Winner = 1 });
            for (var index = 0; index < 5; index++)
            {
                var id = $"prior-season-{index}";
                store.SettleRankedMatch(id, first.Id, second.Id, 0);
                source.Add(Match(id, first.Id, second.Id, priorAt.AddMinutes(index)));
            }
            var seasons = store.SeasonCatalog(admin);
            var draft = store.UpdateSeasonDraft(admin, seasons.Next!.DefinitionId,
                new L12SeasonDefinitionDraft("S02", "第二赛季", null, null, seasons.Next.Configuration),
                seasons.Next.Revision, "test player window cutover",
                new L12AdminAuditContext("window-board-draft"));
            store.ActivateSeason(admin, draft.DefinitionId, seasons.Current.Revision, draft.Revision,
                "test player window cutover", new L12RankedSeasonCutoverReadiness(seasons.Current.SeasonId,
                    0, 0, 0, 0), new L12AdminAuditContext("window-board-activate"));
            const string currentId = "current-season-one";
            store.SettleRankedMatch(currentId, first.Id, second.Id, 0);
            source.Add(Match(currentId, first.Id, second.Id, DateTimeOffset.UtcNow));
            source.Add(Match("missing-settlement", noFact.Id, noFactOpponent.Id, DateTimeOffset.UtcNow));
            source.Add(new L12RankingMatch("legacy-name-only", first.Username, second.Username,
                priorAt.ToString("O"), priorAt.ToString("O"), 0, "", "", 0, masters[0], masters[1]));

            var board = store.RankedIntervalLeaderboard(source, "7d");
            Assert.Equal(4, board.Count);
            var player = board.Single(row => row.Username == first.Username);
            Assert.Equal(6, player.Wins);
            Assert.Equal(0, player.Losses);
            Assert.Equal("本赛季未定级", player.Tier);
            Assert.Equal(masters[0], player.FavoriteMasterId);
            Assert.Equal(Enumerable.Range(0, 5).Sum(index => store.RankedSettlement($"prior-season-{index}", first.Id)!.Delta)
                + store.RankedSettlement(currentId, first.Id)!.Delta, player.IntervalSevenDelta);
            Assert.False(player.IntervalSevenIncomplete);
            Assert.Equal(0, player.SevenValue); // Current-season absolute value is separate from interval delta.
            var thirtyPlayer = store.RankedIntervalLeaderboard(source, "30d")
                .Single(row => row.Username == first.Username);
            Assert.Equal(6, thirtyPlayer.Wins);
            Assert.Equal(1, thirtyPlayer.Losses);
            Assert.Equal(player.IntervalSevenDelta + store.RankedSettlement(olderId, first.Id)!.Delta,
                thirtyPlayer.IntervalSevenDelta);
            Assert.Empty(store.RankedLeaderboard()); // Neither player has placed this season.
            var incomplete = board.Single(row => row.Username == noFact.Username);
            Assert.Null(incomplete.IntervalSevenDelta);
            Assert.True(incomplete.IntervalSevenIncomplete);
            Assert.Equal("未记录", incomplete.DisplayValue);
            Assert.True(incomplete.Rank > player.Rank);
            Assert.Equal("本赛季未选择", incomplete.Faction);
            Assert.Single(store.RankedIntervalLeaderboard(source, "7d", "order"));

            var voidAction = new L12RankedIntegrityActionInput("window-current-void", "confirmed",
                [currentId], [], null, "已核对服务器排位结算与对局证据。", "排除该场异常对局。");
            var preview = store.PreviewRankedIntegrityAction(admin, voidAction);
            Assert.True(preview.CanConfirm, string.Join(" | ", preview.BlockingReasons));
            store.ConfirmRankedIntegrityAction(admin, voidAction, preview.Revision,
                new L12AdminAuditContext("window-current-void"));
            Assert.Equal("voided", store.RankedSettlement(currentId, first.Id)!.RewardStatus);
            var afterVoid = store.RankedIntervalLeaderboard(source, "7d")
                .Single(row => row.Username == first.Username);
            Assert.Equal(5, afterVoid.Wins);
            Assert.Equal(Enumerable.Range(0, 5).Sum(index =>
                store.RankedSettlement($"prior-season-{index}", first.Id)!.Delta), afterVoid.IntervalSevenDelta);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void NullStartUsesCutoverForLaterSeasonWithoutTruncatingInitialSeason()
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-ranking-null-start-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var masters = catalog.PresetDecks.Select(deck => deck.MasterId).Distinct().Take(2).ToArray();
            Assert.Equal(2, masters.Length);
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
                officialCards: catalog.Cards);
            var admin = store.Login("Admin", "L12master").Account!;
            Assert.Null(store.OperationsConfig(admin).Config.Season.StartsAt);
            var priorAt = DateTimeOffset.UtcNow.AddDays(-2);
            L12RankingMatch Match(string id, DateTimeOffset at) => new(id, "first", "second",
                at.ToString("O"), at.ToString("O"), 0, "", "", 0, masters[0], masters[1]);
            var prior = Match("initial-season-prior-to-definition-activation", priorAt);
            Assert.Equal(1, store.RankedAnalytics([prior], "season").Summary.Matches);

            var seasons = store.SeasonCatalog(admin);
            var draft = store.UpdateSeasonDraft(admin, seasons.Next!.DefinitionId,
                new L12SeasonDefinitionDraft("S02", "第二赛季", null, null, seasons.Next.Configuration),
                seasons.Next.Revision, "test null-start season cutover",
                new L12AdminAuditContext("ranked-null-start-draft"));
            store.ActivateSeason(admin, draft.DefinitionId, seasons.Current.Revision, draft.Revision,
                "test null-start season cutover", new L12RankedSeasonCutoverReadiness(seasons.Current.SeasonId,
                    0, 0, 0, 0), new L12AdminAuditContext("ranked-null-start-activate"));
            Assert.Null(store.OperationsConfig(admin).Config.Season.StartsAt);
            var current = Match("current-season-after-activation", DateTimeOffset.UtcNow);

            Assert.Equal(1, store.RankedAnalytics([prior, current], "season").Summary.Matches);
            Assert.Equal(2, store.RankedAnalytics([prior, current], "7d").Summary.Matches);
            Assert.Equal(2, store.RankedAnalytics([prior, current], "30d").Summary.Matches);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void RollingRangesCrossSeasonBoundaryButSeasonRemainsCurrentOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), "l12-ranking-range-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var masters = catalog.PresetDecks.Select(deck => deck.MasterId).Distinct().Take(2).ToArray();
            Assert.Equal(2, masters.Length);
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
                officialCards: catalog.Cards);
            var admin = store.Login("Admin", "L12master").Account!;
            var first = store.Register("rangeone", "password-123").Account!;
            var second = store.Register("rangetwo", "password-123").Account!;
            var disabled = store.Register("rangedead", "password-123").Account!;
            store.SetAccountDisabled(admin, disabled.Id, true, "test excluded player",
                new L12AdminAuditContext("ranked-analytics-disabled"), true);
            var operations = store.OperationsConfig(admin);
            var now = DateTimeOffset.UtcNow;
            store.ApplyOperationsConfig(admin, operations.Config with
            {
                Season = operations.Config.Season with { StartsAt = now.AddDays(-1), EndsAt = now.AddDays(60) },
            }, operations.Version, "test rolling analytics season boundary",
                new L12AdminAuditContext("ranked-analytics-range", RequestMethod: "TEST", RequestPath: "/test"));

            L12RankingMatch Match(string id, double daysAgo, string? accountId0 = null) => new(id, "player zero", "player one",
                now.AddDays(-daysAgo).AddMinutes(-12).ToString("O"), now.AddDays(-daysAgo).ToString("O"),
                0, "", "", 0, masters[0], masters[1], accountId0 ?? first.Id, second.Id);
            var source = new[]
            {
                Match("current-season", .5),
                Match("previous-season-seven-days", 2),
                Match("previous-season-thirty-days", 20),
                Match("outside-thirty-days", 40),
                Match("future-match", -1),
                Match("disabled-participant", .25, disabled.Id),
            };

            var seven = store.RankedAnalytics(source, "7d", now);
            Assert.Equal(2, seven.Summary.Matches);
            Assert.Equal(now.AddDays(-7), seven.FromUtc);
            Assert.Equal(now, seven.UntilUtc);
            Assert.Null(seven.SeasonId);
            Assert.Null(seven.SeasonName);
            Assert.Equal(2, seven.Masters.Single(row => row.MasterId == masters[0]).Games);
            Assert.Equal(2, seven.Matchups.Single(row => row.MasterId == masters[0]
                && row.OpponentMasterId == masters[1]).Games);

            var thirty = store.RankedAnalytics(source, "30d", now);
            Assert.Equal(3, thirty.Summary.Matches);
            Assert.Equal(now.AddDays(-30), thirty.FromUtc);
            Assert.Equal(now, thirty.UntilUtc);
            Assert.Equal(3, thirty.Masters.Single(row => row.MasterId == masters[0]).Games);

            var season = store.RankedAnalytics(source, "season", now);
            Assert.Equal(1, season.Summary.Matches);
            Assert.Equal(now.AddDays(-1), season.FromUtc);
            Assert.Equal(now, season.UntilUtc);
            Assert.Equal(operations.Config.Season.Id, season.SeasonId);
            Assert.Equal(operations.Config.Season.Name, season.SeasonName);
            Assert.Equal(1, store.RankedAnalytics(source, "unexpected").Summary.Matches);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }
}
