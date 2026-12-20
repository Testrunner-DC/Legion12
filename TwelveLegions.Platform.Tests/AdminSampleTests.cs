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

    private static void AssertSampleDecks(JsonElement decks, L12Catalog catalog)
    {
        Assert.Equal(24, decks.GetArrayLength());
        var byName = decks.EnumerateArray().ToDictionary(row => row.GetProperty("name").GetString()!);
        for (var i = 0; i < 24; i++)
        {
            var template = catalog.DeckAt(i % 6);
            var row = byName[$"[验收] {template.Name} · {i + 1:00}"];
            Assert.Equal(template.MasterId, row.GetProperty("masterId").GetString());
            Assert.Equal(i < 12, row.GetProperty("published").GetBoolean());
            Assert.Equal(i == 23 ? 0 : template.CardIds.Count, row.GetProperty("count").GetInt32());
        }
    }

    [Fact]
    public async Task SampleDeckCountsDistinguishInvalidReferencesFromAnEmptyMainDeck()
    {
        var catalog = Catalog();
        await using var data = await AdminSampleData.CreateAsync(catalog, new DateOnly(2026, 12, 12));
        var store = data.Platform;
        var expansions = new List<string>();
        store.DeckPayloadExpansionObserver = expansions.Add;
        JsonElement Read() => JsonSerializer.SerializeToElement(store.SampleDecks(), JsonSerializerOptions.Web);
        AssertSampleDecks(Read(), catalog);

        // Inject faults only into this disposable generation. Deck 07 shares 01's
        // payload and must still be counted when 01 references a different master.
        var state = typeof(L12PlatformStore).GetProperty("_data",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(store)!;
        var rows = ((System.Collections.IEnumerable)state.GetType().GetProperty("Decks")!.GetValue(state)!).Cast<object>().ToArray();
        var hash = rows[0].GetType().GetProperty("PayloadHash")!;
        hash.SetValue(rows[0], hash.GetValue(rows[1]));
        hash.SetValue(rows[2], "missing-reference");
        // The same master with an empty body still cannot satisfy the full
        // body's hash. Reject the substituted body without affecting row 24.
        var bodies = (System.Collections.IDictionary)state.GetType().GetProperty("DeckPayloads")!.GetValue(state)!;
        bodies[hash.GetValue(rows[5])!] = bodies[hash.GetValue(rows[23])!];
        var result = Read().EnumerateArray().ToDictionary(row => row.GetProperty("name").GetString()!);
        JsonElement Count(int i) => result[$"[验收] {catalog.DeckAt(i % 6).Name} · {i + 1:00}"].GetProperty("count");
        Assert.Equal(JsonValueKind.Null, Count(0).ValueKind);
        Assert.Equal(JsonValueKind.Null, Count(2).ValueKind);
        Assert.Equal(catalog.DeckAt(1).CardIds.Count, Count(1).GetInt32());
        Assert.Equal(catalog.DeckAt(0).CardIds.Count, Count(6).GetInt32());
        Assert.Equal(JsonValueKind.Null, Count(5).ValueKind);
        Assert.Equal(0, Count(23).GetInt32());
        Assert.Empty(expansions);
    }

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
            // Fixture clock is 16:xx UTC. The latest Beijing 05:00 was 21:00 UTC yesterday.
            var today = new DateTimeOffset(AdminSampleData.Start(until,7,4).UtcDateTime.Date, TimeSpan.Zero).AddDays(-1);
            var slot = today.AddHours(21);
            var beijing = slot.ToOffset(TimeSpan.FromHours(8));
            Assert.Equal(5,beijing.Hour);
            Assert.Equal(slot.AddDays(-1),MatchRecorder.BalanceSlot(beijing.AddSeconds(-1)));
            Assert.Equal(slot,MatchRecorder.BalanceSlot(beijing));
            Assert.Equal(slot,MatchRecorder.BalanceSlot(beijing.AddHours(3)));
            Assert.Equal(slot,MatchRecorder.BalanceSlot(beijing.AddHours(15)));
            Assert.Equal(slot.AddDays(1),MatchRecorder.BalanceSlot(beijing.AddDays(1)));
            Assert.Equal(TimeSpan.FromSeconds(1),MatchRecorder.BalanceWakeDelay(beijing.AddSeconds(-1),TimeSpan.FromMinutes(5)));
            var excluded = data.Platform.ReadCommittedStatisticsExclusions();
            var midnight = slot.AddHours(-5);
            Assert.Equal(0, midnight.ToOffset(TimeSpan.FromHours(8)).Hour);
            var prepared = q with { FromUtc=midnight.AddDays(-30), ToUtc=midnight, MinimumSampleSize=10,
                ExcludedMatchIds=excluded.MatchIds.ToArray(), ExcludedAccountIds=excluded.AccountIds.ToArray() };
            Task<object> GetReport(L12CardAnalyticsQuery query) =>
                recorder.ReadBalanceAsync(query, default, new CardAnalyticsRequestTiming(), true);
            var pending = await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() => GetReport(prepared));
            Assert.Equal("balance_preparing", pending.Code);
            await recorder.PrepareBalanceWindowsAsync(data.Platform,slot.AddSeconds(-1),default);
            var previous = JsonSerializer.SerializeToElement(await recorder.ReadBalanceAsync(prepared,default,new(),true,latest:true));
            Assert.True(previous.GetProperty("Previous").GetBoolean());
            Assert.Equal(today.AddDays(-1).ToString("yyyy-MM-dd"),previous.GetProperty("Through").GetString());
            var oldStamp = previous.GetProperty("Snapshot").GetString();
            await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() => GetReport(prepared));
            var clock = Stopwatch.StartNew();
            await recorder.PrepareBalanceWindowsAsync(data.Platform, slot, default);
            var elapsed = clock.ElapsedMilliseconds;
            var hit = new CardAnalyticsRequestTiming();
            var view = await recorder.ReadBalanceAsync(prepared, default, hit, true);
            Assert.True(hit.CacheHit);
            var json = JsonSerializer.SerializeToElement(view);
            Assert.True(json.GetProperty("Scheduled").GetBoolean());
            Assert.Equal(120, json.GetProperty("Environment").GetProperty("Matches").GetInt32());
            var stamp = json.GetProperty("Snapshot").GetString();
            var weekView = JsonSerializer.SerializeToElement(await GetReport(prepared with {FromUtc=midnight.AddDays(-7)}));
            Assert.Equal(28, weekView.GetProperty("Environment").GetProperty("Matches").GetInt32());
            var next = await recorder.ReadBalanceAsync(prepared, default, hit, true, "all", 2, stamp);
            Assert.InRange(JsonSerializer.SerializeToElement(next).GetProperty("Items").GetArrayLength(),1,12);
            async Task<JsonElement> Study(string group) => JsonSerializer.SerializeToElement(
                await recorder.ReadBalanceAsync(prepared,default,hit,true,group,1,stamp));
            var study = await Study("research");
            Assert.Equal(120,study.GetProperty("Tempo").GetProperty("Matches").GetInt32());
            Assert.Equal(240,study.GetProperty("Masters").EnumerateArray().Sum(m=>m.GetProperty("Score").GetProperty("N").GetInt32()));
            var topMaster = study.GetProperty("Masters")[0];
            var source = await Study("source:"+topMaster.GetProperty("MasterId").GetString());
            Assert.NotEmpty(source.GetProperty("Core").EnumerateArray());
            Assert.Equal(topMaster.GetProperty("Score").GetProperty("N").GetInt32(),
                topMaster.GetProperty("Head").GetProperty("N").GetInt32()+topMaster.GetProperty("Rest").GetProperty("N").GetInt32());
            Assert.DoesNotContain("AccountId",source.GetRawText());
            Assert.DoesNotContain("MatchId",study.GetRawText());
            foreach(var section in new[]{"builds","card-trends","combinations"})
                Assert.InRange((await Study(section)).GetProperty("Items").GetArrayLength(),0,10);
            foreach (var section in new[]{"builds","card-trends","combinations"})
            {
                var original = await Study(section);
                var total = original.GetProperty("Total").GetInt32();
                var counts = new List<int>();
                for (var i=1;i<=Math.Max(1,(total+9)/10);i++)
                {
                    var slice = JsonSerializer.SerializeToElement(await recorder.ReadBalanceAsync(
                        prepared with {Sort="samples",Direction="asc"},default,hit,true,section,i,stamp));
                    foreach (var row in slice.GetProperty("Items").EnumerateArray())
                    {
                        var score = section switch {
                            "builds" => row.GetProperty("Score"),
                            "combinations" => row.GetProperty("Pair").GetProperty("Both"),
                            _ => row
                        };
                        counts.Add(score.GetProperty("N").GetInt32());
                    }
                }
                Assert.Equal(total,counts.Count);
                Assert.Equal(counts.Order(),counts);
                Assert.Equal(original.GetRawText(),(await Study(section)).GetRawText());
            }
            Assert.Null(MatchRecorder.CombinationGap(30,(30,30),(29,5),(30,10),(30,10)));
            Assert.Equal(.2,MatchRecorder.CombinationGap(30,(30,24),(30,18),(30,10),(30,10))!.Value,5);
            await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
                recorder.ReadBalanceAsync(prepared,default,hit,true,"research",1,"old"));
            log.WriteLine($"BAL-1216 studyBytes={JsonSerializer.SerializeToUtf8Bytes(study).Length} sourceBytes={JsonSerializer.SerializeToUtf8Bytes(source).Length}");
            var size = JsonSerializer.SerializeToUtf8Bytes(view).Length;
            log.WriteLine($"BAL-1216 prepareBothMs={elapsed} summaryBytes={size} cardPageBytes={JsonSerializer.SerializeToUtf8Bytes(next).Length}");
            Assert.InRange(size,1,32768);
            await recorder.PrepareBalanceWindowsAsync(data.Platform,slot.AddMinutes(5),default);
            Assert.Equal(stamp,JsonSerializer.SerializeToElement(await GetReport(prepared)).GetProperty("Snapshot").GetString());
            await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
                recorder.ReadBalanceAsync(prepared,default,hit,true,"all",2,"old"));
            await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
                GetReport(prepared with { ExcludedMatchIds=["additional"] }));
            await recorder.PrepareBalanceWindowsAsync(data.Platform,slot.AddHours(15),default);
            var latest = JsonSerializer.SerializeToElement(await recorder.ReadBalanceAsync(prepared,default,new(),true,latest:true));
            Assert.Equal(stamp,latest.GetProperty("Snapshot").GetString());
            Assert.False(latest.GetProperty("Previous").GetBoolean());
            Assert.Equal(today.ToString("yyyy-MM-dd"),latest.GetProperty("Through").GetString());
            Assert.NotEqual(oldStamp,stamp);
            await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
                recorder.ReadBalanceAsync(prepared,default,hit,true,"research",1,oldStamp));
            var liveEpoch = recorder.AnalyticsCacheEpoch;
            var frozenEpoch = recorder.CardJobEpoch(true);
            var frozen = await recorder.ExecuteCardAnalyticsAsync<string>("frozen-window",frozenEpoch,default,new(),
                execution =>
                {
                    recorder.InvalidateLiveAnalyticsCache();
                    execution.Check();
                    return "completed";
                },cacheResult:false,scheduled:true);
            Assert.Equal("completed",frozen);
            Assert.NotEqual(liveEpoch,recorder.AnalyticsCacheEpoch);
            Assert.Equal(frozenEpoch,recorder.CardJobEpoch(true));
            await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
                recorder.ExecuteCardAnalyticsAsync<string>("frozen-window",liveEpoch,default,new(),_=>"stale"));
            Assert.Equal(stamp,JsonSerializer.SerializeToElement(await GetReport(prepared)).GetProperty("Snapshot").GetString());
            Assert.Equal(new[]{5,15,45,120,120},Enumerable.Range(1,5)
                .Select(i=>(int)MatchRecorder.BalanceRetryDelay(i).TotalMinutes).ToArray());
            recorder.InvalidateAnalyticsCache();
            Assert.NotEqual(frozenEpoch,recorder.CardJobEpoch(true));
            await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
                recorder.ExecuteCardAnalyticsAsync<string>("frozen-window",frozenEpoch,default,new(),_=>"stale",
                    cacheResult:false,scheduled:true));
            await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() => GetReport(prepared));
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
            var balancePath = Sample("analytics/cards") + window + "&view=balance&minimumSample=10";
            var snapshot = await client.GetFromJsonAsync<JsonElement>(balancePath + "&limit=1&page=3");
            var pool = snapshot.GetProperty("cards").EnumerateArray().ToArray();
            Assert.True(snapshot.GetProperty("total").GetInt32() > 20);
            Assert.True(pool.Length <= 5);
            var full = await client.GetFromJsonAsync<JsonElement>(balancePath + "&group=all&slice=2");
            Assert.Equal(2, full.GetProperty("page").GetInt32());
            Assert.InRange(full.GetProperty("items").GetArrayLength(), 1, 12);
            Assert.Equal(snapshot.GetProperty("total").GetInt32(), full.GetProperty("total").GetInt32());
            Assert.Equal(82, snapshot.GetProperty("environment").GetProperty("firstWins").GetInt32());
            Assert.Equal(240, snapshot.GetProperty("environment").GetProperty("samples").GetInt32());
            var focus = pool.Single(row => row.GetProperty("cardId").GetString() == metadata.GetProperty("card").GetString());
            Assert.Equal(70, focus.GetProperty("sampleSize").GetInt32());
            Assert.Equal(0.342857, focus.GetProperty("inHandWinRateDelta").GetDouble(), 6);
            Assert.Equal(0, focus.GetProperty("compared").GetInt32());
            Assert.False(focus.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Number);
            var matchup = snapshot.GetProperty("matchups").EnumerateArray().Single(row =>
                row.GetProperty("masterId").GetString() == catalog.DeckAt(0).MasterId &&
                row.GetProperty("opponentMasterId").GetString() == catalog.DeckAt(1).MasterId);
            Assert.Equal(50, matchup.GetProperty("samples").GetInt32());
            Assert.Equal(34, matchup.GetProperty("wins").GetInt32());
            var filtered = await client.GetFromJsonAsync<JsonElement>(balancePath + "&excludeOutcomes=surrender");
            Assert.Equal(117, filtered.GetProperty("environment").GetProperty("matches").GetInt32());
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(balancePath + "&search=A")).StatusCode);
            Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>("/api/admin/matches")).GetProperty("total").GetInt32());
            Assert.Equal(320, (await client.GetFromJsonAsync<JsonElement>(Sample("matches"))).GetProperty("total").GetInt32());
            async Task CheckDecksAsync() =>
                AssertSampleDecks(await client.GetFromJsonAsync<JsonElement>(Sample("sample-decks")), catalog);
            await CheckDecksAsync();
            foreach (var path in new[] { "accounts/query", "bugs/query", "articles",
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
            await CheckDecksAsync();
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
            await CheckDecksAsync();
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
