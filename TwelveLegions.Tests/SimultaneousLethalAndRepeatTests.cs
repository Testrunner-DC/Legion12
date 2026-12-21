using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class SimultaneousLethalAndRepeatTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T01:00:00Z");

    private static L12GameEngine Create(int actor, string master)
    {
        var basis = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            Name = "连续阵亡与重复战术", MasterId = master,
            CardIds = [.. basis.CardIds], MoraleIds = [.. basis.MoraleIds], SpecialIds = [],
        };
        var game = new L12GameEngine(Catalog, "simultaneous-lethal", "LOCAL", 172166,
            ["甲", "乙"], [deck, deck], skipPreparation: true, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: 2, disasterMode: "all", utcNow: () => Now);
        game.State.PendingPrompts.Clear();
        game.State.ActivePlayer = actor;
        game.State.FirstPlayer = actor;
        game.State.Round = 3;
        game.State.TurnSerial = 5;
        game.State.Phase = L12Phase.Main;
        foreach (var p in game.State.Players)
        {
            foreach (var row in p.Field) Array.Clear(row);
            p.Hand.Clear();
            p.Graveyard.Clear();
            p.Library.Clear();
            p.Morale.Clear();
            p.MoraleDeck.Clear();
            for (int i = 0; i < 14; i++)
                p.Library.Add(Card("S01-0003", $"library-{p.PlayerIndex}-{i}", p.PlayerIndex));
        }
        return game;
    }

    private static void Fund(L12PlayerState player, int n)
    {
        for (int i = 0; i < n; i++)
            player.Morale.Add(new() { InstanceId = $"pay-{player.PlayerIndex}-{i}", CardId = "S01-01C1" });
    }

    public static IEnumerable<object[]> SameBatch()
    {
        foreach (var seat in new[] { 0, 1 })
        foreach (var reverse in new[] { false, true })
        foreach (var spare in new[] { false, true })
        foreach (var direct in new[] { false, true })
            yield return [seat, reverse, spare, direct];
    }

    [Theory]
    [MemberData(nameof(SameBatch))]
    public void KondoFacingTheSameLethalEffectCannotBeSpent(int actor, bool reverse, bool spare, bool direct)
    {
        var game = Create(actor, "S01-01M1");
        var defender = 1 - actor;
        var player = game.State.Players[defender];
        player.Field[0][reverse ? 1 : 0] = Card("S01-0410", "ward", defender);
        player.Field[0][reverse ? 0 : 1] = Card("ST04-05", "doomed", defender);
        if (spare) player.Field[1][0] = Card("ST04-05", "spare", defender);
        Fund(game.State.Players[actor], 5);
        Play(ref game, actor, direct ? "S02-0011" : "S01-0005", reverse ? "reverse" : "forward");
        if (spare)
        {
            var prompt = Assert.Single(game.State.PendingPrompts);
            Assert.Equal("effect-lethal-replacement", prompt.Continuation);
            Assert.DoesNotContain("doomed", prompt.ValidChoices);
            Assert.Contains("spare", prompt.ValidChoices);
            RejectWithoutMutation(game, defender, new("resolvePrompt", PromptId: prompt.PromptId, Choice: "doomed"));
            Send(ref game, defender, new("resolvePrompt", PromptId: prompt.PromptId, Choice: "spare"));
            Drain(ref game);
        }
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        var result = game.State.Players[defender];
        Assert.Contains(result.Graveyard, c => c.InstanceId == "doomed");
        Assert.Equal(spare, result.Field[0].Any(c => c?.InstanceId == "ward"));
        Assert.Contains(result.Graveyard, c => c.InstanceId == (spare ? "spare" : "ward"));
        Assert.DoesNotContain(result.UsedAbilities, k => k.StartsWith("pending:"));
    }

    public static IEnumerable<object[]> SharedCosts()
    {
        foreach (var seat in new[] { 0, 1 })
        foreach (var kind in new[] { "helen", "kondo", "guard", "achilles" })
        foreach (var count in new[] { 1, 2 })
        foreach (var reverse in new[] { false, true })
            yield return [seat, kind, count, reverse];
    }

    [Theory]
    [MemberData(nameof(SharedCosts))]
    public void SimultaneousLethalChoicesSpendEachCardOnlyOnce(int actor, string kind, int count, bool reverse)
    {
        var game = Create(actor, "S01-01M1");
        var defender = 1 - actor;
        var owner = game.State.Players[defender];
        var target = kind switch
        {
            "helen" => "S02-0515", "kondo" => "S01-0410", "guard" => "S01-0205", _ => "S02-0504"
        };
        for (var i = 0; i < 2; i++)
            owner.Field[0][i] = Card(target, $"ward-{i}", defender);
        for (var i = 0; i < count; i++)
        {
            var key = $"fuel-{i}";
            if (kind == "helen") owner.Hand.Add(Card("S01-0002", key, defender));
            else if (kind == "achilles")
                owner.Morale.Add(new() { CardId = "S02-05C1A", InstanceId = key, IsGodPower = true });
            else owner.Field[1][i] = Card(kind == "guard" ? "S01-0212" : "ST04-05", key, defender);
        }

        Fund(game.State.Players[actor], 10);
        if (kind == "guard") Play(ref game, actor, "S01-0008", "siege");
        if (kind is "guard" or "achilles") Play(ref game, actor, "S01-0005", "first");
        Play(ref game, actor, "S01-0005", "last");
        var pending = game.State.PendingPrompts.ToArray();
        Assert.Equal(2, pending.Length);
        Assert.All(pending, q => Assert.Equal("effect-lethal-replacement", q.Continuation));
        var first = pending[reverse ? 1 : 0];
        var other = pending[reverse ? 0 : 1];
        var choice = kind == "achilles" ? "yes" : "fuel-0";
        var stale = new L12Command("resolvePrompt", PromptId: other.PromptId, Choice: choice);
        var oldView = game.SnapshotFor(defender);
        var before = System.Text.Json.JsonSerializer.Serialize(oldView.Prompts);
        var firstCommand = new L12Command("resolvePrompt", PromptId: first.PromptId, Choice: choice);
        RejectWithoutMutation(game, actor, firstCommand);
        Send(ref game, defender, firstCommand);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(oldView.Prompts));
        RejectWithoutMutation(game, defender, firstCommand);
        if (count == 2)
        {
            var next = Assert.Single(game.State.PendingPrompts);
            Assert.Equal(other.Data["cardInstanceId"], next.Data["cardInstanceId"]);
            if (kind != "achilles")
            {
                Assert.DoesNotContain(choice, next.ValidChoices);
                Assert.DoesNotContain(choice, System.Text.Json.JsonSerializer.Serialize(next));
                RejectWithoutMutation(game, defender, stale);
            }
            Send(ref game, defender, new("resolvePrompt", PromptId: next.PromptId,
                Choice: kind == "achilles" ? "yes" : "fuel-1"));
        }
        else RejectWithoutMutation(game, defender, stale);
        Drain(ref game);
        Assert.Empty(game.State.PendingPrompts);
        var result = game.State.Players[defender];
        Assert.Equal(count, result.Field[0].Count(c => c is not null));
        Assert.Contains(result.Field[0], c => c?.InstanceId == first.Data["cardInstanceId"]);
        Assert.All(result.Field[0].OfType<L12CardInstance>(), c => Assert.Equal(2000, c.Troops));
        Assert.DoesNotContain(result.UsedAbilities, k => k.StartsWith("pending:"));
        if (kind == "achilles") Assert.DoesNotContain(result.Morale, m => m.IsGodPower && !m.Tapped);
        else Assert.Equal(count, result.Graveyard.Count(c => c.InstanceId.StartsWith("fuel-")));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void RepeatingHolyLockDoesNotMoveTheOriginalOrReportAnotherAttachment(int actor, bool negate)
    {
        var game = Create(actor, "S01-01M1");
        var defender = 1 - actor;
        var enemy = game.State.Players[defender];
        enemy.Relic = Card("S01-0117", "host-A", defender);
        enemy.ExtraRelics.Add(Card("S01-0218", "host-B", defender));
        var counter = Card("S01-0016", "counter", defender);
        counter.Hidden = true;
        counter.SetRound = 1;
        enemy.Field[1][0] = counter;
        enemy.Hand.Add(Card("S01-0002", "cost", defender));
        Fund(game.State.Players[actor], 10);
        Play(ref game, actor, "S02-0013", "lock");
        Assert.Equal("lock", Assert.Single(game.State.Players[defender].Relic!.AttachedCards).InstanceId);
        var start = game.State.Events.Count;
        Play(ref game, actor, "S01-0211", "copy", negate);
        var after = game.State.Players[defender];
        Assert.Equal("lock", Assert.Single(after.Relic!.AttachedCards).InstanceId);
        Assert.Empty(Assert.Single(after.ExtraRelics).AttachedCards);
        Assert.Equal(negate, after.Graveyard.Any(c => c.InstanceId == "cost"));
        Assert.Equal(!negate, game.State.Events.Skip(start).Any(e =>
            e.Type == "effect-failed" && e.Text.Contains("神圣伽锁")));
        Assert.DoesNotContain(game.State.Events.Skip(start), e => e.Type == "attach"
            || e.Type == "effect-result" && e.Text.Contains("神圣伽锁") && e.Text.Contains("结算完成"));
    }

    private static void Play(ref L12GameEngine game, int seat, string id, string key, bool negate = false)
    {
        game.State.Players[seat].Hand.Add(Card(id, key, seat));
        Send(ref game, seat, new("playCard", key, Row: 0, Slot: 1));
        Drain(ref game, key, negate);
    }

    private static void Drain(ref L12GameEngine game, string? key = null, bool negate = false)
    {
        for (var i = 0; game.State.PendingPrompts.Count > 0; i++)
        {
            Assert.True(i < 40);
            var q = game.State.PendingPrompts[0];
            if (q.Continuation == "effect-lethal-replacement") return;
            var pick = q.ValidChoices.Contains("pass") ? "pass" : q.ValidChoices.First();
            if (q.ValidChoices.Contains("mode:front")) pick = "mode:front";
            if (q.ValidChoices.Contains("host-A")) pick = key == "copy" ? "host-B" : "host-A";
            if (negate && q.Kind == "response" && q.ValidChoices.Contains("counter")
                && game.State.EffectStack.Last().SourceCardId == "S02-0013") pick = "counter";
            if (q.Kind == "response-target") pick = game.State.EffectStack.Last().StackItemId;
            if (q.SourceCardId == "S02-0011" && q.ValidChoices.Contains("ward"))
            {
                List<string> targets = key == "reverse" ? ["doomed", "ward"] : ["ward", "doomed"];
                Send(ref game, q.PlayerIndex, new("resolvePrompt", PromptId: q.PromptId, CardInstanceIds: targets));
                continue;
            }
            var multi = q.MinChoose > 1;
            Send(ref game, q.PlayerIndex, new("resolvePrompt", PromptId: q.PromptId,
                Choice: multi ? null : pick, CardInstanceIds: multi ? [.. q.ValidChoices.Take(q.MinChoose)] : null));
        }
    }

    private static L12CardInstance Card(string id, string instance, int owner)
    {
        var d = Catalog.Cards[id];
        return new() { CardId = id, InstanceId = instance, OwnerIndex = owner, Name = d.NameZh, CardType = d.CardType,
            IsCounterTactic = d.IsCounterTactic, Faction = d.Faction, ImageUrl = d.ImageUrl,
            Cost = d.Cost ?? 0, HasPrintedCost = d.Cost.HasValue, EffectText = d.Effect, Traits = [.. d.Traits],
            Profession = d.Profession, EffectiveProfession = d.Profession, BaseTroops = d.Troops ?? 0,
            Troops = d.Troops ?? 0, DisasterLevel = d.DisasterLevel ?? 0, TrialValue = d.TrialValue ?? 0, SummonRound = -1 };
    }

    private static void Send(ref L12GameEngine game, int player, L12Command command)
    {
        var result = game.Handle(player, command); Assert.True(result.Accepted, result.Error);
        var raw = game.SerializeFullState(); var hash = game.ComputeStateHash(); var revision = game.State.Revision;
        game = L12GameEngine.RestoreCheckpoint(Catalog, raw, game.RandomState!.Value, game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false, utcNow: () => Now);
        Assert.Equal(raw, game.SerializeFullState()); Assert.Equal(hash, game.ComputeStateHash()); Assert.Equal(revision, game.State.Revision);
    }

    private static void RejectWithoutMutation(L12GameEngine game, int actor, L12Command command)
    {
        var raw = game.SerializeFullState(); var hash = game.ComputeStateHash();
        var random = game.RandomState; var sequence = game.CardFactSignalSequence;
        Assert.False(game.Handle(actor, command).Accepted);
        Assert.Equal(raw, game.SerializeFullState()); Assert.Equal(hash, game.ComputeStateHash());
        Assert.Equal(random, game.RandomState); Assert.Equal(sequence, game.CardFactSignalSequence);
    }

}
