using Microsoft.Data.Sqlite;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace GrandUMI.Tests;

[Collection("Platform environment")]
public sealed class RankedReconciliationIndexTests
{
    [Fact]
    public async Task FullCutoverVerifiesBothLedgersAndOnlyClearsExistingErrors()
    {
        const int count = 11032;
        var root = Directory.CreateTempSubdirectory("ranked-cutover-").FullName;
        try
        {
            var now = DateTimeOffset.UtcNow;
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
                officialCards: catalog.Cards);
            var data = typeof(L12PlatformStore).GetProperty("_data", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(store)!;
            void Fill(string name, object rows)
            {
                var property = data.GetType().GetProperty(name)!;
                property.SetValue(data, JsonSerializer.Deserialize(JsonSerializer.SerializeToUtf8Bytes(rows),
                    property.PropertyType));
            }

            var ids = Enumerable.Range(0, count).Select(i => $"game{i:D5}").ToArray();
            var audits = ids.Select(id => new { MatchId = id.ToUpperInvariant(), SeasonId = "S01",
                FirstAccountId = "a", SecondAccountId = "b", FirstMasterId = "m1", SecondMasterId = "m2",
                Winner = 0, DurationMs = 60000, MeaningfulCommandCount = 1, ConclusionKind = "victory",
                FirstNetworkFingerprint = "", SecondNetworkFingerprint = "" }).ToArray();
            Fill("RankedIntegrityAudits", audits);
            Fill("RankedSettlements", ids.SelectMany(id => new[] {
                new { MatchId = id, AccountId = "a", Won = true, Outcome = "win" },
                new { MatchId = id, AccountId = "b", Won = false, Outcome = "loss" } }));
            var db = Path.Combine(root, "matches.db");
            await using var recorder = new MatchRecorder(db, () => now);
            await recorder.InitializeAsync();
            await using var connection = new SqliteConnection($"Data Source={db};Pooling=False");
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
                    var payload = JsonSerializer.Serialize(new L12RankedSettlementEnvelope(2, id, "a", "b",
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
            var rows = await recorder.ListRankedSettlementReconciliationAsync();
            Assert.Equal(count, rows.Count);
            Assert.True(rows[0].HasRecordedError);
            Assert.Equal(count - 1, store.VerifyCleanRankedHistory(rows).Count);
            var rooms = new L12RoomManager(catalog, recorder, store, () => now);
            Assert.True(await rooms.ExecuteRankedSeasonCutoverAsync(result => result.Ready));
            Assert.True(await rooms.ExecuteRankedSeasonCutoverAsync(result => result.Ready));
            check.CommandText = "SELECT group_concat(id) FROM observed";
            Assert.Equal(ids[0], check.ExecuteScalar());
            var entry = rows[1];
            Assert.Empty(store.VerifyCleanRankedHistory([entry, entry with { MatchId = entry.MatchId.ToUpperInvariant() }]));
            Assert.Empty(store.VerifyCleanRankedHistory([entry with { Status = "pending" }]));
            Assert.Empty(store.VerifyCleanRankedHistory([entry with { LoadError = "bad hash" }]));
            Assert.Empty(store.VerifyCleanRankedHistory([entry with { Payload = entry.Payload! with { Winner = 1 } }]));
            Fill("RankedIntegrityAudits", new[] { audits[1], audits[1] });
            Assert.Empty(store.VerifyCleanRankedHistory([entry, rows[2]]));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }
}
