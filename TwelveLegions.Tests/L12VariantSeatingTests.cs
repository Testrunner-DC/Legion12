namespace TwelveLegions.Tests;
using TwelveLegions.Server;
using Xunit;

public class L12VariantSeatingTests
{
    [Fact]
    public void Join_BalancesSides_TieGoesFirst()
    {
        var s = new L12VariantSeating("doubleDragon");
        Assert.Equal(0, s.Join());
        Assert.Equal(1, s.Join());
        Assert.Equal(2, s.Join());
        Assert.Equal(3, s.Join());
        Assert.Equal(new[] { 0, 2, 1, 3 }, s.Seats());
        Assert.Equal(0, s.SideOf(0));
        Assert.Equal(1, s.SideOf(1));
        Assert.Equal(0, s.SideOf(2));
        Assert.Equal(1, s.SideOf(3));
    }
    [Fact]
    public void Join_FillsAllSeats_ThenMinusOne()
    {
        var s = new L12VariantSeating("doubleDragon");
        for (int i = 0; i < 4; i++) Assert.Equal(i, s.Join());
        Assert.Equal(-1, s.Join());
        Assert.Equal(4, s.Count);
        Assert.Equal(4, s.Capacity);
    }
    [Fact]
    public void Move_ToEmptySeat_UpdatesRevision()
    {
        var s = new L12VariantSeating("doubleDragon");
        s.Join(); s.Join();
        Assert.True(s.Move(1, 1, 2));
        Assert.Equal(1, s.SeatOf(1));
        Assert.Equal(-1, s.PlayerAt(2));
        Assert.Equal(3, s.Revision);
    }
    [Fact]
    public void Move_RejectsStaleConflictDuplicate()
    {
        var s = new L12VariantSeating("doubleDragon");
        s.Join(); s.Join();
        long rev = s.Revision;
        Assert.False(s.Move(1, 1, rev - 1));
        Assert.False(s.Move(1, 0, rev));
        Assert.False(s.Move(0, 0, rev));
        Assert.Equal(rev, s.Revision);
    }
    [Fact]
    public void InvalidRequests_DoNotChangeRevision()
    {
        var s = new L12VariantSeating("deity");
        s.Join(); s.Join();
        long rev = s.Revision;
        Assert.False(s.Move(9, 2, rev));
        Assert.False(s.Move(0, 9, rev));
        Assert.False(s.TryResize("nope", rev));
        Assert.False(s.TryResize("deity", rev));
        Assert.False(s.TryResize("fury", rev - 1));
        Assert.Equal(rev, s.Revision);
    }
    [Fact]
    public void Leave_RemovesMiddle_CompressesAndRejoins()
    {
        var s = new L12VariantSeating("doubleDragon");
        s.Join(); s.Join(); s.Join(); s.Join();
        Assert.True(s.Leave(2));
        Assert.Equal(new[] { 0, 2, 3 }, s.Seats());
        Assert.False(s.Leave(0));
        Assert.Equal(3, s.Join());
        Assert.Equal(1, s.SeatOf(3));
    }
    [Fact]
    public void Resize_ChangesCapacityAndKeepsSides()
    {
        var s = new L12VariantSeating("fury");
        s.Join(); s.Join();
        Assert.True(s.TryResize("doubleDragon", 2));
        Assert.Equal(4, s.Capacity);
        Assert.Equal(new[] { 0, 2 }, s.Seats());
        Assert.Equal(1, s.SideOf(1));
    }
    [Fact]
    public void Resize_ToDeity_ChangesRoleOnConflict()
    {
        var s = new L12VariantSeating("doubleDragon");
        s.Join(); s.Join(); s.Join();
        Assert.True(s.TryResize("deity", 3));
        Assert.Equal(3, s.Capacity);
        Assert.Equal(new[] { 0, 2, 1 }, s.Seats());
        Assert.Equal(1, s.SideOf(2));
    }
    [Fact]
    public void Seats_ReturnsIndependentCopy()
    {
        var s = new L12VariantSeating("fury");
        s.Join(); s.Join();
        var snap = s.Seats();
        snap[0] = 99;
        Assert.Equal(0, s.SeatOf(0));
        Assert.Equal(new[] { 0, 1 }, s.Seats());
    }
    [Fact]
    public void Conflicts_GroupsByNameOrdinal_SumsAndFilters()
    {
        var cards = new[] {
            new L12VariantCardCount("z", 3), new L12VariantCardCount("a", 2), new L12VariantCardCount("A", 3),
            new L12VariantCardCount("z", 2), new L12VariantCardCount("a", 3),
        };
        var r = L12VariantSeating.Conflicts(cards);
        Assert.Equal(2, r.Count);
        Assert.Equal("a", r[0].Name);
        Assert.Equal(5, r[0].Copies);
        Assert.Equal("z", r[1].Name);
        Assert.Equal(5, r[1].Copies);
    }
}
