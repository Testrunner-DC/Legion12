using System.Net;
using System.Net.Http.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AudioPreferenceSaveTests(ITestOutputHelper output)
{
    private static long Saves() => L12ExperienceMetrics.Current.Snapshot().Saves.GetValueOrDefault("Settings")?.Attempts ?? 0;

    [Fact]
    public void EquivalentValuesSkipAllSavesAndEveryChangedFieldStillCommits()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("perf7a");
        var initial = user.AudioPreferences!;
        var before = Saves();
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
            Assert.Equal(initial, f.Store.UpdateAudioPreferences(user.Id, initial));
        output.WriteLine("identical=20 allocated={0} saves={1}", GC.GetAllocatedBytesForCurrentThread()-allocated, Saves()-before);
        Assert.Equal(before, Saves());
        var current = initial;
        foreach (var change in new Func<L12AudioPreferencesView, L12AudioPreferencesView>[] {
            x => x with { MusicEnabled = false }, x => x with { MusicVolume = 1 },
            x => x with { SfxEnabled = false }, x => x with { SfxVolume = 0 },
            x => x with { CardSize = "small" }, x => x with { Animation = "off" },
            x => x with { MobileLayout = "on" }, x => x with { FontSize = "large" },
            x => x with { Language = "ja" } })
        {
            current = change(current);
            Assert.Equal(current, f.Store.UpdateAudioPreferences(user.Id, current));
            Assert.Equal(current, f.Store.UpdateAudioPreferences(user.Id, current));
            Assert.Equal(++before, Saves());
        }
        var version = f.Store.Version;
        Assert.Equal(current, f.Store.UpdateAudioPreferences(user.Id,
            current with { MusicVolume = 4, SfxVolume = -2, FontSize = null, Language = null }));
        Assert.Equal(version, f.Store.Version);
        Assert.Equal(before, Saves());
        Assert.Throws<InvalidOperationException>(() => f.Store.UpdateAudioPreferences("unknown", current));
    }

    [Fact]
    public void StaleIdenticalWriteCannotClaimSuccessOverNewerStore()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("perf7b");
        var other = new L12PlatformStore(f.Path);
        var old = user.AudioPreferences!;
        var latest = other.UpdateAudioPreferences(user.Id, old with { MusicVolume = .77 });
        Assert.Throws<L12PlatformStorageConflictException>(() => f.Store.UpdateAudioPreferences(user.Id, old));
        Assert.Equal(latest, f.Store.Login(user.Username, "Password123!").Account!.AudioPreferences);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegacyHttpUpdatePreservesAbsentFieldsAndFinalValueSurvivesLogin(bool rowWrites)
    {
        using var f = new RankedIdentityFixture();
        f.Store.TestRunAudioRowWrites = rowWrites;
        var user = f.CreateAccount("perf7c");
        var login = f.Store.Login(user.Username, "Password123!");
        await using var recorder = new MatchRecorder(Path.Combine(Path.GetDirectoryName(f.Path)!, "prefs.db"));
        await recorder.InitializeAsync();
        var rooms = new L12RoomManager(f.Catalog, recorder, f.Store);
        await using var server = new L12WebSocketServer(rooms, recorder, f.Store, f.Catalog);
        await server.StartAsync(0);
        try
        {
            var endpoint = new Uri(Assert.Single(server.Addresses));
            Assert.Equal("127.0.0.1", endpoint.Host);
            using var http = new HttpClient { BaseAddress = endpoint };
            const string url = "api/auth/audio-preferences";
            using var denied = await http.PutAsJsonAsync(url, new { musicVolume = .35 });
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
            http.DefaultRequestHeaders.Authorization = new("Bearer", login.Token);
            async Task<L12AudioPreferencesView> Put(object value)
            {
                using var result = await http.PutAsJsonAsync(url, value);
                result.EnsureSuccessStatusCode();
                return (await result.Content.ReadFromJsonAsync<L12AudioPreferencesView>())!;
            }
            var expected = new L12AudioPreferencesView(false,.8,false,.4,"large","fast","on","extra-large","zh");
            Assert.Equal("zh", user.AudioPreferences!.Language);
            Assert.Equal(expected, await Put(expected));
            expected = expected with { Language = "ja" };
            Assert.Equal(expected, await Put(new { language = "ja" }));
            Assert.Equal(expected, f.Store.AuthenticateToken(login.Token!)!.AudioPreferences);
            var count = Saves();
            Assert.Equal(expected, await Put(new { musicVolume = .8 }));
            Assert.Equal(expected, await Put(new { }));
            Assert.Equal(expected, await Put(new { language = "unsupported" }));
            Assert.Equal(expected, await Put(new { language = (string?)null }));
            Assert.Equal(count, Saves());
            expected = expected with { SfxVolume = .14 };
            Assert.Equal(expected, await Put(new { sfxVolume = .14 }));
            Assert.Equal(count+1, Saves());
            Assert.Equal(expected, f.Store.Login(user.Username, "Password123!").Account!.AudioPreferences);
            expected = expected with { Language = "en" };
            Assert.Equal(expected, await Put(new { language = "en" }));
            Assert.Equal(expected, new L12PlatformStore(f.Path).Account(user.Id)!.AudioPreferences);
            Assert.Equal(expected with { Language = "zh" }, await Put(new { language = "zh" }));
        }
        finally { await server.StopAsync(); }
    }
}
