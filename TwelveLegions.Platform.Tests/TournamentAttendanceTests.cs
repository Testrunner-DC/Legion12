using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class TournamentAttendanceTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(4, 3)]
    [InlineData(7, 7)]
    [InlineData(8, 7)]
    [InlineData(16, 15)]
    [InlineData(256, 20)]
    public void RoundCeiling(int players, int limit)
        => Assert.Equal(limit, L12PlatformStore.MaxSwissRounds(players));

    [Fact]
    public void InvalidRoundCountBlocksBothStartsAndDoesNotMutateTheRoster()
    {
        using var f = new ReputationProductionFixture();
        var start = DateTimeOffset.UtcNow.AddHours(1);
        var t = f.Store.CreateTournament(f.Admin, new("四人测试", "swiss", "public", 4, start,
            "现行规则", "", "after", "none", "", 50, 5, SwissRounds: 4, OperationMode: "automated"), f.Audit, true);
        foreach (var p in f.Players)
        {
            var check = f.Store.TournamentStartCheck(f.Admin, t.Id);
            if (check.ProjectedEligiblePlayers < 2) Assert.Null(check.SuggestedSwissRounds);
            t = f.Lock(f.Register(t, p), p);
        }
        var initial = f.Store.TournamentStartCheck(f.Admin, t.Id);
        Assert.False(initial.CanStart);
        Assert.Equal(2, initial.SuggestedSwissRounds);
        Assert.Equal(3, initial.MaxSwissRounds);
        Assert.Throws<ArgumentException>(() => f.Store.StartTournament(f.Admin, t.Id, t.Version, f.Audit, true));
        Assert.Equal(t.Version, f.Store.Tournament(f.Admin, t.Id)!.Version);
        f.Store.AdvanceAutomaticTournaments(start.AddMinutes(-5));
        f.Store.AdvanceAutomaticTournaments(start);
        t = f.Store.Tournament(f.Admin, t.Id)!;
        Assert.Equal("attention-required", t.AutomationStatus);
        Assert.Empty(t.Rounds);
        Assert.Contains(initial.Blockers.Single(), t.AutomationAttentionReason);
        Assert.Equal(0, f.Store.AdvanceAutomaticTournaments(start.AddMinutes(1)).Changed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EightSeatsRejectNinthRegistrationAndRecountAfterVoluntarySupplement(bool allPresent)
    {
        using var f = new ReputationProductionFixture();
        var t = f.Store.CreateTournament(f.Host, new("八席九人", "swiss-cut", "public", 8,
            DateTimeOffset.UtcNow.AddHours(2), "现行规则", "", "after", "none", "", 50, 5, SwissRounds: 4,
            CutSize: 8, RegistrationVisibility: "staff"), f.Audit, true);
        var players = f.Players.Concat(Enumerable.Range(1, 5).Select(i =>
            f.Store.Register($"attend{i}", "password-123").Account!)).ToArray();
        foreach (var p in players.Take(8))
        {
            t = f.Register(t, p);
            if (p != players[0] || allPresent) t = f.Lock(t, p);
        }
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Register(t, players[^1]));
        Assert.False(t.RegistrationOpen);
        Assert.Equal(0, t.Counts.Waitlisted);
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        var check = f.Store.TournamentStartCheck(f.Host, t.Id);
        var suggestion = f.Store.TournamentScheduleSuggestion(f.Host, t.Id)!;
        Assert.Null(f.Store.TournamentScheduleSuggestion(players[0], t.Id));
        var io = scope.Complete();
        Assert.Equal(0, io.SqlitePageWrites + io.SelectStatements + io.MirrorBytes);
        Assert.Equal(allPresent, check.CanStart);
        Assert.Equal(allPresent ? 8 : 7, check.ProjectedEligiblePlayers);
        Assert.Equal(3, suggestion.SuggestedSwissRounds);
        Assert.Equal(0, check.PromotedWaitlistedPlayers);
        Assert.Equal(0, check.RemainingWaitlisted);
        Assert.Equal(JsonSerializer.Serialize(check), JsonSerializer.Serialize(suggestion));
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(check, web).Length;
        var old = new { check.CanStart, check.Blockers, check.Warnings, check.EligiblePlayers, check.WaitlistedPlayers,
            check.OpenJudgeCases, check.TournamentVersion, check.CheckedInWaitlistedPlayers, check.Format,
            check.SwissRounds, check.CutSize, check.ProjectedEligiblePlayers, check.PromotedWaitlistedPlayers };
        output.WriteLine($"T06 check={bytes} delta={bytes-JsonSerializer.SerializeToUtf8Bytes(old, web).Length} selects=0 writes=0");
        // Compare the organizer's view before and after a rounds-only edit.
        t = f.Store.Tournament(f.Host, t.Id)!;
        var previous = t.Participants.Select(p => (p.AccountId, p.Waitlisted, p.WaitlistPosition)).ToArray();
        Assert.Equal(8, previous.Count(p => !p.Waitlisted));
        Assert.DoesNotContain(previous, p => p.Waitlisted);
        Assert.Throws<ArgumentException>(() => f.Store.SetTournamentSchedule(f.Host, t.Id,
            new(7, check.SuggestedSwissRounds), t.Version, f.Audit, true));
        t = f.Store.SetTournamentSchedule(f.Host, t.Id, new(8, check.SuggestedSwissRounds),
            t.Version, f.Audit, true);
        Assert.Equal(3, t.SwissRounds);
        Assert.Equal(8, t.MaxPlayers);
        Assert.Equal(previous, t.Participants.Select(p => (p.AccountId, p.Waitlisted, p.WaitlistPosition)));
        if (!allPresent)
        {
            t = TournamentSupplementTests.Open(f.Store, f.Host, t, 4);
            Assert.Equal(7, t.Counts.Registered);
            Assert.Equal(1, f.Store.Tournament(f.Host, t.Id)!.Supplement!.Vacancies);
            t = TournamentSupplementTests.Join(f.Store, players[^1], t);
        }
        Assert.Equal(8, f.Store.TournamentStartCheck(f.Host, t.Id).ProjectedEligiblePlayers);
        var opened = f.Store.StartTournament(f.Host, t.Id, t.Version, f.Audit, false);
        Assert.Equal(4, opened.Rounds.Single().Matches.Count);
        var exiting = allPresent ? players[7] : players[^1];
        t = f.Store.DropTournament(exiting, t.Id, t.Version, f.Audit, true);
        var changed = f.Store.TournamentStartCheck(f.Host, t.Id);
        Assert.False(changed.CanStart);
        Assert.Equal(allPresent ? 1 : 2, changed.DroppedPlayers);
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Store.StartTournament(f.Host, t.Id, check.TournamentVersion, f.Audit, true));
    }
}
