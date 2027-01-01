using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class ResponseOutboxIsolationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidPreferenceBlocksOnlyItsOwnAccountUntilRepaired(bool conflictingOwner)
    {
        using var f = new RankedIdentityFixture();
        var a = f.CreateAccount("prefownera");
        var b = f.CreateAccount("prefownerb");
        var path = Path.Combine(Path.GetDirectoryName(f.Path)!, "preferences.db");
        var now = DateTimeOffset.UtcNow;
        await using var recorder = new MatchRecorder(path, () => now);
        await recorder.InitializeAsync();
        var manager = new L12RoomManager(f.Catalog, recorder, f.Store, () => now);
        await using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        await db.OpenAsync();

        async Task Store(int n, string owner, string payloadOwner, string mode, bool corrupt = false)
        {
            var envelope = new L12ResponsePreferenceOutboxEnvelope("op" + n, "test", n,
                payloadOwner, 0, mode, now);
            var json = JsonSerializer.Serialize(envelope);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
            using var insert = db.CreateCommand();
            insert.CommandText = """
                INSERT INTO response_preference_outbox(operation_id, match_id, journal_sequence, account_id,
                    player_index, payload_json, payload_hash, created_utc)
                VALUES ($op,'test',$seq,$owner,0,$body,$hash,$created)
                ON CONFLICT(operation_id) DO UPDATE SET payload_json=excluded.payload_json,payload_hash=excluded.payload_hash;
                """;
            insert.Parameters.AddWithValue("$op", envelope.OperationId);
            insert.Parameters.AddWithValue("$seq", n);
            insert.Parameters.AddWithValue("$owner", owner);
            insert.Parameters.AddWithValue("$body", corrupt ? "{" : json);
            insert.Parameters.AddWithValue("$hash", hash);
            insert.Parameters.AddWithValue("$created", now.ToString("O"));
            await insert.ExecuteNonQueryAsync();
        }

        await Store(1, a.Id, conflictingOwner ? b.Id : a.Id, L12GameEngine.ValidOnlyResponseMode, !conflictingOwner);
        await Store(2, a.Id, a.Id, L12GameEngine.DefaultResponseMode);
        await Store(3, b.Id, b.Id, L12GameEngine.ValidOnlyResponseMode);
        await manager.TickResponseWindowsAsync(now);
        Assert.Equal(L12GameEngine.ValidOnlyResponseMode, f.Store.ResponsePreference(b.Id));
        Assert.Empty(await recorder.ListPendingResponsePreferencesAsync(b.Id));
        var pending = await recorder.ListPendingResponsePreferencesAsync(a.Id);
        Assert.Equal(2, pending.Count);
        Assert.Null(pending[0].Payload);
        Assert.Equal(1, pending[0].Attempts);
        Assert.Equal(0, pending[1].Attempts);
        await manager.TickResponseWindowsAsync(now);
        Assert.Equal(1, (await recorder.ListPendingResponsePreferencesAsync(a.Id))[0].Attempts);
        await Store(1, a.Id, a.Id, L12GameEngine.ValidOnlyResponseMode);
        now = now.AddMinutes(2);
        await manager.TickResponseWindowsAsync(now);
        Assert.Empty(await recorder.ListPendingResponsePreferencesAsync());
        Assert.Equal(L12GameEngine.DefaultResponseMode, f.Store.ResponsePreference(a.Id));
        var version = f.Store.Version;
        await manager.TickResponseWindowsAsync(now);
        Assert.Equal(version, f.Store.Version);
    }
}
