using System.Diagnostics;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class ScopedSaveTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RegistrationKeepsPresetsAndSessionInOneCommit(bool objects)
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var existing = f.CreateAccount("existing");
        var previous = store.Decks(existing.Id).Select(x => x.Id).Order().ToArray();
        store.PrivateDeckObjectPersistenceEnabled = objects;
        var before = store.Version;
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        var created = store.Register("newowner", "Password123!");
        var measurement = scope.Complete();
        Assert.True(created.Success);
        Assert.InRange(measurement.SchemaStatements, 1, 12);
        Assert.Equal(1, measurement.Connections);
        Assert.Equal(before + 1, store.Version);
        var decks = store.Decks(created.Account!.Id).Select(x => x.Id).Order().ToArray();
        Assert.NotEmpty(decks);
        var reopened = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.NotNull(reopened.AuthenticateTokenSession(created.Token!));
        Assert.Equal(decks, reopened.Decks(created.Account.Id).Select(x => x.Id).Order());
        Assert.Equal(previous, reopened.Decks(existing.Id).Select(x => x.Id).Order());
    }

    [Theory]
    [InlineData("after-private-deck-row")]
    [InlineData("after-rollback-serialize")]
    public void RegistrationFaultRollsBackRowsAndAllowsRetry(string failure)
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        store.PrivateDeckObjectPersistenceEnabled = true;
        var version = store.Version;
        var fired = false;
        store.StorageFailureInjector = stage =>
        {
            if (stage == failure) { fired = true; throw new IOException("injected"); }
        };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() => store.Register("retryme", "Password123!"));
        }
        finally { store.StorageFailureInjector = null; }
        Assert.True(fired);
        Assert.Equal(version, store.Version);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(version, fresh.Version);
        var result = store.Register("retryme", "Password123!");
        Assert.True(result.Success);
        Assert.NotEmpty(store.Decks(result.Account!.Id));
    }

    [Fact]
    public void OnlyNewSettlementsUseTheScopedWriterAndTheDedicatedSeries()
    {
        using var f = new RankedIdentityFixture();
        var s = f.Store;
        var a = f.CreateAccount("firstx");
        var b = f.CreateAccount("secondx");
        static long Count(string key) =>
            L12ExperienceMetrics.Current.Snapshot().Timings.GetValueOrDefault(key)?.Take(11).Sum() ?? 0;
        var direct = Count("rankedSave.DirectSettlement");
        var other = Count("rankedSave.Other");
        s.SelectRankedFaction(a.Id, "order");
        s.SelectRankedFaction(b.Id, "chaos");
        Assert.Equal(direct, Count("rankedSave.DirectSettlement"));
        Assert.True(Count("rankedSave.Other") > other);
        var all = Count("save.Ranked");
        foreach (bool draw in new[] { false, true })
        {
            using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
            if (draw) s.SettleRankedDrawMatch("scoped-draw", a.Id, b.Id);
            else s.SettleRankedMatch("scoped-win", a.Id, b.Id, 0);
            var m = scope.Complete();
            Assert.InRange(m.SchemaStatements, 1, 12);
            Assert.Equal(0, m.DeckDomainStatements);
            Assert.Equal(1, m.Connections);
        }
        var version = s.Version;
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        fresh.SettleRankedMatch("scoped-win", a.Id, b.Id, 0);
        fresh.SettleRankedDrawMatch("scoped-draw", a.Id, b.Id);
        Assert.Equal(version, fresh.Version);
        Assert.Equal(direct + 2, Count("rankedSave.DirectSettlement"));
        Assert.Equal(all + 2, Count("save.Ranked"));
    }

    [Fact]
    public void ProfileRegistrationAndRankedWrites()
    {
        if (Environment.GetEnvironmentVariable("L12_SCOPED_WRITE_PROFILE") != "1") return;
        using var f = new RankedIdentityFixture();
        var s = f.Store;
        s.PrivateDeckObjectPersistenceEnabled = true;
        var first = f.CreateAccount("probeone");
        var second = f.CreateAccount("probetwo");
        s.SelectRankedFaction(first.Id, "order");
        s.SelectRankedFaction(second.Id, "chaos");
        for (var i = 0; i < 25; i++) f.CreateAccount($"prev{i:D2}");
        output.WriteLine($"SCOPE: presets {s.Decks(first.Id).Count}");
        void Sample(string name, Action action)
        {
            using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
            var start = Stopwatch.GetTimestamp();
            var before = GC.GetAllocatedBytesForCurrentThread();
            action();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            var elapsed = Stopwatch.GetElapsedTime(start);
            var m = scope.Complete();
            Assert.Equal(0, m.InstrumentationErrors);
            output.WriteLine($"SCOPE: {name} {elapsed.TotalMilliseconds:F3} {bytes} {m.SchemaStatements} {m.DeckDomainStatements}");
        }
        for (var i = 0; i < 10; i++)
        {
            Sample("register", () => f.CreateAccount($"next{i:D2}"));
            Sample("ranked", () => s.SettleRankedMatch($"match{i}", first.Id, second.Id, i % 2));
        }
    }
}
