using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    // Keep one continuous engine as the reference. Only the second engine reconnects.
    private sealed class ReconnectingPair(L12GameEngine live)
    {
        private L12GameEngine copy = RestoreWithReport(live);

        private static L12GameEngine RestoreWithReport(L12GameEngine source)
        {
            var restored = RestoreInteraction(source);
            // MatchRecorder persists the optional report separately from the authoritative state.
            restored.RestoreReport(source.EncodeReport());
            return restored;
        }

        public void Step(int actor, L12Command command, bool accept = true)
        {
            copy = RestoreWithReport(copy);
            var before = accept ? null : live.SerializeFullState();
            var a = live.Handle(actor, command);
            var b = copy.Handle(actor, command);
            Assert.True(a.Accepted == accept, $"{command.Type} p{actor}: {a.Error}");
            Assert.Equal(a.Accepted, b.Accepted);
            Assert.Equal(a.Error, b.Error);
            if (!accept) Assert.Equal(before, live.SerializeFullState());
            Assert.Equal(live.SerializeFullState(), copy.SerializeFullState());
            Assert.Equal(live.ComputeStateHash(), copy.ComputeStateHash());
            Assert.Equal(live.EncodeReport(), copy.EncodeReport());
            Assert.Equal(live.RandomState, copy.RandomState);
            Assert.Equal(live.RandomDrawCount, copy.RandomDrawCount);
            Assert.Equal(live.CardFactSignalSequence, copy.CardFactSignalSequence);
            foreach (var seat in new[] { 0, 1 })
                Assert.Equal(JsonSerializer.Serialize(live.SnapshotFor(seat)), JsonSerializer.Serialize(copy.SnapshotFor(seat)));
            Assert.Equal(JsonSerializer.Serialize(live.SnapshotForSpectator()), JsonSerializer.Serialize(copy.SnapshotForSpectator()));
        }

        public void Resolve(int actor, L12Command command, Func<L12Prompt, List<string>?>? choose = null)
        {
            Step(actor, command);
            for (var n = 0; n < 80; n++)
            {
                if (live.State.PendingPrompts.FirstOrDefault() is not { } p)
                {
                    Assert.Empty(live.State.EffectStack);
                    Assert.Empty(live.State.PendingActivations);
                    return;
                }
                var selection = choose?.Invoke(p) ?? (p.ValidChoices.Contains("pass")
                    ? ["pass"] : SelectChoices(live, p, "minimum"));
                var reply = BuildPromptCommand(p, selection);
                Step(1 - p.PlayerIndex, reply, false);
                Step(p.PlayerIndex, reply);
                Step(p.PlayerIndex, reply, false);
            }
            Assert.Fail("回连后询问未结束");
        }
    }

    private static L12GameEngine Round16Game(int actor, string master = "S03-01M1", int seed = 122616)
    {
        var deck = Catalog.DeckAt(0);
        var actorDeck = new L12PresetDeckDefinition
        {
            Name = "换座对抗", MasterId = master, CardIds = [.. deck.CardIds],
            MoraleIds = [.. deck.MoraleIds], SpecialIds = [.. deck.SpecialIds]
        };
        var game = new L12GameEngine(Catalog, $"interaction-round16-{actor}", "R16", seed,
            ["甲", "乙"], actor == 0 ? [actorDeck, deck] : [deck, actorDeck], skipPreparation:true,
            disasterMode:"none", autoPassEmptyResponses:true, concealHiddenResponseAvailability:false,
            stateFormatVersion:L12PersistenceContract.CurrentStateFormatVersion);
        game.State.ActivePlayer = game.State.FirstPlayer = actor;
        game.State.Round = 3;
        game.State.TurnSerial = 5;
        game.State.Phase = L12Phase.Main;
        game.State.DisasterValue = 0;
        foreach (var player in game.State.Players)
        {
            PreparePlayer(player, player.PlayerIndex);
            foreach (var row in player.Field) Array.Clear(row);
            player.Hand.Clear();
            player.Graveyard.Clear();
            foreach (var card in player.Library) card.OwnerIndex = player.PlayerIndex;
        }
        return game;
    }

    private static void Round16Attach(L12GameEngine game, int actor, string token)
    {
        ResolveOriginCommand(game, actor, new("endTurn"), p =>
            p.Data.GetValueOrDefault("action") == "nezha-attach" ? [token] : null);
        ResolveOriginCommand(game, 1 - actor, new("endTurn"));
        ResolveOriginCommand(game, actor, new("activateAbility", $"master-{actor}", Ability:"nezhaReveal"));
        Assert.Equal(token, game.State.Players[actor].SpecialZones.NezhaToken!.CardId);
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 4)]
    [InlineData(0, 5)]
    [InlineData(1, 5)]
    [InlineData(0, 6)]
    [InlineData(1, 6)]
    public void Round16DeepRingRestoresEveryCounterAndSplit(int actor, int layers)
    {
        var game = Round16Game(actor);
        Round16Attach(game, actor, "S03-01S3");
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        player.Hand.Clear();
        enemy.Hand.Clear();
        player.Hand.Add(OriginCard(game, "S01-0103", "offering", actor));
        player.Hand.Add(OriginCard(game, "EX02-0001", "hunter", actor));
        var a = enemy.Field[0][0] = OriginCard(game, "S01-0101", "a", 1 - actor);
        var b = enemy.Field[0][2] = OriginCard(game, "S01-0101", "b", 1 - actor);
        int startA = a.Troops, startB = b.Troops;
        for (var n = 0; n < layers; n++)
        {
            var seat = n % 2 == 0 ? 1 - actor : actor;
            var owner = game.State.Players[seat];
            var counter = owner.Field[1][n/2] = OriginCard(game, "S01-0016", $"defense-{n}", seat);
            counter.Hidden = true;
            counter.SetRound = 0;
            owner.Hand.Add(OriginCard(game, "S01-0003", $"cost-{n}", seat));
        }
        int used = 0, portions = 0, depth = 0;
        var pair = new ReconnectingPair(game);
        var activate = new L12Command("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing");
        pair.Resolve(actor, activate, p =>
        {
            depth = Math.Max(depth, game.State.EffectStack.Count);
            if (p.Kind == "response-target") return [game.State.EffectStack[^1].StackItemId];
            if (p.Continuation == "stack-response-discard") return [$"cost-{used++}"];
            if (used < layers && p.ValidChoices.Contains($"defense-{used}")) return [$"defense-{used}"];
            if (p.Data.GetValueOrDefault("action") == "nezha-discard")
            {
                Assert.Contains("hunter", p.ValidChoices);
                return ["offering"];
            }
            if (p.Data.GetValueOrDefault("action") != "nezha-allocate") return null;
            Assert.Equal(startA, a.Troops);
            Assert.Equal(startB, b.Troops);
            return [++portions == 2 ? "b" : "a"];
        });
        Assert.True(depth >= layers);
        Assert.Equal(layers, used);
        var negated = layers % 2 == 1;
        Assert.Equal(negated ? 0 : 4, portions);
        Assert.Equal(startA - (negated ? 0 : 3000), a.Troops);
        Assert.Equal(startB - (negated ? 0 : 1000), b.Troops);
        Assert.Equal(negated, player.Hand.Any(c => c.InstanceId == "offering"));
        Assert.Contains(player.Hand, c => c.InstanceId == "hunter");
        foreach (var owner in game.State.Players)
            for (var n = 0; n < layers; n++)
                if (owner.PlayerIndex == (n % 2 == 0 ? 1 - actor : actor))
                {
                    Assert.Single(owner.Graveyard, c => c.InstanceId == $"cost-{n}");
                    Assert.Single(owner.Graveyard, c => c.InstanceId == $"defense-{n}");
                }
        pair.Step(actor, activate, false);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void Round16SashLockExpiresOnActualEnemyResetAcrossAttachments(int actor, bool extra)
    {
        const string spear = "S03-01S1";
        var game = Round16Game(actor);
        Round16Attach(game, actor, "S03-01S2");
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        var target = enemy.Field[0][0] = OriginCard(game, "S01-0003", "target", 1 - actor);
        target.Tapped = true;
        var control = enemy.Field[0][1] = OriginCard(game, "S01-0003", "control", 1 - actor);
        control.Tapped = true;
        var tactic = Catalog.Cards.Values.First(c => c.CardType == "tactic" && c.Faction == "tianting");
        player.Graveyard.Add(OriginCard(game, "S01-0103", "unit", actor));
        foreach (var id in new[] { "left", "right" })
            player.Graveyard.Add(OriginCard(game, tactic.Id, id, actor));
        enemy.Hand.Add(OriginCard(game, "EX02-0001", "block", 1 - actor));
        player.Relic = OriginCard(game, "S02-0305", "end-ring", actor);
        player.Hand.Clear();
        for (var i = 0; i < 7; i++)
            player.Hand.Add(OriginCard(game, "S01-0003", $"hand-{i}", actor));
        if (extra) game.State.ExtraTurnsForPlayer = actor;
        var pair = new ReconnectingPair(game);
        var old = new L12Command("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaSash");
        string[] order = ["right", "unit", "left"];
        pair.Resolve(actor, old, p => p.Continuation switch
        {
            "nezha-sash-cost" => [.. order],
            "nezha-sash-target" => ["target"],
            _ => null
        });
        var endings = new List<string>();
        pair.Resolve(actor, new("endTurn"), p =>
        {
            if (p.Continuation == "s2-ring-end-discard")
            {
                endings.Add("discard");
                return ["hand-3"];
            }
            if (p.Data.GetValueOrDefault("action") != "nezha-attach") return null;
            endings.Add("attach");
            return [spear];
        });
        Assert.Equal(new[] { "discard", "attach" }, endings);
        Assert.Single(player.Graveyard, c => c.InstanceId == "hand-3");
        Assert.Equal(extra ? actor : 1 - actor, game.State.ActivePlayer);
        Assert.Equal(extra, control.Tapped);
        Assert.True(target.Tapped);
        Assert.DoesNotContain(spear, JsonSerializer.Serialize(game.SnapshotFor(1 - actor)));
        Assert.DoesNotContain(spear, JsonSerializer.Serialize(game.SnapshotForSpectator()));
        if (!extra) pair.Resolve(1 - actor, new("endTurn"));
        pair.Step(actor, old, false);
        var morale = player.Morale.Count;
        pair.Resolve(actor, new("activateAbility", $"master-{actor}", Ability:"nezhaReveal"));
        Assert.Equal(morale - 3, player.Morale.Count);
        var attack = new L12Command("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaSpear");
        var hp = enemy.Hp;
        pair.Resolve(actor, attack);
        Assert.NotNull(game.State.PendingDefense);
        var defend = new L12Command("resolveDefense", CardInstanceIds:["block"]);
        pair.Step(actor, defend, false);
        pair.Resolve(1 - actor, defend);
        pair.Step(1 - actor, defend, false);
        pair.Step(actor, attack, false);
        Assert.Null(game.State.PendingDefense);
        Assert.Equal(hp, enemy.Hp);
        Assert.Single(enemy.Graveyard, c => c.InstanceId == "block");
        List<string>? End(L12Prompt p) => p.Data.GetValueOrDefault("action") == "nezha-attach" ? ["skip"] : null;
        pair.Resolve(actor, new("endTurn"), End);
        Assert.False(control.Tapped);
        Assert.Equal(extra, target.Tapped);
        if (extra)
        {
            pair.Resolve(1 - actor, new("endTurn"));
            pair.Resolve(actor, new("endTurn"), End);
        }
        Assert.False(target.Tapped);
        Assert.Equal(order, player.Library.TakeLast(3).Select(c => c.InstanceId));
        Assert.Null(player.SpecialZones.NezhaToken);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void Round16HunterPublicHitAndRingDiscardSurviveReconnect(int actor, bool take)
    {
        var game = Round16Game(actor);
        Round16Attach(game, actor, "S03-01S3");
        var player = game.State.Players[actor];
        player.Hand.Clear();
        player.Hand.Add(OriginCard(game, "EX02-0001", "play", actor));
        player.Hand.Add(OriginCard(game, "EX02-0001", "pitch", actor));
        player.Library.RemoveAll(c => c.CardType == "artifact");
        foreach (var key in new[] { "found", "unselected" })
            player.Library.Add(OriginCard(game, "S02-0404", key, actor));
        var target = game.State.Players[1 - actor].Field[0][0] = OriginCard(game, "S01-0101", "target", 1 - actor);
        var before = target.Troops;
        var pair = new ReconnectingPair(game);
        var start = game.State.EventSequence;
        pair.Resolve(actor, new("playCard", "play", Row:0, Slot:0), p =>
        {
            if (p.ValidChoices.Contains("mode:use")) return ["mode:use"];
            if (p.Data.GetValueOrDefault("action") != "treasure-hunter") return null;
            Assert.Contains("unselected", p.ValidChoices);
            Assert.Contains("found", p.ValidChoices);
            return [take ? "found" : "skip"];
        });
        foreach (var view in new[] { game.SnapshotFor(actor), game.SnapshotFor(1 - actor), game.SnapshotForSpectator() })
        {
            var events = view.RecentEvents.Where(e => e.Sequence > start).ToArray();
            var shuffle = Assert.Single(events, e => e.Type == "shuffle");
            var hits = events.Where(e => e.EffectSceneId?.EndsWith(":search-hit") == true).ToArray();
            if (take)
            {
                var hit = Assert.Single(hits);
                Assert.True(hit.Sequence < shuffle.Sequence);
                var shown = Assert.Single(hit.Cards);
                Assert.Equal("found", shown.InstanceId);
                Assert.False(shown.Hidden);
            }
            else Assert.Empty(hits);
        }
        var portions = 0;
        pair.Resolve(actor, new("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing"), p =>
        {
            if (p.Data.GetValueOrDefault("action") == "nezha-discard")
            {
                Assert.DoesNotContain("found", p.ValidChoices);
                return ["pitch"];
            }
            if (p.Data.GetValueOrDefault("action") != "nezha-allocate") return null;
            portions++;
            return ["target"];
        });
        Assert.Equal(2, portions);
        Assert.Equal(before - 2000, target.Troops);
        Assert.Equal("play", player.Field[0][0]?.InstanceId);
        Assert.Single(player.Graveyard, c => c.InstanceId == "pitch");
        Assert.Equal(take, player.Hand.Any(c => c.InstanceId == "found"));
        Assert.DoesNotContain("unselected", JsonSerializer.Serialize(game.SnapshotFor(1 - actor)));
        Assert.DoesNotContain("unselected", JsonSerializer.Serialize(game.SnapshotForSpectator()));
    }

    // Synthetic zone probes include special cards. They test filters, not deck legality.
    public static IEnumerable<object[]> Round16Groups()
    {
        var entries = Catalog.Cards.Values.Where(c => c.CardType is "legion" or "tactic" or "artifact")
            .OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => c.Id);
        foreach (var group in entries.Chunk(8))
            foreach (var actor in new[] { 0, 1 })
                yield return [actor, group];
    }

    [Theory]
    [MemberData(nameof(Round16Groups))]
    public void Round16AllSearchAndDiscardCandidates(int actor, string[] ids)
    {
        var game = Round16Game(actor);
        Round16Attach(game, actor, "S03-01S3");
        var player = game.State.Players[actor];
        player.Library.Clear();
        player.Hand.Clear();
        foreach (var id in ids)
        {
            player.Library.Add(OriginCard(game, id, $"library-{id}", actor));
            player.Hand.Add(OriginCard(game, id, $"hand-{id}", actor));
        }
        player.Hand.Add(OriginCard(game, "EX02-0001", "hunter", actor));
        var victim = game.State.Players[1 - actor].Field[0][0] = OriginCard(game, "S01-0101", "victim", 1 - actor);
        var artifacts = ids.Where(id => Catalog.Cards[id].CardType == "artifact").Select(id => $"library-{id}").ToArray();
        var eligible = ids.Where(id => Catalog.Cards[id] is { CardType: "legion", DisasterLevel: not null }).ToArray();

        var initial = game.State.EventSequence;
        ResolveOriginCommand(game, actor, new("playCard", "hunter", Row:0, Slot:0), p =>
        {
            if (p.ValidChoices.Contains("mode:use")) return ["mode:use"];
            if (p.Data.GetValueOrDefault("action") != "treasure-hunter") return null;
            Assert.Equal(artifacts.Append("skip").Order(), p.ValidChoices.Order());
            return [artifacts.FirstOrDefault() ?? "skip"];
        });
        Assert.Single(game.State.Events, e => e.Sequence > initial && e.Type == "shuffle" && e.PlayerIndex == actor);
        if (artifacts.Length != 0) Assert.Contains(player.Hand, c => c.InstanceId == artifacts[0]);
        var ring = new L12Command("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing");
        if (eligible.Length == 0)
        {
            AssertRejectedSubmissionIsAtomic(game, actor, ring, string.Join(",", ids));
            return;
        }
        var open = game.Handle(actor, ring);
        Assert.True(open.Accepted, open.Error);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("nezha-discard", prompt.Data["action"]);
        Assert.Equal(eligible.Select(id => $"hand-{id}").Append("skip").Order(), prompt.ValidChoices.Order());
        foreach (var invalid in player.Hand.Where(c => !prompt.ValidChoices.Contains(c.InstanceId)))
            AssertRejectedSubmissionIsAtomic(game, actor, BuildPromptCommand(prompt, [invalid.InstanceId]), invalid.CardId);
        foreach (var id in eligible)
        {
            var branch = RestoreInteraction(game);
            var portions = 0;
            ResolveOriginCommand(branch, actor, BuildPromptCommand(prompt, [$"hand-{id}"]), p =>
            {
                if (p.Data.GetValueOrDefault("action") != "nezha-allocate") return null;
                portions++;
                return ["victim"];
            });
            Assert.Equal(Catalog.Cards[id].DisasterLevel!.Value * 2, portions);
            Assert.Equal(victim.Troops - 1000 * portions, branch.State.Players[1 - actor].Field[0][0]!.Troops);
            Assert.Single(branch.State.Players[actor].Graveyard, c => c.InstanceId == $"hand-{id}");
        }
    }

    public static IEnumerable<object[]> Round16AlternatingBonuses()
    {
        foreach (var card in Catalog.Cards.Values.Where(c => c.CardType == "legion"))
        {
            int amount = card.Id switch
            {
                "S01-0203" => 1000,
                "S02-0519" => 2000,
                _ => L12StructuredCardRules.OpponentTurnFrontTroopsBonus(card.Id)
            };
            if (amount <= 0) continue;
            foreach (var actor in new[] { 0, 1 }) yield return [actor, card.Id, amount];
        }
    }

    [Theory]
    [MemberData(nameof(Round16AlternatingBonuses))]
    public void Round16ReturningBonusWithHannibalIsStableAfterReconnect(int actor, string id, int amount)
    {
        var game = Round16Game(actor);
        var owner = game.State.Players[1 - actor];
        var unit = owner.Field[0][1] = OriginCard(game, id, "alternating", 1 - actor);
        owner.Field[0][0] = OriginCard(game, "S02-0516", "persistent", 1 - actor);
        var initial = unit.Troops;
        // Enter the opposing turn with both bonuses, then drop just the self bonus.
        game.State.Players[actor].Hand.Add(OriginCard(game, "EX02-0001", "scout", actor));
        ResolveOriginCommand(game, actor, new("playCard", "scout", Row:0, Slot:0),
            p => p.ValidChoices.Contains("mode:none") ? ["mode:none"] : null);
        Assert.Equal(initial + 1000 + amount, unit.Troops);
        var pair = new ReconnectingPair(game);
        List<string>? End(L12Prompt p) => p.Data.GetValueOrDefault("action") == "nezha-attach" ? ["skip"] : null;
        for (var i = 0; i < 2; i++)
        {
            pair.Resolve(actor, new("endTurn"), End);
            Assert.Equal(initial + 1000, unit.Troops);
            Assert.Single(unit.ContinuousTroopsBonusLayers);
            pair.Resolve(1 - actor, new("endTurn"), End);
            Assert.Equal(initial + 1000 + amount, unit.Troops);
            Assert.Equal(2, unit.ContinuousTroopsBonusLayers.Count);
        }
    }
}
