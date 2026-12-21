using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class GlobalAnalyticsDateAndPeakTests
{
    [Theory]
    [InlineData(20, 8, 0)]
    [InlineData(20, 20, 0)]
    [InlineData(8, 20, 50)]
    [InlineData(0, -8, 0)]
    public async Task MinutePeakKeepsTheTimestampOfItsFirstMaximum(int first, int second, int seconds)
    {
        await using var fixture = await Fixture.CreateAsync();
        var initial = fixture.Now;
        await fixture.Recorder.RecordSiteActivityAsync(null, null, first);
        fixture.Now = initial.AddSeconds(50);
        await fixture.Recorder.RecordSiteActivityAsync(null, null, second);
        var report = await fixture.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 20), []);
        var day = Assert.Single(report.Days);
        Assert.Equal(Math.Max(0, Math.Max(first, second)), day.PeakOnline);
        Assert.Equal(initial.AddSeconds(seconds), DateTimeOffset.Parse(day.PeakOnlineAt!));
        fixture.Passed = true;
    }

    [Fact]
    public async Task PeakTimeAndExistingAggregatesSurviveRecorderReopen()
    {
        await using var fixture = await Fixture.CreateAsync();
        var first = fixture.Now;
        await fixture.Recorder.RecordSiteActivityAsync("returning", "/cards?private=ignored", 20);
        fixture.Now = first.AddSeconds(30);
        await fixture.Recorder.RecordSiteActivityAsync("returning", "/cards", 8);
        fixture.Now = first.AddMinutes(1);
        await fixture.Recorder.RecordSiteActivityAsync("returning", "/battle", 10);
        await fixture.Recorder.DisposeAsync();
        fixture.Recorder = new MatchRecorder(fixture.DatabasePath, () => fixture.Now);
        await fixture.Recorder.InitializeAsync();
        var report = await fixture.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 20),
            [new L12AccountView("returning", "synthetic", "player", first.AddDays(-10), true)]);
        var day = Assert.Single(report.Days);
        Assert.Equal(20, day.PeakOnline);
        Assert.Equal(first, DateTimeOffset.Parse(day.PeakOnlineAt!));
        Assert.Equal(15, day.AverageOnline);
        Assert.Equal(1, day.DailyActiveUsers);
        Assert.Equal(3, day.PageViews);
        fixture.Passed = true;
    }

    [Fact]
    public async Task PageViewsAndUniqueVisitorsStaySeparatePerAccountAndPath()
    {
        await using var fixture = await Fixture.CreateAsync();
        var first = fixture.Now;
        // 同一账号同一天同一页面看三次：浏览量 3，独立访客 1。
        await fixture.Recorder.RecordSiteActivityAsync("visitor-a", "/cards?private=ignored", 5);
        await fixture.Recorder.RecordSiteActivityAsync("visitor-a", "/cards", 5);
        await fixture.Recorder.RecordSiteActivityAsync("visitor-a", "/cards", 5);
        // 第二个账号 + 子路径归并到同一主页面：浏览量 4，独立访客 2。
        fixture.Now = first.AddMinutes(1);
        await fixture.Recorder.RecordSiteActivityAsync("visitor-b", "/cards", 5);
        // 匿名访问没有账号维度，只计浏览量。
        await fixture.Recorder.RecordSiteActivityAsync(null, "/cards", 5);
        var report = await fixture.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 20),
            [new L12AccountView("visitor-a", "synthetic-a", "player", first.AddDays(-10), true),
             new L12AccountView("visitor-b", "synthetic-b", "player", first.AddDays(-10), true)]);
        var day = Assert.Single(report.Days);
        Assert.Equal(5, day.PageViews);
        Assert.Equal(2, day.UniqueVisitors);
        var page = Assert.Single(report.PageViews);
        Assert.Equal(5, page.Views);
        Assert.Equal(2, page.UniqueVisitors);
        fixture.Passed = true;
    }

    [Fact]
    public async Task UtcDayAndMetadataKeepActiveNewUsersDistinctFromAllRegistrations()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Now = new(2026, 9, 20, 23, 59, 50, TimeSpan.Zero);
        await fixture.Recorder.RecordSiteActivityAsync("returning", "/before", 20);
        fixture.Now = fixture.Now.AddSeconds(20);
        await fixture.Recorder.RecordSiteActivityAsync("new-active", "/after", 8);
        var accounts = new[]
        {
            new L12AccountView("returning", "synthetic-old", "player", fixture.Now.AddDays(-10), true),
            new L12AccountView("new-active", "synthetic-active", "player", fixture.Now, true),
            new L12AccountView("new-idle", "synthetic-idle", "player", fixture.Now, true),
        };
        var report = await fixture.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 21), accounts);
        Assert.Equal(2, report.Days.Count);
        Assert.Equal(20, report.Days[0].PeakOnline);
        Assert.Equal(8, report.Days[1].PeakOnline);
        Assert.Equal(1, report.Days[1].NewUsers);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        Assert.Equal("UTC", json.RootElement.GetProperty("timeZone").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("days")[1].GetProperty("sampleMinutes").GetInt32());
        Assert.Equal(2, json.RootElement.GetProperty("days")[1].GetProperty("newRegisteredUsers").GetInt32());
        fixture.Passed = true;
    }

    [Theory]
    [InlineData("fromDate=2026-09-16&toDate=2026-10-14", "2026-09-16", "2026-10-14")]
    [InlineData("from=2026-09-16&to=2026-10-14", "2026-09-16", "2026-10-14")]
    [InlineData("fromUtc=2026-09-15T16%3A00%3A00Z&toUtc=2026-10-13T16%3A00%3A00Z", "2026-09-15", "2026-10-13")]
    [InlineData("fromDate=2026-09-16&toDate=2026-10-14&fromUtc=2026-09-15T16%3A00%3A00Z", "2026-09-16", "2026-10-14")]
    public async Task RealHttpUsesCanonicalCalendarDatesWithoutReinterpretingLegacyTimestamps(
        string query, string expectedFrom, string expectedTo)
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.StartHttpAsync();
        using var response = await fixture.GetAsync(query, fixture.AdminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedFrom, json.RootElement.GetProperty("fromDate").GetString());
        Assert.Equal(expectedTo, json.RootElement.GetProperty("toDate").GetString());
        Assert.Equal("UTC", json.RootElement.GetProperty("timeZone").GetString());
        fixture.Passed = true;
    }

    [Theory]
    [InlineData("fromDate=2026-02-30")]
    [InlineData("fromDate=2026-09-16T00%3A00%3A00Z")]
    [InlineData("fromDate=2026-09-17&toDate=2026-09-16")]
    public async Task RealHttpRejectsMalformedOrReversedCalendarDates(string query)
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.StartHttpAsync();
        using var response = await fixture.GetAsync(query, fixture.AdminToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        fixture.Passed = true;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RealHttpRetainsAnalyticsAuthorizationBeforeParsing(bool regularPlayer)
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.StartHttpAsync();
        using var response = await fixture.GetAsync("fromDate=invalid", regularPlayer ? fixture.PlayerToken : null);
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
        fixture.Passed = true;
    }

    private static SemaphoreSlim WriterGate(MatchRecorder recorder) =>
        (SemaphoreSlim)typeof(MatchRecorder).GetField("_appendWriteGate",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(recorder)!;

    [Fact]
    public async Task SiteBurstKeepsArrivalDayFirstPeakAndCountsWhileCancellingOnlyQueuedVisits()
    {
        await using var f = await Fixture.CreateAsync();
        var gate = WriterGate(f.Recorder);
        int commits = 0;
        f.Recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-site-commit") Interlocked.Increment(ref commits);
        };
        using var cancel = new CancellationTokenSource();
        var initial = f.Now = new(2026, 9, 20, 23, 59, 58, TimeSpan.Zero);
        var visits = new List<Task>();
        await gate.WaitAsync();
        try
        {
            visits.Add(f.Recorder.RecordSiteActivityAsync("player", "/news?x=1", 9));
            var ignored = f.Recorder.RecordSiteActivityAsync("cancelled", "/news", 99, cancel.Token);
            f.Now = initial.AddSeconds(1);
            visits.Add(f.Recorder.RecordSiteActivityAsync("player", "/news", 9));
            visits.Add(f.Recorder.RecordSiteActivityAsync(null, "/news", 4));
            f.Now = initial.AddSeconds(3);
            visits.Add(f.Recorder.RecordSiteActivityAsync("player", "/news", 5));
            visits.Add(f.Recorder.RecordSiteActivityAsync("player", null, 6));
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ignored.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.All(visits, task => Assert.False(task.IsCompleted));
        }
        finally { gate.Release(); }
        await Task.WhenAll(visits).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, commits);
        var report = await f.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 21), []);
        var first = Assert.Single(report.Days, day => day.PeakOnline == 9);
        Assert.Equal(initial, DateTimeOffset.Parse(first.PeakOnlineAt!));
        Assert.Equal(3, first.PageViews);
        Assert.Equal(1, first.UniqueVisitors);
        Assert.Equal(1, first.DailyActiveUsers);
        var second = Assert.Single(report.Days, day => day.PeakOnline == 6);
        Assert.Equal(1, second.PageViews);
        Assert.Equal(1, second.UniqueVisitors);
        f.Passed = true;
    }

    [Fact]
    public async Task SiteBatchFailureRollsBackAllRowsAndFollowingBatchStillCommits()
    {
        await using var f = await Fixture.CreateAsync();
        int attempts = 0;
        f.Recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-site-commit" && Interlocked.Increment(ref attempts) == 1)
                throw new IOException("synthetic activity rollback");
        };
        var gate = WriterGate(f.Recorder);
        Task[] visits;
        await gate.WaitAsync();
        try
        {
            visits = Enumerable.Range(0, 9)
                .Select(i => f.Recorder.RecordSiteActivityAsync("p" + i, "/cards", 20 - i)).ToArray();
        }
        finally { gate.Release(); }
        foreach (var task in visits.Take(8)) await Assert.ThrowsAsync<IOException>(() => task);
        await visits[8].WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, attempts);
        var report = await f.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 20), []);
        var day = Assert.Single(report.Days);
        Assert.Equal(1, day.PageViews);
        Assert.Equal(1, day.UniqueVisitors);
        Assert.Equal(1, day.DailyActiveUsers);
        Assert.Equal(12, day.PeakOnline);
        f.Passed = true;
    }

    [Fact]
    public async Task SiteChannelBackpressureAndShutdownDrainAcceptedVisitsWithoutReplaying()
    {
        await using var f = await Fixture.CreateAsync();
        var gate = WriterGate(f.Recorder);
        using var cancel = new CancellationTokenSource();
        Task[] visits;
        Task drain;
        await gate.WaitAsync();
        try
        {
            visits = Enumerable.Range(0, 128)
                .Select(i => f.Recorder.RecordSiteActivityAsync("player", "/news", i)).ToArray();
            var waiting = f.Recorder.RecordSiteActivityAsync("overflow", "/news", 500, cancel.Token);
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(3)));
            drain = f.Recorder.DisposeAsync().AsTask();
            Assert.False(drain.IsCompleted);
            await Assert.ThrowsAsync<ObjectDisposedException>(() =>
                f.Recorder.RecordSiteActivityAsync("late", "/news", 500));
        }
        finally { gate.Release(); }
        await Task.WhenAll(visits.Append(drain)).WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(1, gate.CurrentCount);
        f.Recorder = new MatchRecorder(f.DatabasePath, () => f.Now);
        await f.Recorder.InitializeAsync();
        var report = await f.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 20), []);
        var day = Assert.Single(report.Days);
        Assert.Equal(128, day.PageViews);
        Assert.Equal(1, day.UniqueVisitors);
        Assert.Equal(127, day.PeakOnline);
        f.Passed = true;
    }

    [Fact]
    public async Task LateCancellationCannotUndoClaimedNeighbours()
    {
        await using var f = await Fixture.CreateAsync();
        using var cancel = new CancellationTokenSource();
        var gate = WriterGate(f.Recorder);
        f.Recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-site-commit") cancel.Cancel();
        };
        Task first, second;
        await gate.WaitAsync();
        try
        {
            first = f.Recorder.RecordSiteActivityAsync("one", "/news", 2, cancel.Token);
            second = f.Recorder.RecordSiteActivityAsync("two", "/news", 3);
        }
        finally { gate.Release(); }
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(cancel.IsCancellationRequested);
        var report = await f.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 20), []);
        var day = Assert.Single(report.Days);
        Assert.Equal(2, day.PageViews);
        Assert.Equal(2, day.UniqueVisitors);
        f.Passed = true;
    }

    [Fact]
    public async Task RealHttpPageViewsAreDurableWhenAcknowledgedAndKeepAnonymousVisitsSeparate()
    {
        await using var f = await Fixture.CreateAsync();
        await f.StartHttpAsync();
        await Task.WhenAll(Enumerable.Range(0, 24).Select(i => f.VisitAsync(i % 2 == 0 ? f.PlayerToken : null)));
        var report = await f.Recorder.ReadGlobalAnalyticsAsync(new(2026, 9, 20), new(2026, 9, 20), []);
        var day = Assert.Single(report.Days);
        Assert.Equal(24, day.PageViews);
        Assert.Equal(1, day.UniqueVisitors);
        Assert.Equal(1, day.DailyActiveUsers);
        f.Passed = true;
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "l12-global-analytics-" + Guid.NewGuid().ToString("N"));
        private string? _previousHost;
        private L12WebSocketServer? _server;
        private HttpClient? _client;
        public MatchRecorder Recorder { get; set; } = null!;
        public DateTimeOffset Now { get; set; } = new(2026, 9, 20, 9, 0, 0, TimeSpan.Zero);
        public string DatabasePath => Path.Combine(_root, "matches.db");
        public string? AdminToken { get; private set; }
        public string? PlayerToken { get; private set; }
        public bool Passed { get; set; }
        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture();
            Directory.CreateDirectory(fixture._root);
            fixture.Recorder = new MatchRecorder(fixture.DatabasePath, () => fixture.Now);
            await fixture.Recorder.InitializeAsync();
            return fixture;
        }
        public async Task StartHttpAsync()
        {
            _previousHost = Environment.GetEnvironmentVariable("L12_LISTEN_HOST");
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var store = new L12PlatformStore(Path.Combine(_root, "platform.json"), catalog.PresetDecks);
            var admin = store.Login("Admin", "L12master");
            Assert.True(admin.Success);
            AdminToken = admin.Token;
            var player = store.Register("globaltest9", "synthetic-123");
            Assert.True(player.Success);
            PlayerToken = player.Token;
            _server = new(new L12RoomManager(catalog, Recorder, store), Recorder, store, catalog);
            await _server.StartAsync(0);
            _client = new HttpClient { BaseAddress = new Uri(Assert.Single(_server.Addresses)), Timeout = TimeSpan.FromSeconds(5) };
        }
        public async Task VisitAsync(string? token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/telemetry/page-view")
            {
                Content = System.Net.Http.Json.JsonContent.Create(new { path = "/cards?source=fixture" }),
            };
            if (token is not null) request.Headers.Authorization = new("Bearer", token);
            using var response = await _client!.SendAsync(request);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
        public async Task<HttpResponseMessage> GetAsync(string query, string? token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/analytics/global?" + query);
            if (token is not null) request.Headers.Authorization = new("Bearer", token);
            return await _client!.SendAsync(request);
        }
        public async ValueTask DisposeAsync()
        {
            _client?.Dispose();
            if (_server is not null) { await _server.StopAsync(); await _server.DisposeAsync(); Environment.SetEnvironmentVariable("L12_LISTEN_HOST", _previousHost); }
            await Recorder.DisposeAsync();
            SqliteConnection.ClearAllPools();
            if (Passed)
                await TestInfrastructure.TestStorageIsolationTests.DeleteFixtureAsync(() => Directory.Delete(_root, true));
            else Console.WriteLine("Failed synthetic global analytics fixture retained: " + _root);
        }
    }
}
