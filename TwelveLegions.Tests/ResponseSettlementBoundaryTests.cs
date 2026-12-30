using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class ResponseSettlementBoundaryTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T04:00:00Z");
    private L12GameEngine _game = null!;
    private L12PlayerState Player(int actor) => _game.State.Players[actor];
    private L12Prompt Prompt => Assert.Single(_game.State.PendingPrompts);

    private static L12CardInstance Card(string id, string instance, int owner)
    {
        var d = Catalog.Cards[id];
        return new()
        {
            CardId = id, InstanceId = instance, OwnerIndex = owner, Name = d.NameZh, CardType = d.CardType,
            IsCounterTactic = d.IsCounterTactic, Faction = d.Faction, ImageUrl = d.ImageUrl,
            Cost = d.Cost ?? 0, HasPrintedCost = d.Cost.HasValue, EffectText = d.Effect, Traits = [.. d.Traits],
            Profession = d.Profession, EffectiveProfession = d.Profession, BaseTroops = d.Troops ?? 0,
            Troops = d.Troops ?? 0, DisasterLevel = d.DisasterLevel ?? 0, SummonRound = -1,
        };
    }

    private void Create(int actor, string? master = null)
    {
        var basis = Catalog.DeckAt(0);
        if (master is not null)
            basis = new L12PresetDeckDefinition
            {
                Name = "战场选择", MasterId = master,
                CardIds = [.. basis.CardIds], MoraleIds = [.. basis.MoraleIds], SpecialIds = [],
            };
        _game = new(Catalog, "response-settlement", "LOCAL", 1010, ["甲", "乙"], [basis, basis],
            skipPreparation: true, disasterMode: "none", autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: 2, utcNow: () => Now);
        _game.State.ActivePlayer = actor;
        _game.State.FirstPlayer = 1 - actor;
        _game.State.Round = 3;
        _game.State.TurnSerial = 6;
        _game.State.Phase = L12Phase.Main;
        _game.State.PendingPrompts.Clear();
        foreach (var p in _game.State.Players)
        {
            foreach (var row in p.Field) Array.Clear(row);
            p.Hand.Clear();
            p.Graveyard.Clear();
            p.Library.Clear();
            p.Morale.Clear();
            p.MoraleDeck.Clear();
            for (int i = 0; i < 12; i++)
                p.Library.Add(Card("S01-0003", $"library-{p.PlayerIndex}-{i}", p.PlayerIndex));
            for (int i = 0; i < 6; i++)
                p.Morale.Add(new() { InstanceId = $"morale-{p.PlayerIndex}-{i}", CardId = "S01-01C1" });
        }
    }

    private void Send(int actor, L12Command command)
    {
        var result = _game.Handle(actor, command);
        Assert.True(result.Accepted, result.Error);
        var raw = _game.SerializeFullState();
        var hash = _game.ComputeStateHash();
        _game = L12GameEngine.RestoreCheckpoint(Catalog, raw, _game.RandomState!.Value,
            _game.CardFactSignalSequence, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, utcNow: () => Now);
        Assert.Equal(raw, _game.SerializeFullState());
        Assert.Equal(hash, _game.ComputeStateHash());
    }

    private void Choose(string choice)
    {
        var q = Prompt;
        Assert.Contains(choice, q.ValidChoices);
        var cmd = new L12Command("resolvePrompt", PromptId: q.PromptId, Choice: choice,
            ActivationId: q.ActivationId, SourceInstanceId: q.SourceInstanceId, SourceCardId: q.SourceCardId,
            Step: q.Step, CreatedRevision: q.CreatedRevision, Controller: q.Controller);
        Send(q.PlayerIndex, cmd);
        var raw = _game.SerializeFullState();
        Assert.False(_game.Handle(q.PlayerIndex, cmd).Accepted);
        Assert.Equal(raw, _game.SerializeFullState());
    }

    private void PassResponses()
    {
        for (int i = 0; _game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; i++)
        {
            Assert.True(i < 32);
            Choose("pass");
        }
    }

    private void SetCounter(int defender, string cardId)
    {
        Player(defender).Hand.Add(Card(cardId, "counter", defender));
        Send(defender, new("playCard", "counter", Row: 1, Slot: 0));
        Assert.True(Player(defender).Field[1][0]!.Hidden);
        Send(defender, new("endTurn"));
        Assert.Equal(1 - defender, _game.State.ActivePlayer);
    }

    [Theory]
    [InlineData(0, "S01-0016", false)] [InlineData(1, "S01-0016", false)]
    [InlineData(0, "S01-0016", true)] [InlineData(1, "S01-0016", true)]
    [InlineData(0, "S01-0019", false)] [InlineData(1, "S01-0019", false)]
    [InlineData(0, "S02-0106", false)] [InlineData(1, "S02-0106", false)]
    public void ExorcistObservesOnlyResolvedOpposingResponses(int defender, string cardId, bool negate)
    {
        int actor = 1 - defender;
        Create(defender);
        Player(defender).Hand.Add(Card("S01-0003", "discard", defender));
        Player(defender).Field[0][0] = Card("S01-0002", "target", defender);
        Player(actor).Field[0][0] = Card("S02-0001", "exorcist", actor);
        Player(actor).Hand.Add(Card("S01-0008", "spell", actor));
        if (negate)
        {
            var answer = Card("S01-0016", "answer", actor);
            answer.Hidden = true;
            Player(actor).Field[1][0] = answer;
            Player(actor).Hand.Add(Card("S01-0003", "answer-cost", actor));
        }
        SetCounter(defender, cardId);
        Send(actor, new("playCard", "spell"));
        Choose("pass");
        Choose("counter");
        if (cardId == "S01-0016") Choose("discard");
        if (cardId == "S01-0019") Choose("target");
        Assert.Equal(0, _game.State.ResponseWindow!.ConsecutivePasses);
        if (negate)
        {
            if (Prompt.PlayerIndex != actor) Choose("pass");
            Choose("answer");
            Choose("answer-cost");
        }
        PassResponses();
        Assert.Single(Player(defender).Graveyard, c => c.InstanceId == "counter");
        if (cardId == "S01-0016") Assert.Single(Player(defender).Graveyard, c => c.InstanceId == "discard");
        Assert.Equal(2, Player(actor).Morale.Count(m => m.Tapped));
        if (negate)
        {
            Assert.Single(Player(actor).Graveyard, c => c.InstanceId == "answer-cost");
            Assert.Empty(_game.State.PendingPrompts);
            Assert.Equal("exorcist", Player(actor).Field[0][0]?.InstanceId);
            return;
        }
        Assert.Equal(actor, Prompt.PlayerIndex);
        Choose("mode:use");
        PassResponses();
        Assert.Single(Player(actor).Hand, c => c.InstanceId == "exorcist");
        Assert.Empty(_game.State.PendingPrompts);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void TrojanPlacementOffersReturnOnceAndExpiryDoesNot(int defender)
    {
        int actor = 1 - defender;
        Create(defender);
        Player(actor).Field[0][0] = Card("S02-0004", "attacker", actor);
        Player(actor).Field[0][1] = Card("S02-0001", "exorcist", actor);
        SetCounter(defender, "S02-0523");
        Send(actor, new("attack", "attacker", Target: new("master")));
        PassResponses();
        Send(defender, new("resolveDefense", CardInstanceIds: []));
        PassResponses();
        Choose("mode:use");
        Choose("1:1");
        PassResponses();
        Assert.Equal("counter", Player(actor).Field[1][1]?.InstanceId);
        Assert.Equal(actor, Prompt.PlayerIndex);
        Choose("mode:none");
        PassResponses();
        Send(actor, new("endTurn"));
        PassResponses();
        Send(defender, new("endTurn"));
        PassResponses();
        Assert.Empty(_game.State.PendingPrompts);
        Assert.Single(Player(defender).Graveyard, c => c.InstanceId == "counter");
        Assert.Equal("exorcist", Player(actor).Field[0][1]?.InstanceId);
    }

    [Theory]
    [InlineData(0, "S01-0019")] [InlineData(1, "S01-0019")]
    [InlineData(0, "S01-0120")] [InlineData(1, "S01-0120")]
    [InlineData(0, "S01-0016")] [InlineData(1, "S01-0016")]
    [InlineData(0, "S02-0005")] [InlineData(1, "S02-0005")]
    public void CancellationBeforePaymentPreservesTheFirstPass(int defender, string cardId)
    {
        int actor = 1 - defender;
        Create(actor);
        Player(actor).Field[0][0] = Card("S01-0002", "attacker", actor);
        Player(defender).Field[1][1] = Card("S01-0002", "target", defender);
        Player(defender).Hand.Add(Card("S01-0003", "discard", defender));
        var response = Card(cardId, "response", defender);
        if (cardId == "S02-0005") Player(defender).Hand.Add(response);
        else
        {
            response.Hidden = true;
            Player(defender).Field[1][0] = response;
        }
        Send(actor, new("attack", "attacker", Target: new("master")));
        Choose("pass");
        var stackId = Assert.Single(_game.State.EffectStack).StackItemId;
        Assert.Equal(1, _game.State.ResponseWindow!.ConsecutivePasses);
        Choose("response");
        Choose(Prompt.ValidChoices.Contains("skip") ? "skip" : "cancel");
        Assert.Equal(defender, Prompt.PlayerIndex);
        Assert.Equal(stackId, Assert.Single(_game.State.EffectStack).StackItemId);
        Assert.Equal(6, Player(defender).Morale.Count);
        Assert.Contains(Player(defender).Hand, c => c.InstanceId == "discard");
        if (cardId == "S02-0005") Assert.Contains(Player(defender).Hand, c => c.InstanceId == "response");
        else Assert.True(Player(defender).Field[1][0]!.Hidden);
        Assert.Equal(1, _game.State.ResponseWindow!.ConsecutivePasses);
        Choose("pass");
        Assert.DoesNotContain(_game.State.PendingPrompts, q => q.Kind == "response" && q.StackItemId == stackId);
        Assert.DoesNotContain(_game.State.EffectStack, item => item.StackItemId == stackId);
    }

    public static IEnumerable<object[]> InfiltratorCases()
    {
        foreach (var ability in new[] { "lijing", "palaceExchange", "hippolytaRevive" })
        foreach (int actor in new[] { 0, 1 })
        foreach (var mode in new[] { "both", "full", "no-ring", "front-only" })
            yield return [ability, actor, mode];
    }

    [Theory, MemberData(nameof(InfiltratorCases))]
    public void EffectEntryUsesTheChosenBattlefieldOnlyWhenFactionAndSlotsAllow(string ability, int actor, string mode)
    {
        int enemy = 1 - actor;
        Create(actor, ability == "hippolytaRevive" ? "ST05-M1" : "S01-01D1");
        var p = Player(actor);
        if (mode != "no-ring") p.Relic = Card("S02-0008", "ring", actor);
        if (mode == "full")
            for (int i = 0; i < 6; i++) p.Field[i / 3][i % 3] = Card("S01-0003", $"unit-{i}", actor);
        if (mode == "front-only") _game.State.ActiveDisaster = Card("S01-DS03", "land", actor);
        var spy = Card("S01-0004", "spy", actor);
        if (ability == "lijing")
        {
            p.Field[0][0] = null;
            p.Library[0] = spy;
            p.Hand.Add(Card("S01-0103", "general", actor));
            Send(actor, new("playCard", "general", Row: 0, Slot: 0));
            Choose("mode:use");
            PassResponses();
            if (mode == "no-ring")
            {
                Assert.DoesNotContain("recruit", Prompt.ValidChoices);
                Choose("top");
                Assert.Equal("spy", Player(actor).Library[0].InstanceId);
                return;
            }
            Choose("recruit");
        }
        else
        {
            p.Graveyard.Add(spy);
            if (ability == "hippolytaRevive")
            {
                p.Field[0][0] = Card("S02-0510", "queen", actor);
                p.Hand.Add(Card("S01-0003", "cost", actor));
                var activate = new L12Command("activateAbility", "queen", Ability: ability);
                if (mode == "no-ring")
                {
                    var raw = _game.SerializeFullState();
                    Assert.False(_game.Handle(actor, activate).Accepted);
                    Assert.Equal(raw, _game.SerializeFullState());
                    return;
                }
                Send(actor, activate);
                Choose("cost");
            }
            else
            {
                Player(enemy).Field[0][0] = Card("S01-0003", "victim", enemy);
                Send(actor, new("activateAbility", $"master-{actor}", Ability: ability));
                Choose("victim");
                PassResponses();
                if (mode == "no-ring")
                {
                    Assert.Empty(_game.State.PendingPrompts);
                    Assert.Contains(Player(actor).Graveyard, card => card.InstanceId == spy.InstanceId);
                    Assert.Equal(3, Player(actor).ReturnedMoraleThisTurn);
                    return;
                }
            }
            Choose("spy");
        }
        while (Prompt.ValidChoices.Any(id => id.StartsWith("morale-")))
            Choose(Prompt.ValidChoices.First(id => id.StartsWith("morale-")));
        if (mode != "full")
        {
            Assert.Contains($"battlefield:{actor}", Prompt.ValidChoices);
            Choose($"battlefield:{enemy}");
        }
        Assert.Equal(enemy.ToString(), Prompt.Data.GetValueOrDefault("targetPlayerIndex"));
        if (mode == "front-only") Assert.DoesNotContain(Prompt.ValidChoices, s => s.StartsWith("1:"));
        Choose("0:1");
        PassResponses();
        var entered = Player(enemy).Field[0][1];
        Assert.Equal("spy", entered?.InstanceId);
        Assert.Equal(actor, entered!.OwnerIndex);
        Assert.True(entered.Tapped);
        Assert.DoesNotContain(Player(actor).Field.SelectMany(r => r), c => c?.InstanceId == "spy");
        Assert.DoesNotContain(Player(actor).Graveyard.Concat(Player(actor).Library), c => c.InstanceId == "spy");
        if (ability == "hippolytaRevive")
        {
            Assert.Single(Player(actor).Graveyard, c => c.InstanceId == "cost");
            Assert.Equal(3, Player(actor).Morale.Count(m => m.Tapped));
        }
        else Assert.Equal(ability == "lijing" ? 1 : 3, Player(actor).ReturnedMoraleThisTurn);
    }
}
