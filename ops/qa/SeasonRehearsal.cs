using System.Text;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace GrandUMI.Tests;

// Imported only by the isolated large-season rehearsal. Reuse the ordinary test setup.
public sealed partial class SeasonAutomaticActivationTests
{
    [Fact]
    public async Task LargeLedgerRejectsExpiredOwnersAndCompletesBothStagesOnce()
    {
        var report = Environment.GetEnvironmentVariable("L12_SCALE_REPORT");
        Assert.True(Path.IsPathFullyQualified(report!) && !File.Exists(report));
        var root = TempRoot();
        try
        {
            var endsAt = new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.FromHours(8));
            var due = endsAt.AddHours(7);
            var (store, admin, catalog) = PrepareArmedStore(root, due, endsAt.AddMinutes(-10), currentEndsAt: endsAt);
            var expected = store.SeasonCatalog(admin, endsAt.AddMinutes(-1));
            var expectedGeneration = expected.Next!.ActivationPlan!.Generation;
            var a = store.Register("切换测试甲", "Password123!").Account!.Id;
            var b = store.Register("切换测试乙", "Password123!").Account!.Id;
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var state = typeof(L12PlatformStore).GetProperty("_data", flags)!.GetValue(store)!;
            const int count = 11032;
            void Fill(string name, object rows)
            {
                var property = state.GetType().GetProperty(name)!;
                property.SetValue(state, JsonSerializer.Deserialize(JsonSerializer.SerializeToUtf8Bytes(rows),
                    property.PropertyType));
            }

            var ids = Enumerable.Range(0, count).Select(i => $"game{i:D5}").ToArray();
            var audits = ids.Select(id => new { MatchId = id.ToUpperInvariant(), SeasonId = "S01",
                FirstAccountId = a, SecondAccountId = b, FirstMasterId = "m1", SecondMasterId = "m2",
                Winner = 0, DurationMs = 60000, MeaningfulCommandCount = 1, ConclusionKind = "victory",
                FirstNetworkFingerprint = "", SecondNetworkFingerprint = "" }).ToArray();
            Fill("RankedIntegrityAudits", audits);
            Fill("RankedSettlements", ids.SelectMany(id => new[] {
                new { MatchId = id, AccountId = a, Faction = "order", SeasonId = "S01", Won = true, Outcome = "win" },
                new { MatchId = id, AccountId = b, Faction = "chaos", SeasonId = "S01", Won = false, Outcome = "loss" } }));
            var content = (Dictionary<string, string>)state.GetType().GetProperty("Content")!.GetValue(state)!;
            var filler = new string('s', 65536);
            for (var i = 0; i < 2720; i++) content["probe-" + i] = filler;
            typeof(L12PlatformStore).GetMethod("Save", flags)!.Invoke(store, [true]);
            var path = Path.Combine(root, "platform.json");
            long bytes;
            using (var db = new SqliteConnection($"Data Source={Path.ChangeExtension(path,".db")};Mode=ReadOnly;Pooling=False"))
            {
                db.Open();
                using var read = db.CreateCommand();
                read.CommandText = "SELECT length(cast(snapshot_json as blob)) FROM platform_state WHERE singleton_id=1";
                bytes = Convert.ToInt64(read.ExecuteScalar());
                Assert.True(bytes >= 170L * 1024 * 1024, $"size={bytes}");
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var advance = TimeSpan.Zero;
            DateTimeOffset Now() => due + advance + clock.Elapsed;
            var now = endsAt;
            var matchDb = Path.Combine(root, "matches.db");
            await using var recorder = new MatchRecorder(matchDb, Now);
            await recorder.InitializeAsync();
            await using var connection = new SqliteConnection($"Data Source={matchDb};Pooling=False");
            await connection.OpenAsync();
            using (var tx = connection.BeginTransaction())
            using (var insert = connection.CreateCommand())
            {
                insert.Transaction = tx;
                insert.CommandText = """
                    INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                        started_utc,ended_utc,mode_id,season_id)
                    VALUES($id,'fixture',1,'a','b','d','d',$start,$end,'ranked','S01');
                    INSERT INTO ranked_settlement_outbox(match_id,payload_json,payload_hash,status,
                        created_utc,applied_utc,last_error)
                    VALUES($id,$payload,$hash,'applied',$end,$end,CASE WHEN $id='game00000' THEN 'retry' END);
                    """;
                insert.Parameters.AddWithValue("$start", now.AddMinutes(-1).ToString("O"));
                insert.Parameters.AddWithValue("$end", now.ToString("O"));
                var key = insert.Parameters.Add("$id", SqliteType.Text);
                var body = insert.Parameters.Add("$payload", SqliteType.Text);
                var hash = insert.Parameters.Add("$hash", SqliteType.Text);
                foreach (var id in ids)
                {
                    var payload = JsonSerializer.Serialize(new L12RankedSettlementEnvelope(2, id, a, b,
                        "m1", "m2", 0, now.AddMinutes(-1), now, 1, "victory", "", "", SeasonId: "S01"));
                    key.Value = id;
                    body.Value = payload;
                    hash.Value = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
                    insert.ExecuteNonQuery();
                }
                tx.Commit();
            }
            using var check = connection.CreateCommand();
            check.CommandText = """
                CREATE TABLE observed(id TEXT);
                CREATE TRIGGER wrote AFTER UPDATE OF last_error ON ranked_settlement_outbox
                BEGIN INSERT INTO observed VALUES(NEW.match_id); END;
                """;
            check.ExecuteNonQuery();
            var attempts = new List<object>();
            var reviews = 0;
            // Every attempt reloads the durable plan and uses a new worker. Advancing
            // the injected UTC clock is separate from measuring actual storage time.
            foreach (var stage in new[] { "finalize", "activate" })
            {
                foreach (var retry in new[] { false, true })
                {
                    store = new L12PlatformStore(path, catalog.PresetDecks, officialCards: catalog.Cards);
                    var rooms = new L12RoomManager(catalog, recorder, store, Now);
                    await using var server = new L12WebSocketServer(rooms, recorder, store, catalog,
                        seasonActivationUtcNow: Now);
                    var before = reviews;
                    rooms.RankedSeasonCutoverFinalCheckInjector = () =>
                    {
                        reviews++;
                        advance += TimeSpan.FromMinutes(7);
                        return Task.CompletedTask;
                    };
                    var start = clock.Elapsed;
                    var committed = stage == "finalize"
                        ? await server.RunSeasonFinalizationOnceAsync(Now())
                        : await server.RunSeasonActivationOnceAsync(Now());
                    var actualMs = (clock.Elapsed - start).TotalMilliseconds;
                    Assert.Equal(retry, committed);
                    Assert.Equal(before + 1, reviews);
                    var activated = retry && stage == "activate";
                    var view = store.SeasonCatalog(admin, Now());
                    Assert.Equal(activated ? 1 : 0, store.SeasonArchives(admin).Count);
                    if (!activated)
                        Assert.Equal(stage == "activate" || retry, view.Current.FinalizedAt is not null);
                    attempts.Add(new { stage, retry, committed, actualMs, activated });
                    if (activated)
                    {
                        Assert.False(await server.RunSeasonFinalizationOnceAsync(Now()));
                        Assert.False(await server.RunSeasonActivationOnceAsync(Now()));
                    }
                }
            }
            Assert.Equal(4, reviews);
            var reopened = new L12PlatformStore(path, catalog.PresetDecks, officialCards: catalog.Cards);
            var final = reopened.SeasonCatalog(admin, Now());
            Assert.Equal("S-auto", final.Current.SeasonId);
            Assert.Single(reopened.SeasonArchives(admin));
            var active = final.Current;
            var plan = active.ActivationPlan!;
            // Keep only the fields used by the independent observer. In particular
            // never write the admin catalog, disarm token, accounts or decks.
            var transition = new
            {
                previous = expected.Current.SeasonId, target = expected.Next.SeasonId,
                generation = expectedGeneration, scheduled = due,
                sample = new
                {
                    observedAt = Now(),
                    catalog = new
                    {
                        current = new
                        {
                            active.SeasonId, active.PreviousSeasonId, active.LifecycleStatus, active.ActivatedAt,
                            activationPlan = new { plan.Status, plan.Generation, plan.ScheduledAt, plan.CompletedAt,
                                plan.LeaseExpiresAt, plan.LastErrorCode }
                        },
                        archives = final.Archives.Select(archive =>
                            new { archive.SeasonId, archive.NextSeasonId, archive.ArchivedAt })
                    }
                }
            };
            check.CommandText = "SELECT group_concat(id) FROM observed";
            Assert.Equal(ids[0], check.ExecuteScalar());
            using var output = File.Open(report!, FileMode.CreateNew, FileAccess.Write);
            JsonSerializer.Serialize(output, new { bytes, count, reviews, attempts, archives = 1,
                reloaded = true, simulatedMinutesPerReview = 7, transition },
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        finally { Cleanup(root); }
    }
}
