using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AdminSampleTests(ITestOutputHelper log)
{
    private static L12Catalog Catalog() =>
        L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));

    [Fact]
    public async Task FixedAnswersUseActualQueryAndReplayPaths()
    {
        var catalog = Catalog();
        var until = new DateOnly(2026, 12, 12);
        var before = GC.GetTotalMemory(false);
        var started = Stopwatch.StartNew();
        string root;
        await using (var data = await AdminSampleData.CreateAsync(catalog, until))
        {
            root = data.DirectoryPath;
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(p => new FileInfo(p)).ToArray();
            var bytes = files.Sum(f => f.Length);
            log.WriteLine($"seconds={started.Elapsed.TotalSeconds} managedDelta={GC.GetTotalMemory(false)-before} bytes={bytes}");
            foreach (var file in files) log.WriteLine($"{file.Name} {file.Length}");
            Assert.InRange(bytes, 1, 16 * 1024 * 1024);
            Assert.Equal(60, data.Platform.Accounts().Count);
            Assert.Equal(24, data.Platform.Bugs(null).Count);
            Assert.Equal(6, data.Platform.UsernameChangeRequests("pending").Count);
            var recorder = data.Matches;
            var q = new L12CardAnalyticsQuery(FromUtc: DateTimeOffset.Parse("2026-11-13T00:00:00Z"),
                ToUtc: DateTimeOffset.Parse("2026-12-12T23:59:59Z"),
                MinimumSampleSize: 10, EffectVersion: recorder.CurrentAnalyticsEffectVersion);
            var global = await recorder.ReadGlobalAnalyticsAsync(until.AddDays(-59), until, data.Platform.Accounts());
            Assert.Equal(240, global.Days.Sum(d => d.Participation!.Ranked.Matches));
            Assert.Equal(60, global.Days.Sum(d => d.Participation!.Tournament.Matches));
            Assert.All(global.Days, d => Assert.True(d.PageViews > 0 && d.DailyActiveUsers > 0));
            var now = await recorder.ReadMasterAnalyticsAsync(q);
            var last = await recorder.ReadMasterAnalyticsAsync(q with
            { FromUtc = q.FromUtc!.Value.AddDays(-30), ToUtc = q.ToUtc!.Value.AddDays(-30) });
            var target = catalog.DeckAt(4).MasterId;
            Assert.Equal(30, now.Items.Single(m => m.MasterId == target).ParticipantSamples);
            Assert.Equal(24, last.Items.Single(m => m.MasterId == target).ParticipantSamples);
            var comparable = catalog.DeckAt(3).MasterId;
            Assert.Equal(60, now.Items.Single(m => m.MasterId == comparable).ParticipantSamples);
            Assert.Equal(54, last.Items.Single(m => m.MasterId == comparable).ParticipantSamples);
            Assert.Equal(2, now.Items.Single(m => m.MasterId == catalog.DeckAt(5).MasterId).Wins);
            var week = await recorder.ReadMasterAnalyticsAsync(q with { FromUtc = q.FromUtc.Value.AddDays(23) });
            Assert.Equal(28, week.Environment!.Matches);
            Assert.Equal(7, week.Environment.ActiveDays);
            var detail = Assert.IsType<L12CardAnalyticsDetail>(await recorder.GetCardAnalyticsAsync(data.Card, q));
            Assert.Equal(120, detail.VersionScope!.Environment.Matches);
            Assert.Equal(240, detail.VersionScope.Environment.Samples);
            Assert.Equal(70, detail.Summary.SampleSize);
            Assert.Equal(35, detail.Summary.GihSamples);
            Assert.Equal(28, detail.Summary.GihWins);
            Assert.Equal(35, detail.Summary.GnsSamples);
            Assert.Equal(16, detail.Summary.GnsWins);
            Assert.Equal(60, detail.VersionScope.Carrying!.Matches);
            var excluding = await recorder.ListCardAnalyticsAsync(q with { ExcludeOutcomes = "surrender" });
            Assert.Equal(117, excluding.Summary.VersionScope!.Environment.Matches);
            for (var d = 0; d < 8; d++)
            {
                var id = AdminSampleData.Match(d, 4);
                var archive = await recorder.GetAdminMatchAsync(id, true);
                Assert.NotNull(archive);
                var recovered = await recorder.LoadJournalEngineAsync(id);
                Assert.NotNull(recovered);
                Assert.Equal(L12Phase.GameOver, recovered.Engine.State.Phase);
            }
        }
        Assert.False(Directory.Exists(root));
    }
    [Fact]
    public async Task SampleRoutesRequireCurrentGenerationAndNeverMutateTheLiveStore()
    {
        var previousHost = Environment.GetEnvironmentVariable("L12_LISTEN_HOST");
        var root = Directory.CreateTempSubdirectory("af-");
        try
        {
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
            var catalog = Catalog();
            await using var recorder = new MatchRecorder(Path.Combine(root.FullName, "matches.db"));
            await recorder.InitializeAsync();
            var store = new L12PlatformStore(Path.Combine(root.FullName, "platform.json"), catalog.PresetDecks);
            await using var server = new L12WebSocketServer(new L12RoomManager(catalog, recorder, store), recorder, store, catalog);
            await server.PrepareAdminSamplesAsync(true, "acceptance-v2");
            await server.StartAsync(0);
            using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(server.Addresses)) };
            const string info = "/api/admin/sample-info";
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(info)).StatusCode);
            var user = store.Register("sampleqa", "sample-local-test");
            Assert.True(user.Success, user.Message);
            Assert.NotNull(user.Token);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.Token!);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(info)).StatusCode);
            var admin = store.Login("Admin", "L12master");
            Assert.True(admin.Success, admin.Message);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token!);
            var metadata = await client.GetFromJsonAsync<JsonElement>(info);
            var revision = metadata.GetProperty("revision").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.Token!);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(
                $"/api/sample-view/tournaments?sampleRevision={revision}")).StatusCode);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token!);
            var day = metadata.GetProperty("until").GetDateTime();
            string Sample(string path) => $"/api/sample-view/admin/{path}?sampleRevision={revision}";
            var window = $"&from={day.AddDays(-29):yyyy-MM-dd}T00:00:00Z&to={day:yyyy-MM-dd}";
            var data = await client.GetFromJsonAsync<JsonElement>(Sample("analytics/masters") + window);
            Assert.Equal(120, data.GetProperty("environment").GetProperty("matches").GetInt32());
            var cards = await client.GetFromJsonAsync<JsonElement>(
                Sample("analytics/cards/" + metadata.GetProperty("card").GetString()) + window);
            Assert.Equal(35, cards.GetProperty("summary").GetProperty("gihSamples").GetInt32());
            Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>("/api/admin/matches")).GetProperty("total").GetInt32());
            Assert.Equal(320, (await client.GetFromJsonAsync<JsonElement>(Sample("matches"))).GetProperty("total").GetInt32());
            foreach (var path in new[] { "accounts/query", "bugs/query", "articles", "sample-decks",
                "audit", "seasons", "alternate-art-grants/search", "match-governance/draw-requests" })
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Sample(path))).StatusCode);
            var summary = await client.GetFromJsonAsync<JsonElement>(Sample("workbench/summary"));
            Assert.Empty(summary.GetProperty("anomalies").EnumerateArray());
            Assert.Contains(summary.GetProperty("pending").EnumerateArray(),
                item => item.GetProperty("id").GetString() == "renames" && item.GetProperty("count").GetInt32() == 6);
            // The sample summary is allowed. The adjacent live participation report must stay out of the sample.
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(
                $"/api/sample-view/tournaments/summaries?sampleRevision={revision}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(
                $"/api/sample-view/tournaments/participation-report?sampleRevision={revision}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Sample("server-storage"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(Sample("accounts/sample-player-01/status"),
                new { disabled = true })).StatusCode);
            const string request = "username-change-requests/sample-name-00/review";
            using var changed = await client.PostAsJsonAsync(Sample(request), new { approve = true });
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            var pending = Sample("username-change-requests") + "&status=pending";
            Assert.Equal(5, (await client.GetFromJsonAsync<JsonElement>(pending)).GetArrayLength());
            Assert.Empty(store.UsernameChangeRequests("pending"));
            Assert.Null(store.Account("sample-player-01"));
            const string reset = "/api/admin/sample-reset";
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(reset, null)).StatusCode);
            client.DefaultRequestHeaders.IfMatch.Add(new EntityTagHeaderValue($"\"{revision}\""));
            using var restored = await client.PostAsync(reset, null);
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.GetAsync(pending)).StatusCode);
            revision = (await restored.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetString();
            Assert.Equal(6, (await client.GetFromJsonAsync<JsonElement>(Sample("username-change-requests")
                + "&status=pending")).GetArrayLength());
            Assert.Equal(2, store.Accounts().Count);
        }
        finally
        {
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", previousHost);
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            { DataSource = Path.Combine(root.FullName, "matches.db") }.ToString());
            Microsoft.Data.Sqlite.SqliteConnection.ClearPool(connection);
            root.Delete(true);
        }
    }
}
