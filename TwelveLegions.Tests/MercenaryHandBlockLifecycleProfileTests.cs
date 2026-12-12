using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class MercenaryHandBlockLifecycleProfileTests
{
    private const string AbilityId = "S01-0002:ability:reaction:a472c4e7c34abf4b";
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Fact]
    [L12AbilityEvidence(AbilityId, "normal", "reconnect", "duplicate-submit", "presentation-consumers")]
    public void PaidHandBlockSurvivesRestoreAndBlocksExactlyOnce()
    {
        var (game, attacker, target, mercenary) = Prepare(72530);
        var prompt = BeginAttackAndFindMercenaryPrompt(game, attacker, target, mercenary);
        var result = game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: mercenary.InstanceId));
        Assert.True(result.Accepted, result.Error);
        Assert.Contains(game.State.Players[1].Graveyard, card => card.InstanceId == mercenary.InstanceId);
        Assert.Contains(game.State.EffectStack, item => item.Trigger == "response-block");

        game = Restore(game);
        Assert.False(game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: mercenary.InstanceId)).Accepted);
        PassAll(game);

        Assert.NotNull(FindField(game.State.Players[1], target.InstanceId));
        Assert.Single(game.State.Players[1].Graveyard, card => card.InstanceId == mercenary.InstanceId);
        Assert.Single(game.State.Events, entry => entry.Type == "defense"
            && entry.Cards.Any(card => card.InstanceId == mercenary.InstanceId));
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectResultStatus == "resolved"
            && entry.Cards.Any(card => card.InstanceId == mercenary.InstanceId));
    }

    [Fact]
    [L12AbilityEvidence(AbilityId, "payment-cancel")]
    public void PassingResponseWindowDoesNotPaySelfDiscardCost()
    {
        var (game, attacker, target, mercenary) = Prepare(72531);
        var prompt = BeginAttackAndFindMercenaryPrompt(game, attacker, target, mercenary);
        var result = game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "pass"));
        Assert.True(result.Accepted, result.Error);
        PassAll(game);

        Assert.Contains(game.State.Players[1].Hand, card => card.InstanceId == mercenary.InstanceId);
        Assert.DoesNotContain(game.State.Players[1].Graveyard, card => card.InstanceId == mercenary.InstanceId);
        Assert.Null(FindField(game.State.Players[1], target.InstanceId));
    }

    [Fact]
    [L12AbilityEvidence(AbilityId, "negated")]
    public void NegatedBlockKeepsPaidDiscardAndAttackContinues()
    {
        var (game, attacker, target, mercenary) = Prepare(72532);
        var prompt = BeginAttackAndFindMercenaryPrompt(game, attacker, target, mercenary);
        var result = game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: mercenary.InstanceId));
        Assert.True(result.Accepted, result.Error);
        Assert.Single(game.State.EffectStack, item => item.Trigger == "response-block").Negated = true;
        PassAll(game);

        Assert.Contains(game.State.Players[1].Graveyard, card => card.InstanceId == mercenary.InstanceId);
        Assert.Null(FindField(game.State.Players[1], target.InstanceId));
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectResultStatus == "negated"
            && entry.Cards.Any(card => card.InstanceId == mercenary.InstanceId));
    }

    [Fact]
    [L12AbilityEvidence(AbilityId, "target-invalidated")]
    public void MissingAttackStackTargetFailsBlockWithoutBindingAnotherItem()
    {
        var (game, attacker, target, mercenary) = Prepare(72533);
        var prompt = BeginAttackAndFindMercenaryPrompt(game, attacker, target, mercenary);
        var result = game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: mercenary.InstanceId));
        Assert.True(result.Accepted, result.Error);
        var block = Assert.Single(game.State.EffectStack, item => item.Trigger == "response-block");
        var declaredAttackId = Assert.Single(block.Targets);
        game.State.EffectStack.RemoveAll(item => item.StackItemId == declaredAttackId);
        PassAll(game);

        Assert.Contains(game.State.Players[1].Graveyard, card => card.InstanceId == mercenary.InstanceId);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-failed"
            && entry.Text.Contains("响应目标已经离开堆叠", StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "defense"
            && entry.Cards.Any(card => card.InstanceId == mercenary.InstanceId));
    }

    [Fact]
    [L12AbilityEvidence(AbilityId, "landlord-coercion", "paid-cost-not-refunded")]
    public void LandlordsCoercionMayInvalidateMercenaryBlockWithoutRefundingItsDiscard()
    {
        var (game, attacker, target, mercenary) = Prepare(72534);
        var landlord = Card("S02-0015", "mercenary-profile-landlord", 0);
        landlord.Hidden = true;
        landlord.SetRound = 0;
        game.State.Players[0].Field[1][0] = landlord;

        var prompt = BeginAttackAndFindMercenaryPrompt(game, attacker, target, mercenary);
        var result = game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: mercenary.InstanceId));
        Assert.True(result.Accepted, result.Error);

        var landlordPrompt = FindResponsePrompt(game, landlord.InstanceId);
        result = game.Handle(0, new L12Command("resolvePrompt", PromptId: landlordPrompt.PromptId,
            Choice: landlord.InstanceId));
        Assert.True(result.Accepted, result.Error);
        var discardPrompt = FindPrompt(game,
            candidate => candidate.Data.GetValueOrDefault("action") == "s2-landlord-extra-discard",
            "〈地主的胁迫〉未进入额外弃牌结算");
        Assert.Equal("s2-landlord-extra-discard", discardPrompt.Data["action"]);
        result = game.Handle(1, new L12Command("resolvePrompt", PromptId: discardPrompt.PromptId,
            Choice: "decline"));
        Assert.True(result.Accepted, result.Error);
        PassAll(game);

        Assert.Single(game.State.Players[1].Graveyard,
            card => card.InstanceId == mercenary.InstanceId);
        Assert.Contains(game.State.Players[0].Graveyard,
            card => card.InstanceId == landlord.InstanceId);
        Assert.Null(FindField(game.State.Players[1], target.InstanceId));
    }

    [Fact]
    [L12AbilityEvidence(AbilityId, "landlord-coercion-paid", "paid-cost-not-refunded")]
    public void LandlordsCoercionPaidExtraDiscardKeepsMercenaryBlockValid()
    {
        var (game, attacker, target, mercenary) = Prepare(72535);
        var landlord = Card("S02-0015", "mercenary-profile-landlord-paid", 0);
        var extra = Card("S01-0001", "mercenary-profile-landlord-extra", 1);
        landlord.Hidden = true;
        landlord.SetRound = 0;
        game.State.Players[0].Field[1][0] = landlord;
        game.State.Players[1].Hand.Add(extra);

        var prompt = BeginAttackAndFindMercenaryPrompt(game, attacker, target, mercenary);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: mercenary.InstanceId)).Accepted);
        var landlordPrompt = FindResponsePrompt(game, landlord.InstanceId);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: landlordPrompt.PromptId,
            Choice: landlord.InstanceId)).Accepted);
        var discardPrompt = FindPrompt(game,
            candidate => candidate.Data.GetValueOrDefault("action") == "s2-landlord-extra-discard",
            "〈地主的胁迫〉未进入额外弃牌结算");
        Assert.Contains(extra.InstanceId, discardPrompt.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: discardPrompt.PromptId,
            Choice: extra.InstanceId)).Accepted);
        PassAll(game);

        Assert.NotNull(FindField(game.State.Players[1], target.InstanceId));
        Assert.Single(game.State.Players[1].Graveyard, card => card.InstanceId == mercenary.InstanceId);
        Assert.Single(game.State.Players[1].Graveyard, card => card.InstanceId == extra.InstanceId);
    }

    [Theory]
    [InlineData("mercenary", 2, "pay")]
    [InlineData("mercenary", 2, "reverse")]
    [InlineData("mercenary", 3, "decline")]
    [InlineData("mercenary", 1, "short")]
    [InlineData("mercenary", 0, "short")]
    [InlineData("mercenary", 2, "departed")]
    [InlineData("support", 2, "pay")]
    [InlineData("support", 2, "decline")]
    [InlineData("support", 1, "short")]
    [InlineData("block", 2, "reverse")]
    [InlineData("block", 2, "decline")]
    [InlineData("block", 1, "short")]
    [InlineData("mercenary", 2, "pay", false, 2)]
    [InlineData("mercenary", 1, "short", false, 2)]
    [InlineData("block", 2, "decline", false, 2)]
    [InlineData("support", 2, "reverse", false, 2)]
    [InlineData("mercenary", 3, "pay", true, 2)]
    [InlineData("mercenary", 2, "short", true, 2)]
    [InlineData("mercenary", 3, "decline", true, 2)]
    [InlineData("support", 3, "reverse", true, 2)]
    [InlineData("block", 3, "pay", true, 2)]
    [InlineData("mercenary", 2, "pay", true, 2, true)]
    public void StackedDefenseDiscardIsOneExclusivePayment(string defense, int extras, string mode,
        bool richard = true, int landlords = 1, bool negateOne = false)
    {
        var (game, basic, target, mercenary) = Prepare(72535);
        var attacker = richard ? Card("S02-0608", "king", 0) : basic;
        attacker.SummonRound = -1;
        var landlord = Card("S02-0015", "landlord", 0);
        landlord.Hidden = true;
        landlord.SetRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        game.State.Players[0].Field[1][0] = landlord;
        var second = Card("S02-0015", "second-landlord", 0);
        second.Hidden = true;
        second.SetRound = 0;
        if (landlords == 2) game.State.Players[0].Field[1][1] = second;
        var remaining = landlords - (negateOne ? 1 : 0);
        var required = remaining + (richard ? 1 : 0);
        var defender = game.State.Players[1];
        var hp = defender.Hp;
        if (defense != "mercenary") defender.Hand.Clear();
        if (defense == "block")
        {
            defender.Field[0][0] = null;
            defender.Hand.Add(Card("S01-0104", "blocker", 1, 9000));
        }
        if (defense == "support")
            defender.Field[1][0] = Card("S01-0104", "supporter", 1, 9000);
        for (var i = 0; i < extras; i++)
            defender.Hand.Add(Card("S01-0001", $"extra-{i}", 1));

        void Send(int seat, L12Command command)
        {
            var result = game.Handle(seat, command);
            Assert.True(result.Accepted, result.Error);
        }
        Send(0, new("attack", attacker.InstanceId, Target: defense == "block"
            ? new("master") : new("legion", target.InstanceId)));
        var declared = false;
        var responded = 0;
        var negated = false;
        var paid = mode is "pay" or "reverse";
        var prompted = false;
        for (var i = 0; i < 80; i++)
        {
            if (game.State.PendingPrompts.FirstOrDefault() is not { } p)
            {
                if (declared || game.State.PendingDefense is null) break;
                Assert.NotEqual("mercenary", defense);
                Send(1, new("resolveDefense", CardInstanceIds: [defense == "block" ? "blocker" : "supporter"]));
                declared = true;
                continue;
            }
            if (p.Kind == "trigger-order")
            {
                Send(p.PlayerIndex, new("resolvePrompt", PromptId: p.PromptId, CardInstanceIds: [.. p.ValidChoices]));
                continue;
            }
            if (p.Kind == "discard-or-decline")
            {
                Assert.True(declared && responded == landlords && negated == negateOne);
                Assert.False(prompted);
                prompted = true;
                Assert.NotEqual("short", mode);
                Assert.Equal(1, p.PlayerIndex);
                Assert.Equal(required, p.MinChoose);
                Assert.Equal(required, p.MaxChoose);
                Assert.DoesNotContain("blocker", p.ValidChoices);
                Assert.DoesNotContain(mercenary.InstanceId, p.ValidChoices);
                Assert.Contains("decline", p.ValidChoices);
                Assert.Contains("地主的胁迫", p.Text);
                Assert.Equal(richard, p.Text.Contains("狮心王理查一世"));
                Assert.Equal(remaining == 2, p.Presentation!.Title.Contains("〈地主的胁迫〉×2"));
                Assert.NotEqual("instant", p.Data.GetValueOrDefault("choiceMode"));
                Assert.Single(game.SnapshotFor(1).Prompts);
                Assert.Equal($"额外弃置{required}张手牌", p.Presentation?.Situation);
                Assert.Equal(defense == "support" ? "放弃则本次支援无效。" : "放弃则本次抵挡无效。", p.Presentation?.Instruction);
                Assert.Equal("放弃", p.ChoiceLabels["decline"]);
                Assert.Empty(p.Presentation!.ChoiceConsequences);
                Assert.Empty(game.SnapshotFor(0).Prompts);
                Assert.Empty(game.SnapshotForSpectator().Prompts);
                foreach (var snapshot in new[] { game.SnapshotFor(0), game.SnapshotFor(1), game.SnapshotForSpectator() })
                {
                    var pending = Assert.IsType<L12PendingDefense>(snapshot.PendingDefense);
                    Assert.Equal(required, pending.DefenseExtraDiscardRequired);
                    Assert.Equal(required, pending.DefenseExtraDiscardSources!.Count);
                    Assert.Equal(remaining, pending.DefenseExtraDiscardSources.Count(name => name == "地主的胁迫"));
                }
                var original = game.SerializeFullState();
                void Reject(L12Command bad)
                {
                    Assert.False(game.Handle(1, bad).Accepted);
                    Assert.Equal(original, game.SerializeFullState());
                }
                foreach (var ids in new List<string>[]
                {
                    [], ["extra-0"], ["extra-0", "extra-0"], ["extra-0", "decline"],
                    ["decline", "extra-0"], ["extra-0", "blocker"], ["extra-0", "unknown"],
                    ["extra-0", "extra-1", "extra-0"], ["decline", "decline"],
                })
                    Reject(new("resolvePrompt", PromptId: p.PromptId, CardInstanceIds: ids));
                Reject(new("resolvePrompt", PromptId: p.PromptId, Choice: "decline", CardInstanceIds: ["extra-0"]));
                Reject(new("resolvePrompt", PromptId: p.PromptId, Choice: "extra-0", CardInstanceIds: ["extra-0", "extra-1"]));

                if (mode == "departed")
                {
                    // Fault injection after a real prompt. The second card has gone,
                    // so charging the still-present first card would be a partial payment.
                    var gone = defender.Hand.Single(card => card.InstanceId == "extra-1");
                    defender.Hand.Remove(gone);
                    defender.Library.Add(gone);
                }
                var selection = Enumerable.Range(0, required).Select(n => $"extra-{n}").ToList();
                if (required == 3)
                {
                    Reject(new("resolvePrompt", PromptId: p.PromptId, CardInstanceIds: ["extra-0", "extra-1"]));
                    Reject(new("resolvePrompt", PromptId: p.PromptId, CardInstanceIds: ["extra-0", "decline", "extra-2"]));
                }
                if (mode == "decline") selection = ["decline"];
                if (mode == "reverse") selection.Reverse();
                var command = new L12Command("resolvePrompt", PromptId: p.PromptId, CardInstanceIds: selection);
                var restored = Restore(game);
                Send(1, command);
                Assert.True(restored.Handle(1, command).Accepted);
                Assert.Equal(game.SerializeFullState(), restored.SerializeFullState());
                var after = game.SerializeFullState();
                Assert.False(game.Handle(1, command).Accepted);
                Assert.Equal(after, game.SerializeFullState());
                if (paid)
                    Assert.Equal(selection, defender.Graveyard.Where(c => c.InstanceId.StartsWith("extra-")).Select(c => c.InstanceId));
                continue;
            }

            var choice = p.Kind == "response" ? "pass" : p.ValidChoices.Contains("mode:none") ? "mode:none" : p.ValidChoices.First();
            if (p.Kind == "response" && !declared && p.ValidChoices.Contains(mercenary.InstanceId))
            {
                choice = mercenary.InstanceId;
                declared = true;
            }
            else if (p.Kind == "response" && declared && responded < landlords
                && p.ValidChoices.Contains(responded == 0 ? landlord.InstanceId : second.InstanceId))
            {
                choice = responded++ == 0 ? landlord.InstanceId : second.InstanceId;
                if (negateOne && responded == landlords)
                {
                    var negate = Card("S01-0016", "negate", 1);
                    negate.Hidden = true;
                    negate.SetRound = 0;
                    defender.Field[1][2] = negate;
                    defender.Hand.Add(Card("S01-0001", "negate-cost", 1));
                }
            }
            else if (negateOne && !negated && p.Kind == "response" && p.ValidChoices.Contains("negate"))
            {
                choice = "negate";
                negated = true;
            }
            else if (negated && p.ValidChoices.Contains("negate-cost")) choice = "negate-cost";
            Send(p.PlayerIndex, new("resolvePrompt", PromptId: p.PromptId, Choice: choice));
        }
        Assert.True(declared && responded == landlords && negated == negateOne);
        if (negateOne)
        {
            Assert.Single(defender.Graveyard, c => c.InstanceId == "negate-cost");
            Assert.Single(game.State.Events, e => e.Type == "effect-result" && e.EffectResultStatus == "negated"
                && e.Cards.Any(c => c.InstanceId == second.InstanceId || c.InstanceId == landlord.InstanceId));
        }
        Assert.Equal(mode != "short", prompted);
        PassAll(game);
        var amount = paid ? required : 0;
        Assert.Equal(amount, defender.Graveyard.Count(c => c.InstanceId.StartsWith("extra-")));
        Assert.Equal(amount, game.State.Events.Count(e => e.Type == "discard" && e.Cards.Any(c => c.InstanceId.StartsWith("extra-"))));
        Assert.Equal(extras - amount - (mode == "departed" ? 1 : 0), defender.Hand.Count(c => c.InstanceId.StartsWith("extra-")));
        if (defense == "mercenary") Assert.Single(defender.Graveyard, c => c.InstanceId == mercenary.InstanceId);
        Assert.Equal(paid, defense == "block" ? defender.Hp == hp : FindField(defender, target.InstanceId) is not null);
    }

    [Fact]
    public void DeclinedMercenaryTaxDoesNotChargeTheLandlordAgainForSupport()
    {
        var (game, _, target, mercenary) = Prepare(72535);
        var attacker = Card("S02-0608", "richard", 0);
        attacker.SummonRound = -1;
        game.State.Players[0].Field[0][0] = attacker;
        var landlord = Card("S02-0015", "landlord", 0);
        landlord.Hidden = true;
        landlord.SetRound = 0;
        game.State.Players[0].Field[1][0] = landlord;
        var defender = game.State.Players[1];
        defender.Hand.AddRange([Card("S01-0001", "first", 1), Card("S01-0001", "second", 1)]);
        defender.Field[1][0] = Card("S01-0104", "supporter", 1, 9000);

        void Send(int seat, L12Command command)
        {
            var result = game.Handle(seat, command);
            Assert.True(result.Accepted, result.Error);
        }
        Send(0, new("attack", attacker.InstanceId, Target: new("legion", target.InstanceId)));
        var order = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("trigger-order", order.Kind);
        Send(0, new("resolvePrompt", PromptId: order.PromptId, CardInstanceIds: [.. order.ValidChoices]));
        foreach (var id in new[] { mercenary.InstanceId, landlord.InstanceId })
        {
            var response = FindResponsePrompt(game, id);
            Send(response.PlayerIndex, new("resolvePrompt", PromptId: response.PromptId, Choice: id));
        }
        var two = FindPrompt(game, p => p.Kind == "discard-or-decline", "等待抵挡费用");
        Assert.Equal(2, two.MinChoose);
        Send(1, new("resolvePrompt", PromptId: two.PromptId, Choice: "decline"));
        for (var i = 0; i < 20 && game.State.PendingPrompts.FirstOrDefault() is { } p; i++)
            Send(p.PlayerIndex, new("resolvePrompt", PromptId: p.PromptId, Choice: p.Kind == "response" ? "pass" : p.ValidChoices.First()));
        Send(1, new("resolveDefense", SupportInstanceId: "supporter"));
        var one = FindPrompt(game, p => p.Kind == "discard-or-decline", "等待支援费用");
        Assert.Equal(1, one.MinChoose);
        Assert.DoesNotContain("地主的胁迫", one.Text);
        Send(1, new("resolvePrompt", PromptId: one.PromptId, Choice: "first"));
        PassAll(game);
        Assert.NotNull(FindField(defender, target.InstanceId));
        Assert.Single(defender.Hand, c => c.InstanceId == "second");
        Assert.Single(defender.Graveyard, c => c.InstanceId == "first");
    }

    private static L12Prompt BeginAttackAndFindMercenaryPrompt(L12GameEngine game,
        L12CardInstance attacker, L12CardInstance target, L12CardInstance mercenary)
    {
        var result = game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", target.InstanceId)));
        Assert.True(result.Accepted, result.Error);
        for (var count = 0; count < 50; count++)
        {
            var prompt = Assert.Single(game.State.PendingPrompts);
            if (prompt.Kind == "response" && prompt.ValidChoices.Contains(mercenary.InstanceId)) return prompt;
            result = game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                Choice: prompt.Kind == "response" ? "pass"
                    : prompt.ValidChoices.Contains("skip") ? "skip"
                    : prompt.ValidChoices.Contains("no") ? "no" : prompt.ValidChoices.First()));
            Assert.True(result.Accepted, result.Error);
        }
        throw new Xunit.Sdk.XunitException("未进入佣兵部队手牌响应窗口");
    }

    private static void PassAll(L12GameEngine game)
    {
        for (var count = 0; count < 100; count++)
        {
            if (game.State.PendingPrompts.FirstOrDefault() is { } prompt)
            {
                var choice = prompt.Kind == "response" ? "pass"
                    : prompt.ValidChoices.Contains("no") ? "no"
                    : prompt.ValidChoices.Contains("skip") ? "skip" : prompt.ValidChoices.First();
                var result = game.Handle(prompt.PlayerIndex,
                    new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
                Assert.True(result.Accepted, result.Error);
                continue;
            }
            if (game.State.PendingDefense is not null)
            {
                var result = game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: []));
                Assert.True(result.Accepted, result.Error);
                continue;
            }
            if (game.State.EffectStack.Count == 0) break;
        }
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.Empty(game.State.DeferredEffectStack);
        Assert.Empty(game.State.PendingActivations);
        Assert.Empty(game.State.PendingTriggerBatches);
        Assert.Empty(game.State.PendingTriggerStackCandidates);
        Assert.Null(game.State.PendingDefense);
    }

    private static L12Prompt FindResponsePrompt(L12GameEngine game, string responseInstanceId)
        => FindPrompt(game,
            prompt => prompt.Kind == "response" && prompt.ValidChoices.Contains(responseInstanceId),
            "佣兵部队抵挡未建立可供〈地主的胁迫〉响应的权威时点");

    private static L12Prompt FindPrompt(
        L12GameEngine game,
        Func<L12Prompt, bool> predicate,
        string failure)
    {
        for (var count = 0; count < 100; count++)
        {
            if (game.State.PendingPrompts.FirstOrDefault() is not { } prompt) break;
            if (predicate(prompt)) return prompt;
            var choice = prompt.Kind == "response" ? "pass"
                : prompt.ValidChoices.Contains("no") ? "no"
                : prompt.ValidChoices.Contains("skip") ? "skip" : prompt.ValidChoices.First();
            var result = game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
            Assert.True(result.Accepted, result.Error);
        }
        throw new Xunit.Sdk.XunitException(failure);
    }

    private static (L12GameEngine Game, L12CardInstance Attacker, L12CardInstance Target,
        L12CardInstance Mercenary) Prepare(int seed)
    {
        var game = new L12GameEngine(Catalog, "mercenary-hand-block", "MERCENARY-BLOCK", seed,
            ["甲", "乙"], [0, 0], skipPreparation: true, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: 2);
        game.State.ActiveDisaster = null;
        foreach (var player in game.State.Players)
        {
            player.Field[0] = new L12CardInstance?[3];
            player.Field[1] = new L12CardInstance?[3];
            player.Hand.Clear();
            player.Graveyard.Clear();
            player.Morale.Clear();
        }
        var attacker = Card("S01-0001", "mercenary-profile-attacker", 0, 9000);
        var target = Card("S01-0102", "mercenary-profile-target", 1, 1000);
        var mercenary = Card("S01-0002", "mercenary-profile-response", 1);
        attacker.SummonRound = target.SummonRound = -1;
        game.State.Players[0].Field[0][0] = attacker;
        game.State.Players[1].Field[0][0] = target;
        game.State.Players[1].Hand.Add(mercenary);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;
        return (game, attacker, target, mercenary);
    }

    private static L12CardInstance? FindField(L12PlayerState player, string instanceId)
        => player.Field.SelectMany(row => row).FirstOrDefault(card => card?.InstanceId == instanceId);

    private static L12GameEngine Restore(L12GameEngine game)
        => L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);

    private static L12CardInstance Card(string cardId, string instanceId, int ownerIndex, int? troops = null)
    {
        var definition = Catalog.Cards[cardId];
        return new L12CardInstance
        {
            InstanceId = instanceId,
            CardId = definition.Id,
            Name = definition.NameZh,
            CardType = definition.CardType,
            Faction = definition.Faction,
            ImageUrl = definition.ImageUrl,
            Cost = definition.Cost ?? 0,
            HasPrintedCost = definition.Cost is not null,
            EffectText = definition.Effect,
            Traits = [.. definition.Traits],
            Profession = definition.Profession,
            BaseTroops = troops ?? definition.Troops ?? 0,
            Troops = troops ?? definition.Troops ?? 0,
            OwnerIndex = ownerIndex,
        };
    }
}
