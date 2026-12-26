using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class L12TeamCoordinationTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Claim_Contention_ThenRelease_OldRevisionRejected()
    {
        var team = new L12TeamCoordination(1, 3);
        Assert.Equal(0, team.Revision);
        Assert.True(team.Allows(1, T0));
        Assert.True(team.Allows(3, T0));
        Assert.False(team.Allows(0, T0));

        Assert.Null(team.Apply(1, "claim", 0, T0));
        Assert.Equal(1, team.Revision);
        Assert.Equal(1, team.Owner);
        Assert.Equal(T0.AddSeconds(20), team.OwnerUntil);
        Assert.True(team.Allows(1, T0.AddSeconds(1)));
        Assert.False(team.Allows(3, T0.AddSeconds(1)));

        Assert.NotNull(team.Apply(3, "claim", 1, T0.AddSeconds(1)));
        Assert.NotNull(team.Apply(3, "free", 1, T0.AddSeconds(1)));
        Assert.Equal(1, team.Owner);
        Assert.Equal(1, team.Revision);

        Assert.NotNull(team.Apply(1, "claim", 1, T0.AddSeconds(2)));
        Assert.Equal(T0.AddSeconds(20), team.OwnerUntil);
        Assert.Null(team.Apply(1, "free", 1, T0.AddSeconds(2)));
        Assert.True(team.Allows(3, T0.AddSeconds(2)));
        Assert.Null(team.Apply(1, "claim", 2, T0.AddSeconds(2)));
        Assert.NotNull(team.Apply(1, "free", 1, T0.AddSeconds(2)));
        Assert.False(team.Allows(3, T0.AddSeconds(2)));
        team.Release();
        Assert.Null(team.Owner);
        Assert.Null(team.OwnerUntil);
        Assert.Equal(4, team.Revision);
        Assert.True(team.Allows(3, T0.AddSeconds(3)));

        Assert.NotNull(team.Apply(3, "claim", 2, T0.AddSeconds(3)));
        Assert.Null(team.Apply(3, "claim", 4, T0.AddSeconds(4)));
        Assert.Equal(5, team.Revision);
    }

    [Fact]
    public void Expire_ClearsActionAfter20s_AndOfferAfter30s()
    {
        var team = new L12TeamCoordination(0, 2);
        Assert.Null(team.Apply(0, "claim", 0, T0));
        team.Expire(T0.AddSeconds(19));
        Assert.Equal(0, team.Owner);
        team.Expire(T0.AddSeconds(20));
        Assert.Null(team.Owner);
        Assert.Null(team.OwnerUntil);
        Assert.Equal(2, team.Revision);
        Assert.True(team.Allows(2, T0.AddSeconds(20)));

        Assert.Null(team.Apply(0, "offer", 2, T0.AddSeconds(21)));
        Assert.Equal(0, team.OfferBy);
        Assert.Equal(T0.AddSeconds(51), team.OfferUntil);
        team.Expire(T0.AddSeconds(50));
        Assert.Equal(0, team.OfferBy);
        team.Expire(T0.AddSeconds(51));
        Assert.Null(team.OfferBy);
        Assert.Null(team.OfferUntil);
        Assert.Null(team.ConfirmedBy);
        Assert.Equal(4, team.Revision);
        Assert.NotNull(team.Apply(0, "accept", 4, T0.AddSeconds(51)));
    }

    [Fact]
    public void Offer_AcceptDecline_AndDuplicateRules()
    {
        var team = new L12TeamCoordination(0, 1);
        Assert.Null(team.Apply(0, "offer", 0, T0));
        Assert.Equal(1, team.Revision);
        Assert.NotNull(team.Apply(1, "offer", 1, T0));
        Assert.NotNull(team.Apply(0, "accept", 1, T0));
        Assert.NotNull(team.Apply(2, "accept", 1, T0));
        Assert.Null(team.Apply(1, "decline", 1, T0));
        Assert.Null(team.OfferBy);
        Assert.Null(team.OfferUntil);
        Assert.Null(team.ConfirmedBy);
        Assert.Equal(2, team.Revision);
        Assert.NotNull(team.Apply(1, "accept", 2, T0));
        Assert.Null(team.Apply(1, "offer", 2, T0));
        Assert.Equal(3, team.Revision);
        Assert.Null(team.Apply(0, "accept", 3, T0));
        Assert.Equal(1, team.ConfirmedBy);
        Assert.Null(team.OfferBy);
        Assert.Equal(4, team.Revision);
        Assert.Equal(1, team.TakeConfirmation());
        Assert.Null(team.ConfirmedBy);
        Assert.Equal(5, team.Revision);
        Assert.Null(team.TakeConfirmation());
        Assert.Equal(5, team.Revision);
        Assert.NotNull(team.Apply(0, "claim", 4, T0));
    }

    [Fact]
    public void Accept_ClearsLockAndProposal()
    {
        var team = new L12TeamCoordination(2, 3);
        Assert.Null(team.Apply(2, "claim", 0, T0));
        Assert.Null(team.Apply(2, "offer", 1, T0));
        Assert.Equal(2, team.Owner);
        Assert.Null(team.Apply(3, "accept", 2, T0));
        Assert.Null(team.Owner);
        Assert.Null(team.OwnerUntil);
        Assert.Null(team.OfferBy);
        Assert.Equal(2, team.ConfirmedBy);
        Assert.Equal(3, team.Revision);
        Assert.Equal(2, team.TakeConfirmation());
        Assert.Equal(4, team.Revision);
    }

    [Fact]
    public void Disconnect_ClearsOnlyOwnLock_AndTeamOffer()
    {
        var team = new L12TeamCoordination(0, 2);
        Assert.Null(team.Apply(0, "claim", 0, T0));
        team.Disconnect(1);
        Assert.Equal(0, team.Owner);
        Assert.Equal(1, team.Revision);
        team.Disconnect(0);
        Assert.Null(team.Owner);
        Assert.Equal(2, team.Revision);

        Assert.Null(team.Apply(2, "claim", 2, T0));
        Assert.Null(team.Apply(0, "offer", 3, T0));
        team.Disconnect(0);
        Assert.Equal(2, team.Owner);
        Assert.Null(team.OfferBy);
        Assert.Equal(5, team.Revision);
        team.Disconnect(2);
        Assert.Null(team.Owner);
        Assert.Equal(6, team.Revision);
        Assert.True(team.Allows(0, T0));
    }

    [Fact]
    public void OutsiderAndFreeText_AreRejectedWithoutVersionChange()
    {
        var team = new L12TeamCoordination(0, 1);
        foreach (string op in new[] { "claim", "free", "offer", "accept", "decline", "signal:wait", "hello", "signal:custom" })
        {
            Assert.NotNull(team.Apply(3, op, 0, T0));
            Assert.Equal(0, team.Revision);
        }

        Assert.Null(team.Apply(0, "claim", 0, T0));
        Assert.Equal(0, team.Owner);
        Assert.NotNull(team.Apply(1, "hello", 1, T0));
        Assert.NotNull(team.Apply(1, "signal:custom", 1, T0));
        Assert.Equal(0, team.Owner);
        Assert.Equal(1, team.Revision);
    }

    [Fact]
    public void Signals_WorkWhileLocked_DoNotBumpRevision_AndRateLimitPerPlayer()
    {
        var team = new L12TeamCoordination(2, 3);
        Assert.Null(team.Apply(2, "claim", 0, T0));
        Assert.Null(team.Apply(3, "signal:wait", 1, T0));
        Assert.Equal(1, team.Revision);
        Assert.Equal(2, team.Owner);
        Assert.Equal(T0.AddSeconds(20), team.OwnerUntil);
        var notice = team.Notice;
        Assert.NotNull(notice);
        Assert.Equal(3, notice!.Sender);
        Assert.Equal("signal:wait", notice.Code);
        Assert.Equal(T0.AddSeconds(15), notice.Until);

        Assert.Null(team.Apply(2, "signal:go", 1, T0.AddMilliseconds(700)));
        Assert.Equal("signal:go", team.Notice!.Code);
        Assert.Equal(1, team.Revision);
        Assert.NotNull(team.Apply(3, "signal:pass", 1, T0.AddMilliseconds(799)));
        Assert.NotNull(team.Apply(2, "signal:defend", 1, T0.AddMilliseconds(1399)));
        Assert.Null(team.Apply(3, "signal:pass", 1, T0.AddMilliseconds(800)));
        Assert.Equal(3, team.Notice!.Sender);
        Assert.Equal("signal:pass", team.Notice.Code);
        Assert.NotNull(team.Apply(0, "signal:thanks", 1, T0.AddMilliseconds(900)));
        Assert.Equal(3, team.Notice.Sender);

        team.Expire(T0.AddMilliseconds(800).AddSeconds(15));
        Assert.Null(team.Notice);
        Assert.Equal(2, team.Owner);
        Assert.Equal(1, team.Revision);
        Assert.Null(team.Apply(3, "signal:thanks", 1, T0.AddSeconds(16)));
        Assert.Equal("signal:thanks", team.Notice!.Code);
        Assert.Equal(1, team.Revision);
    }

    [Fact]
    public void Allows_ExpiresStaleLock_AndConstructorValidatesIndices()
    {
        var team = new L12TeamCoordination(0, 1);
        Assert.Null(team.Apply(0, "claim", 0, T0));
        Assert.False(team.Allows(1, T0.AddSeconds(10)));
        Assert.True(team.Allows(1, T0.AddSeconds(20)));
        Assert.Null(team.Owner);
        Assert.Equal(2, team.Revision);

        Assert.Throws<ArgumentException>(() => new L12TeamCoordination(1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new L12TeamCoordination(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new L12TeamCoordination(0, 4));
    }
}

public sealed class L12VariantDraftTests
{
    private static string[] Five() => new[] { "A", "B", "C", "D", "E" };

    [Fact]
    public void Candidates_AreIndependentCopies_AndSplitThreeThenTwo()
    {
        var fury = new L12VariantDraft("fury", 0, Five(), "F");
        Assert.Equal(1, fury.Need(0));
        Assert.Equal(1, fury.Need(1));
        Assert.Equal(new[] { "A", "B", "C" }, fury.Candidates(0));
        Assert.Equal(new[] { "D", "E" }, fury.Candidates(1));
        var copy = fury.Candidates(0);
        copy[0] = "X";
        Assert.Equal(new[] { "A", "B", "C" }, fury.Candidates(0));
        Assert.DoesNotContain("D", fury.Candidates(0));
        Assert.DoesNotContain("A", fury.Candidates(1));

        var dragon = new L12VariantDraft("doubleDragon", 1, Five(), "F");
        Assert.Equal(new[] { "A", "B", "C" }, dragon.Candidates(1));
        Assert.Equal(new[] { "D", "E" }, dragon.Candidates(0));
        Assert.Equal(1, dragon.Need(1));
        Assert.Equal(1, dragon.Need(0));

        var deity = new L12VariantDraft("deity", 0, Five(), "F");
        Assert.Equal(2, deity.Need(0));
        Assert.Equal(1, deity.Need(1));
        Assert.Equal(3, deity.Candidates(0).Length);
        Assert.Equal(2, deity.Candidates(1).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => deity.Need(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => deity.Candidates(-1));
    }

    [Fact]
    public void Fury_Draft_IsFourCards_FinalAtBottom_NoDuplicates()
    {
        var draft = new L12VariantDraft("fury", 0, Five(), "F");
        Assert.False(draft.Complete);
        Assert.True(draft.Pick(0, new[] { "A" }, null));
        Assert.True(draft.Pick(1, new[] { "D" }, null));
        Assert.True(draft.Complete);

        var deck = draft.Finish(max => max - 1);
        Assert.Equal(4, deck.Length);
        Assert.Equal("F", deck[^1]);
        Assert.Equal(4, deck.Distinct().Count());
        Assert.All(deck.Take(3), card => Assert.Contains(card, Five()));
    }

    [Fact]
    public void DoubleDragon_Draft_IsFiveCards_WithTwoRandomExtras()
    {
        var draft = new L12VariantDraft("doubleDragon", 0, Five(), "F");
        Assert.True(draft.Pick(0, new[] { "B" }, null));
        Assert.True(draft.Pick(1, new[] { "E" }, null));

        var deck = draft.Finish(max => 0);
        Assert.Equal(5, deck.Length);
        Assert.Equal("F", deck[^1]);
        Assert.Equal(5, deck.Distinct().Count());
        var used = deck.Take(4).ToArray();
        Assert.Equal(4, used.Distinct().Count());
        Assert.Contains("B", used);
        Assert.Contains("E", used);
        Assert.DoesNotContain("D", used);
    }

    [Fact]
    public void Deity_ExtraChoice_ControlsRandomExtra_AndForcesFirstSideZero()
    {
        var withExtra = new L12VariantDraft("deity", 0, Five(), "F");
        Assert.False(withExtra.Pick(0, new[] { "A", "B" }, null));
        Assert.False(withExtra.Pick(1, new[] { "D" }, true));
        Assert.True(withExtra.Pick(1, new[] { "D" }, null));
        Assert.True(withExtra.Pick(0, new[] { "A", "B" }, true));

        var five = withExtra.Finish(max => 0);
        Assert.Equal(5, five.Length);
        Assert.Equal("F", five[^1]);
        Assert.Equal(5, five.Distinct().Count());
        Assert.Equal(new[] { "A", "B", "C", "D" }, five.Take(4).OrderBy(x => x).ToArray());

        var noExtra = new L12VariantDraft("deity", 0, Five(), "F");
        Assert.True(noExtra.Pick(0, new[] { "A", "C" }, false));
        Assert.True(noExtra.Pick(1, new[] { "E" }, null));
        var four = noExtra.Finish(max => 0);
        Assert.Equal(4, four.Length);
        Assert.Equal("F", four[^1]);
        Assert.Equal(4, four.Distinct().Count());
        Assert.DoesNotContain("B", four);
        Assert.DoesNotContain("D", four);

        Assert.Throws<ArgumentException>(() => new L12VariantDraft("deity", 1, Five(), "F"));
    }

    [Fact]
    public void Pick_RejectsInvalidSelections_AndFinishWaitsForBoth()
    {
        var draft = new L12VariantDraft("deity", 0, Five(), "F");
        Assert.False(draft.Pick(0, null!, true));
        Assert.False(draft.Pick(0, new[] { "A" }, true));
        Assert.False(draft.Pick(0, new[] { "A", "A" }, true));
        Assert.False(draft.Pick(0, new[] { "A", "D" }, true));
        Assert.True(draft.Pick(0, new[] { "A", "B" }, true));
        Assert.False(draft.Complete);
        Assert.Throws<InvalidOperationException>(() => draft.Finish(_ => 0));

        Assert.True(draft.Pick(1, new[] { "D" }, null));
        Assert.False(draft.Pick(1, new[] { "E" }, null));
        Assert.True(draft.Complete);
        Assert.Throws<InvalidOperationException>(() => draft.Finish(_ => 99));
        Assert.NotNull(draft.Finish(_ => 0));

        var fury = new L12VariantDraft("fury", 0, Five(), "F");
        Assert.False(fury.Pick(0, new[] { "A" }, true));
        Assert.True(fury.Pick(0, new[] { "A" }, null));
    }

    [Fact]
    public void Finish_CachesResult_AndReturnsCopies_WithoutRedrawing()
    {
        var draft = new L12VariantDraft("fury", 0, Five(), "F");
        Assert.True(draft.Pick(0, new[] { "A" }, null));
        Assert.True(draft.Pick(1, new[] { "E" }, null));

        int calls = 0;
        var first = draft.Finish(max => { calls++; return max - 1; });
        Assert.True(calls > 0);
        int expectedCalls = calls;
        var second = draft.Finish(_ => throw new InvalidOperationException("不应重抽"));
        Assert.Equal(expectedCalls, calls);
        Assert.Equal(first, second);
        Assert.NotSame(first, second);

        first[0] = "BROKEN";
        first[^1] = "BROKEN";
        var third = draft.Finish(_ => throw new InvalidOperationException("不应重抽"));
        Assert.Equal(second, third);
        Assert.Equal("F", third[^1]);
        Assert.DoesNotContain("BROKEN", third);
    }

    [Fact]
    public void Constructor_ValidatesCardsAndVariant()
    {
        Assert.Throws<ArgumentException>(() => new L12VariantDraft("unknown", 0, Five(), "F"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new L12VariantDraft("fury", 2, Five(), "F"));
        Assert.Throws<ArgumentException>(() => new L12VariantDraft("fury", 0, new[] { "A", "B", "C", "D" }, "F"));
        Assert.Throws<ArgumentException>(() => new L12VariantDraft("fury", 0, new[] { "A", "A", "B", "C", "D" }, "F"));
        Assert.Throws<ArgumentException>(() => new L12VariantDraft("fury", 0, new[] { "A", "", "B", "C", "D" }, "F"));
        Assert.Throws<ArgumentException>(() => new L12VariantDraft("fury", 0, Five(), "A"));
        Assert.Throws<ArgumentException>(() => new L12VariantDraft("fury", 0, Five(), ""));
    }
}
