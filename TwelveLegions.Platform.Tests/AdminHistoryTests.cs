using System.Collections;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;
using Fixture = TwelveLegions.Platform.Tests.AdminWorkbenchTimingTests.Fixture;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AdminHistoryTests(ITestOutputHelper output)
{
    private static async Task<JsonElement> Get(Fixture f, string path, HttpStatusCode expected = HttpStatusCode.OK,
        string? token = null)
    {
        using var request = f.Request(token ?? f.AdminToken);
        request.RequestUri = new Uri("/api/admin/" + path, UriKind.Relative);
        using var response = await f.Client.SendAsync(request);
        Assert.Equal(expected, response.StatusCode);
        if (expected != HttpStatusCode.OK) return default;
        return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());
    }

    private static async Task<string[]> Walk(Fixture f, string path, Action? insert = null)
    {
        var ids = new List<string>();
        string? after = null;
        do
        {
            var page = await Get(f, path + (after == null ? "" : "&after=" + Uri.EscapeDataString(after)));
            var items = page.GetProperty("items");
            Assert.InRange(items.GetArrayLength(), 1, 100);
            if (after is null)
            {
                Assert.Equal(50, items.GetArrayLength());
                insert?.Invoke();
            }
            ids.AddRange(items.EnumerateArray().Select(item => item.GetProperty("id").GetString()!));
            Assert.True(ids.Count <= 600);
            after = page.TryGetProperty("nextCursor", out var next) ? next.GetString() : null;
        } while (after != null);
        return ids.ToArray();
    }

    [Theory]
    [InlineData("MatchDrawRequests", "match-governance/draw-requests", 500)]
    [InlineData("PlayerMatchReports", "match-governance/player-reports", 500)]
    [InlineData("RankedIntegrityAudits", "ranked/integrity-audits", 200)]
    public async Task TiesAndConcurrentNewerRowsRespectExactMatchAcrossLegacyCaps(string name, string path, int cap)
    {
        await using var f = await Fixture.Create(false);
        var data = typeof(L12PlatformStore).GetProperty("_data", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(f.Store)!;
        var list = (IList)data.GetType().GetProperty(name)!.GetValue(data)!;
        var type = list.GetType().GetGenericArguments()[0];
        var time = DateTimeOffset.UtcNow;
        void Add(int i)
        {
            var row = Activator.CreateInstance(type)!;
            type.GetProperty("Id")!.SetValue(row, $"r{i:D4}");
            type.GetProperty("MatchId")!.SetValue(row, i == 0 ? "old" : "older");
            type.GetProperty(name == "MatchDrawRequests" ? "RequestedAt" : "CreatedAt")!.SetValue(row, time);
            list.Add(row);
        }
        for (var i = 0; i <= 500; i++) Add(i);
        Assert.Equal(cap, (await Get(f, path)).GetArrayLength());
        var ids = await Walk(f, path + "?paged=true", () => Add(501));
        Assert.Equal(Enumerable.Range(0, 501).Reverse().Select(i => $"r{i:D4}"), ids);
        Assert.Equal(100, (await Get(f, path + "?paged=true&limit=500")).GetProperty("items").GetArrayLength());
        var exact = await Get(f, path + "?paged=true&matchId=old");
        Assert.Equal("r0000", Assert.Single(exact.GetProperty("items").EnumerateArray()).GetProperty("id").GetString());
        await Get(f, path + "?paged=true&after=invalid", HttpStatusCode.BadRequest);
        await Get(f, path + "?paged=true", HttpStatusCode.Forbidden, f.PlayerToken);
    }

    [Fact]
    public async Task TargetRequiresTypedIdentityNotNameOrReasonAndSurvivesPaging()
    {
        await using var f = await Fixture.Create(false);
        SeedAudit(f.Store, 506);
        var dbSize = new FileInfo(f.Store.TransactionalStoragePath).Length;
        var before = f.Store.Version;
        var target = await Walk(f, "audit?paged=true&targetAccountId=B");
        Assert.Equal(Enumerable.Range(0, 502).Reverse().Select(i => $"wb-synthetic-{i:D5}"), target);
        var actor = await Get(f, "audit?paged=true&actorId=B");
        Assert.Equal("wb-synthetic-00000", Assert.Single(actor.GetProperty("items").EnumerateArray()).GetProperty("id").GetString());
        var record = await Get(f, "audit?paged=true&eventId=wb-synthetic-00001");
        Assert.Equal("A", Assert.Single(record.GetProperty("items").EnumerateArray()).GetProperty("actorId").GetString());
        Assert.Empty((await Get(f, "audit?paged=true&eventId=missing")).GetProperty("items").EnumerateArray());
        var observed = record.GetProperty("items")[0].GetProperty("createdAt").GetDateTimeOffset();
        var boundary = Uri.EscapeDataString(observed.ToString("O"));
        var exact = "audit?paged=true&targetAccountId=B&eventId=wb-synthetic-00001";
        Assert.Single((await Get(f, exact + "&fromUtc=" + boundary)).GetProperty("items").EnumerateArray());
        Assert.Empty((await Get(f, exact + "&untilUtc=" + boundary)).GetProperty("items").EnumerateArray());
        await Get(f, exact + "&fromUtc=" + boundary + "&untilUtc=" + boundary, HttpStatusCode.BadRequest);
        await Get(f, exact + "&fromUtc=" + boundary, HttpStatusCode.Unauthorized, f.RevokedToken);
        Assert.Equal(200, (await Get(f, "audit")).GetArrayLength());
        var summary = await Get(f, "workbench/summary");
        Assert.Contains(summary.GetProperty("anomalies").EnumerateArray(), x => x.GetProperty("path").GetString() == "/admin?runtime=1");
        Assert.All(summary.GetProperty("recentActivities").EnumerateArray(), x =>
            Assert.Equal("/admin/system/audit?eventId=" + x.GetProperty("id").GetString(), x.GetProperty("path").GetString()));
        Assert.Equal(before, f.Store.Version);
        Assert.Equal(dbSize, new FileInfo(f.Store.TransactionalStoragePath).Length);
        await Get(f, "audit?paged=true&targetAccountId=B", HttpStatusCode.Unauthorized, f.RevokedToken);
    }

    [System.Runtime.InteropServices.DllImport("e_sqlite3", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    private static extern long sqlite3_memory_highwater(int reset);

    [Fact]
    public async Task SparseTargetAndDeepPageMeasurements()
    {
        await using var f = await Fixture.Create(false);
        SeedAudit(f.Store, 20000);
        foreach (var target in new string?[] { null, "B" })
        {
            var first = f.Store.AuditPage(null, 50, null, null, null, null, null, target, null);
            Assert.True(L12HistoryKey.TryParse(first.NextCursor, out var after));
            for (var i = 0; i < 3; i++)
            {
                sqlite3_memory_highwater(1);
                var baseline = sqlite3_memory_highwater(0);
                var start = GC.GetAllocatedBytesForCurrentThread();
                var clock = Stopwatch.StartNew();
                var page = f.Store.AuditPage(null, 50, null, null, null, null, null, target, after);
                clock.Stop();
                var allocated = GC.GetAllocatedBytesForCurrentThread() - start;
                output.WriteLine($"target={target ?? "all"} ms={clock.Elapsed.TotalMilliseconds:F2} allocated={allocated} nativeDelta={sqlite3_memory_highwater(0) - baseline} json={JsonSerializer.SerializeToUtf8Bytes(page).Length}");
                Assert.Equal(50, page.Items.Count);
            }
        }
    }

    [Fact]
    public async Task ConfirmedAccountStatusUsesOneCommandAndNoAuditOnReadback()
    {
        await using var f = await Fixture.Create(false);
        var player = f.Store.AuthenticateToken(f.PlayerToken)!;
        using var db = new SqliteConnection($"Data Source={f.Store.TransactionalStoragePath};Mode=ReadOnly;Pooling=False");
        db.Open();
        long AuditCount()
        {
            using var query = db.CreateCommand();
            query.CommandText = "SELECT count(*) FROM admin_audit_events";
            return (long)query.ExecuteScalar()!;
        }

        var before = AuditCount();
        using var request = f.Request(f.AdminToken);
        request.Method = HttpMethod.Put;
        request.RequestUri = new Uri($"/api/admin/accounts/{player.Id}/status", UriKind.Relative);
        request.Content = System.Net.Http.Json.JsonContent.Create(new
        {
            disabled = true, reason = "reviewed in admin", expectedVersion = player.PermissionVersion,
            idempotencyKey = "account-status-admin-confirmation-01"
        });
        using var response = await f.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = AuditCount();
        var events = await Get(f, $"audit?paged=true&targetAccountId={player.Id}");
        var actions = events.GetProperty("items").EnumerateArray();
        Assert.Single(actions, row => row.GetProperty("action").GetString() == "account.status.set");
        Assert.Equal(after, AuditCount());
        Assert.True(f.Store.Account(player.Id)!.Disabled);
        output.WriteLine($"Existing account status audit rows: {after - before}, added by readback: {AuditCount() - after}");
    }

    private static void SeedAudit(L12PlatformStore store, int rows)
    {
        using var db = new SqliteConnection($"Data Source={store.TransactionalStoragePath};Pooling=False");
        db.Open();
        using var select = db.CreateCommand();
        select.CommandText = "SELECT payload_json FROM admin_audit_events ORDER BY created_utc DESC LIMIT 1;";
        var payload = JsonNode.Parse((string)select.ExecuteScalar()!)!.AsObject();
        using var tx = db.BeginTransaction();
        using var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = "INSERT INTO admin_audit_events VALUES($id,$created,$category,$outcome,$actor,$command,$correlation,$payload,$sha);";
        foreach (var name in new[] { "$id", "$created", "$category", "$outcome", "$actor", "$command", "$correlation", "$payload", "$sha" }) command.Parameters.AddWithValue(name, "");
        var now = DateTimeOffset.UtcNow.AddDays(-1);
        for (var i = 0; i < rows; i++)
        {
            payload["Id"] = $"wb-synthetic-{i:D5}";
            payload["CreatedAt"] = now.ToString("O");
            payload["ActorId"] = i == 0 ? "B" : "A";
            payload["ActorName"] = "same-name";
            payload["Reason"] = "B";
            payload["Category"] = i is 1 or 503 ? "command" : "account";
            payload["Action"] = i switch
            {
                0 => "username-self-change", 1 => "account.role.set", 502 => "role",
                503 => "unrelated", 504 => "logical-delete", _ => "ranked-ban-set"
            };
            payload["Target"] = i switch
            {
                0 or 502 => "B", 504 => "same-name", 505 => "account:BB",
                _ => i > 505 ? "account:C" : "account:B"
            };
            var body = payload.ToJsonString();
            command.Parameters["$id"].Value = payload["Id"]!.GetValue<string>();
            command.Parameters["$created"].Value = payload["CreatedAt"]!.GetValue<string>();
            foreach (var (parameter, field) in new[] { ("$category", "Category"), ("$outcome", "Outcome"), ("$actor", "ActorId"), ("$command", "CommandId"), ("$correlation", "CorrelationId") })
                command.Parameters[parameter].Value = (object?)payload[field]?.GetValue<string>() ?? DBNull.Value;
            command.Parameters["$payload"].Value = body;
            command.Parameters["$sha"].Value = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
            command.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
