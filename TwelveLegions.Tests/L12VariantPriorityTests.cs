using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;
public sealed class L12VariantPriorityTests
{
    [Theory]
    [InlineData(new[] { 0, 1 }, 0)]
    [InlineData(new[] { 0, 1 }, 1)]
    [InlineData(new[] { 0, 0, 1, 1 }, 0)]
    [InlineData(new[] { 0, 0, 1, 1 }, 1)]
    [InlineData(new[] { 0, 1, 1 }, 0)]
    [InlineData(new[] { 0, 1, 1 }, 1)]
    public void Constructor_AcceptsSupportedLayouts(int[] seatSides, int firstSide)
    {
        var p = new L12VariantPriority(seatSides, firstSide);
        Assert.Equal(firstSide, p.CurrentSide); Assert.Equal(0, p.Revision); Assert.False(p.Complete);
    }
    [Theory]
    [InlineData(new[] { 0 }, 0)]
    [InlineData(new[] { 0, 1, 1, 0 }, 0)]
    [InlineData(new[] { 1, 0 }, 0)]
    [InlineData(new[] { 0, 1 }, 2)]
    [InlineData(new[] { 0, 1 }, -1)]
    public void Constructor_RejectsUnsupportedLayouts(int[] seatSides, int firstSide) =>
        Assert.ThrowsAny<ArgumentException>(() => new L12VariantPriority(seatSides, firstSide));
    [Fact]
    public void Constructor_RejectsNull() =>
        Assert.Throws<ArgumentNullException>(() => new L12VariantPriority(null!, 0));
    [Fact]
    public void TwoPlayerTeam_PassesOutOfOrder_AndCompletesOnlyAfterWholeField()
    {
        var p = new L12VariantPriority([0, 0, 1, 1], 0);
        Assert.True(p.CanAct(0)); Assert.True(p.CanAct(1)); Assert.False(p.CanAct(2));
        Assert.True(p.Pass(1, 0));
        Assert.Equal(0, p.CurrentSide); Assert.Equal(1, p.Revision); Assert.False(p.Complete);
        Assert.False(p.CanAct(1)); Assert.True(p.CanAct(0));
        Assert.True(p.Pass(0, 1));
        Assert.Equal(1, p.CurrentSide); Assert.Equal(2, p.Revision); Assert.False(p.Complete);
        Assert.True(p.CanAct(2)); Assert.True(p.CanAct(3));
        Assert.True(p.Pass(3, 2)); Assert.False(p.Complete);
        Assert.True(p.Pass(2, 3));
        Assert.True(p.Complete); Assert.Equal(4, p.Revision); Assert.Equal(0, p.CurrentSide);
        Assert.False(p.CanAct(0)); Assert.False(p.CanAct(2));
    }
    [Fact]
    public void SingleSeatSide_PassesImmediately_ButNeedsOpponentTeamToo()
    {
        var p = new L12VariantPriority([0, 1, 1], 0);
        Assert.True(p.Pass(0, 0));
        Assert.Equal(1, p.CurrentSide); Assert.Equal(1, p.Revision); Assert.False(p.Complete);
        Assert.True(p.Pass(2, 1)); Assert.False(p.Complete);
        Assert.True(p.Pass(1, 2)); Assert.True(p.Complete); Assert.Equal(0, p.CurrentSide);
        var q = new L12VariantPriority([0, 1], 1);
        Assert.True(q.Pass(1, 0)); Assert.Equal(0, q.CurrentSide); Assert.False(q.Complete);
        Assert.True(q.Pass(0, 1)); Assert.True(q.Complete);
    }
    [Fact]
    public void JsonRoundtrip_MidPass_PreservesState_AndSeatArrayIsIsolated()
    {
        var seats = new[] { 0, 0, 1, 1 };
        var p = new L12VariantPriority(seats, 0);
        seats[0] = 1;
        Assert.True(p.Pass(0, 0));
        var q = JsonSerializer.Deserialize<L12VariantPriority>(JsonSerializer.Serialize(p))!;
        Assert.Equal(0, q.CurrentSide); Assert.Equal(1, q.Revision); Assert.False(q.Complete);
        Assert.False(q.CanAct(0)); Assert.True(q.CanAct(1)); Assert.False(q.CanAct(2));
        var exposed = q.SeatSides; exposed[2] = 0;
        Assert.False(q.Pass(1, 0)); Assert.True(q.Pass(1, 1)); Assert.Equal(1, q.CurrentSide); Assert.True(q.CanAct(2));
        Assert.True(q.Pass(2, 2)); Assert.False(q.Complete);
        Assert.True(q.Pass(3, 3)); Assert.True(q.Complete); Assert.Equal(0, q.CurrentSide);
    }
    [Fact]
    public void IllegalStaleAndDuplicateRequests_DoNotMutateState()
    {
        var p = new L12VariantPriority([0, 0, 1, 1], 0);
        Assert.False(p.Pass(-1, 0)); Assert.False(p.Pass(4, 0));
        Assert.False(p.Pass(2, 0)); Assert.False(p.Respond(2, 0));
        Assert.False(p.Pass(0, -1)); Assert.False(p.Pass(0, 1));
        Assert.Equal(0, p.CurrentSide); Assert.Equal(0, p.Revision); Assert.False(p.Complete);
        Assert.True(p.Pass(0, 0));
        Assert.False(p.Pass(0, 0)); Assert.False(p.Pass(0, 1));
        Assert.False(p.Pass(2, 1)); Assert.False(p.Respond(8, 1));
        Assert.Equal(1, p.Revision); Assert.Equal(0, p.CurrentSide); Assert.True(p.CanAct(1));
    }
    [Fact]
    public void Respond_ClearsPasses_SwitchesPriority_AndRestartsPassCount()
    {
        var p = new L12VariantPriority([0, 0, 1, 1], 0);
        Assert.True(p.Pass(0, 0));
        Assert.False(p.Respond(0, 1));
        Assert.False(p.Respond(2, 1));
        Assert.Equal(1, p.Revision);
        Assert.True(p.Respond(1, 1));
        Assert.Equal(1, p.CurrentSide); Assert.Equal(2, p.Revision); Assert.False(p.Complete);
        Assert.False(p.CanAct(0)); Assert.False(p.CanAct(1));
        Assert.True(p.CanAct(2)); Assert.True(p.CanAct(3));
        Assert.True(p.Pass(2, 2)); Assert.True(p.Pass(3, 3));
        Assert.Equal(0, p.CurrentSide); Assert.False(p.Complete);
        Assert.True(p.CanAct(0)); Assert.True(p.CanAct(1));
        Assert.True(p.Pass(0, 4)); Assert.True(p.Pass(1, 5));
        Assert.True(p.Complete); Assert.Equal(6, p.Revision);
    }
    [Fact]
    public void MayChoose_OnlyRequiredPlayer_AndIgnoresPriorityAndPasses()
    {
        var p = new L12VariantPriority([0, 1, 1], 1);
        Assert.True(p.MayChoose(0, 0)); Assert.False(p.MayChoose(1, 0));
        Assert.True(p.MayChoose(2, null)); Assert.False(p.MayChoose(-1, null));
        Assert.False(p.MayChoose(3, null)); Assert.False(p.MayChoose(1, 3));
        Assert.False(p.MayChoose(1, -1)); Assert.False(p.CanAct(0));
        Assert.True(p.Pass(1, 0));
        Assert.True(p.MayChoose(0, 0)); Assert.True(p.MayChoose(2, 2));
        Assert.True(p.Pass(2, 1)); Assert.True(p.Pass(0, 2));
        Assert.True(p.Complete);
        Assert.True(p.MayChoose(0, 0)); Assert.True(p.MayChoose(2, 2));
    }
    [Fact]
    public void RepeatedRequests_AreIdempotent_AndCompleteIsTerminal()
    {
        var p = new L12VariantPriority([0, 1], 0);
        Assert.True(p.Pass(0, 0));
        Assert.False(p.Pass(0, 0)); Assert.False(p.Pass(0, 1));
        Assert.Equal(1, p.Revision); Assert.Equal(1, p.CurrentSide);
        Assert.True(p.Pass(1, 1)); Assert.True(p.Complete);
        Assert.False(p.Pass(1, 2)); Assert.False(p.Respond(0, 2));
        Assert.Equal(2, p.Revision); Assert.True(p.Complete); Assert.Equal(0, p.CurrentSide);
    }
}
