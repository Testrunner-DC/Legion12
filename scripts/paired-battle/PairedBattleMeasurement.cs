using System.Diagnostics;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

// Compiled only by PairedBattle.targets into an isolated QA run. Both identities
// are generated here. No account, cookie, or socket endpoint is supplied by a user.
public sealed class PairedBattleMeasurement
{
    private static async Task<PerformanceMetricBatch> ReadMetrics()
    {
        for (int i = 0; i < 20; i++)
        {
            if (L12PerformanceMetrics.TrySnapshot(out var batch) && batch is not null) return batch;
            await Task.Delay(10);
        }
        throw new InvalidOperationException("Server timing window unavailable.");
    }

    [Fact]
    public async Task RealBoardAndTwoRecipients()
    {
        Assert.Equal("127.0.0.1", Environment.GetEnvironmentVariable("L12_LISTEN_HOST"));
        var root = Path.Combine(Path.GetTempPath(), $"pair-{Guid.NewGuid():N}");
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
        var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks, officialCards: catalog.Cards);
        var tokens = Enumerable.Range(0, 2).Select(i =>
        {
            var name = $"p{i}{Guid.NewGuid():N}"[..10];
            var password = "Td3!" + Guid.NewGuid().ToString("N")[..8];
            var registration = store.Register(name, password);
            var account = registration.Account;
            Assert.NotNull(account);
            return store.Login(account.Username, password).Token!;
        }).ToArray();
        await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"));
        await recorder.InitializeAsync();
        var manager = new L12RoomManager(catalog, recorder, store);
        await using var server = new L12WebSocketServer(manager, recorder, store, catalog);
        await server.StartAsync(0);
        var uri = new UriBuilder(Assert.Single(server.Addresses)) { Scheme = "ws", Path = "/ws" }.Uri;
        Assert.True(uri.IsLoopback);
        var opening = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("L12_OPENING_DIST"));
        var script = opening ? "scripts/measure-opening-rooms.mjs" : "scripts/measure-paired-battle.mjs";
        using var node = Process.Start(new ProcessStartInfo("node", script)
        {
            WorkingDirectory = Environment.GetEnvironmentVariable("L12_PAIRED_FRONT")!,
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        })!;
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var errors = node.StandardError.ReadToEndAsync();
        var results = new List<object>();
        bool awaitingDecision = false, answered = false;
        try
        {
            await node.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { endpoint = uri.AbsoluteUri, tokens }));
            PerformanceMetricBatch? before = null;
            while (await node.StandardOutput.ReadLineAsync(limit.Token) is { } line)
            {
                if (line == "arm")
                {
                    Assert.Null(before);
                    before = await ReadMetrics();
                    await node.StandardInput.WriteLineAsync("ready");
                }
                else if (line.StartsWith("sample ", StringComparison.Ordinal))
                {
                    Assert.NotNull(before);
                    var after = await ReadMetrics();
                    double Duration(string key)
                    {
                        var previous = before.Series.Single(x => x.Stage == "duration." + key);
                        var current = after.Series.Single(x => x.Stage == "duration." + key);
                        Assert.Equal(previous.StartedAt, current.StartedAt);
                        Assert.Equal(1, current.Count - previous.Count);
                        return Math.Round(current.Total - previous.Total, 2);
                    }
                    var client = JsonSerializer.Deserialize<JsonElement>(line[7..]);
                    Assert.All(client.EnumerateObject(), prop => Assert.True(prop.Value.GetDouble() >= 0));
                    bool decision = client.GetProperty("decision").GetInt32() == 1;
                    Assert.Equal(awaitingDecision, decision);
                    if (decision) answered = true;
                    awaitingDecision = client.TryGetProperty("choiceReadyMs", out _);
                    Assert.NotEqual(awaitingDecision, client.TryGetProperty("bothFree", out _));
                    if (awaitingDecision)
                    {
                        Assert.Equal(2, results.Count);
                        Assert.Equal(1, client.GetProperty("play").GetInt32());
                        Assert.Equal(0, client.GetProperty("plainPlay").GetInt32());
                        Assert.True(client.TryGetProperty("waitReadyMs", out _));
                    }
                    results.Add(new { client, engineMs = Duration("action.engine"),
                        persistenceMs = Duration("persistence.total") });
                    before = null;
                    await node.StandardInput.WriteLineAsync("recorded");
                }
            }
            await node.WaitForExitAsync(limit.Token);
            Assert.True(node.ExitCode == 0, await errors);
            if (opening)
            {
                Assert.Empty(results);
                Assert.True(File.Exists(Path.Combine(Environment.GetEnvironmentVariable("L12_PAIRED_OUT")!, "opening-rooms.json")));
                return;
            }
            var play = Environment.GetEnvironmentVariable("L12_PAIRED_PLAY") == "1";
            Assert.False(awaitingDecision);
            Assert.Equal(play ? (answered ? 4 : 3) : 2, results.Count);
            await File.WriteAllTextAsync(Path.Combine(Environment.GetEnvironmentVariable("L12_PAIRED_OUT")!,
                "paired-battle.json"), JsonSerializer.Serialize(results));
        }
        finally
        {
            if (!node.HasExited) node.Kill(entireProcessTree: true);
        }
    }
}
