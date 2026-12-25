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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void VolleyTargetPreviewIsPrivateAndDoesNotCommit(int actor)
    {
        var game = Create(actor, "S01-01M1");
        var opponent = 1 - actor;
        var enemy = game.State.Players[opponent];
        enemy.Field[0][0] = Card("S01-0106", "strong", opponent);
        enemy.Field[0][1] = Card("ST04-05", "weak", opponent);
        Fund(game.State.Players[actor], 5);
        game.State.Players[actor].Hand.Add(Card("S01-0005", "volley", actor));
        Send(ref game, actor, new("playCard", "volley", Row: 0, Slot: 1));
        for (var i = 0; i < 8; i++)
        {
            var q = Assert.Single(game.State.PendingPrompts);
            if (q.ValidChoices.Contains("strong")) break;
            var choice = q.ValidChoices.Contains("mode:single") ? "mode:single" : q.ValidChoices.First();
            Send(ref game, q.PlayerIndex, new("resolvePrompt", PromptId: q.PromptId, Choice: choice));
        }
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("strong", prompt.ValidChoices);
        var before = game.SerializeFullState();
        var snapshot = System.Text.Json.JsonSerializer.SerializeToElement(game.SnapshotFor(actor), System.Text.Json.JsonSerializerOptions.Web);
        var projected = snapshot.GetProperty("prompts")[0];
        var data = projected.GetProperty("data");
        Assert.Equal("1000", data.GetProperty("strong:previewTroops").GetString());
        Assert.Equal(Math.Max(0, game.State.Players[opponent].Field[0][1]!.CurrentTroops - 4000).ToString(),
            data.GetProperty("weak:previewTroops").GetString());
        Assert.DoesNotContain(":previewTroops", System.Text.Json.JsonSerializer.Serialize(game.SnapshotFor(opponent)));
        Assert.DoesNotContain(":previewTroops", System.Text.Json.JsonSerializer.Serialize(game.SnapshotForSpectator()));
        Assert.Equal(before, game.SerializeFullState());
        Assert.DoesNotContain("strong:previewTroops", prompt.Data.Keys);
        Send(ref game, actor, new("resolvePrompt", PromptId: prompt.PromptId, CardInstanceIds: ["strong"]));
        Drain(ref game);
        Assert.Equal(1000, game.State.Players[opponent].Field[0][0]!.CurrentTroops);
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

    public static IEnumerable<object[]> ImmortalChoices()
    {
        foreach (var id in new[] { "S02-0515", "S01-0410", "S01-0205", "S02-0504", "S02-0601" })
        foreach (var combat in new[] { false, true })
        foreach (var immortal in new[] { false, true })
            yield return [id, combat, immortal];
    }

    [Theory]
    [MemberData(nameof(ImmortalChoices))]
    public void ChooseExactlyOneReplacement(string id, bool combat, bool immortal)
    {
        var game = Create(0, "S01-01M1");
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        Fund(player, 6);
        Fund(enemy, 16);
        var ward = Card(id, "ward", 0);
        player.Field[0][0] = ward;
        enemy.Field[0][0] = Card("S01-0001", "attacker", 1);
        switch (id)
        {
            case "S02-0515": player.Hand.Add(Card("S01-0003", "fuel", 0)); break;
            case "S01-0410": player.Field[1][2] = Card("ST04-05", "fuel", 0); break;
            case "S01-0205": player.Field[1][2] = Card("S01-0212", "fuel", 0); break;
            case "S02-0504":
                player.Morale.Add(new() { CardId = "S02-05C1A", InstanceId = "divine", IsGodPower = true });
                break;
            case "S02-0601":
                var trial = Card("S02-06S3", "trial", 0);
                trial.TrialCompleted = true;
                player.SpecialZones.Trials.Add(trial);
                ward.AttachedCards.Add(Card("S02-06S2", "blade", 0));
                break;
        }
        Play(ref game, 0, "S01-0411", "grant");
        Send(ref game, 0, new("endTurn"));
        Drain(ref game);
        if (combat)
        {
            Send(ref game, 1, new("attack", "attacker", Target: new L12AttackTarget("legion", "ward")));
            Drain(ref game);
            if (game.State.Phase == L12Phase.Defense && game.State.PendingPrompts.Count == 0)
                Send(ref game, 0, new("resolveDefense"));
            Drain(ref game);
        }
        else
        {
            if (id == "S02-0601") Play(ref game, 1, "S01-0008", "siege2");
            if (id is "S01-0205" or "S02-0601") Play(ref game, 1, "S01-0008", "siege");
            Play(ref game, 1, "S01-0005", "single");
        }

        var q = Assert.Single(game.State.PendingPrompts);
        var alternative = id switch { "S02-0504" => "yes", "S02-0601" => "sword", _ => "fuel" };
        Assert.Equal(2, q.ValidChoices.Count);
        Assert.Contains(alternative, q.ValidChoices);
        Assert.Contains("免死", q.ChoiceLabels["immortal"]);
        Assert.Equal(id == "S02-0515", q.IsPrivate);
        foreach (var invalid in new[] { "decline", "no" })
            RejectWithoutMutation(game, 0, new("resolvePrompt", PromptId: q.PromptId, Choice: invalid));
        var cmd = new L12Command("resolvePrompt", PromptId: q.PromptId, Choice: immortal ? "immortal" : alternative);
        RejectWithoutMutation(game, 1, cmd);
        Send(ref game, 0, cmd);
        RejectWithoutMutation(game, 0, cmd);
        Drain(ref game);
        Assert.Empty(game.State.PendingPrompts);
        player = game.State.Players[0];
        var survivor = Assert.IsType<L12CardInstance>(player.Field[0][0]);
        Assert.Equal("ward", survivor.InstanceId);
        Assert.Equal(immortal ? 0 : 1, survivor.ImmortalUses);
        if (immortal) Assert.Equal(1000, survivor.Troops);
        if (id == "S02-0601") Assert.Equal(immortal ? 1 : 0, survivor.AttachedCards.Count);
        else if (id == "S02-0504") Assert.Equal(immortal, player.Morale.Any(m => m.IsGodPower && !m.Tapped));
        else Assert.Equal(!immortal, player.Graveyard.Any(c => c.InstanceId == "fuel"));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ImmortalGrantsShareOneUseAndKeepTheirOwnRowConditions(bool relic, bool abe)
    {
        var game = Create(0, "S01-01M1");
        Fund(game.State.Players[0], 14);
        game.State.Players[0].Relic = Card("S02-0404", "relic", 0);
        Play(ref game, 0, "S02-0611", "ward");
        Send(ref game, 0, new("move", "ward", Row: 1, Slot: 1));
        Drain(ref game);
        bool Visible()
        {
            var players = System.Text.Json.JsonSerializer.SerializeToElement(game.SnapshotFor(1).Players,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            return players[0].GetProperty("field")[1][1].GetProperty("activeKeywords").EnumerateArray()
                .Any(keyword => keyword.GetString() == "免死");
        }
        Assert.False(Visible());
        if (relic)
        {
            Send(ref game, 0, new("activateAbility", "relic", Ability: "magatamaImmortal"));
            Drain(ref game);
        }
        if (abe) Play(ref game, 0, "S01-0411", "grant");
        Assert.Equal(1, game.State.Players[0].Field[1][1]!.ImmortalUses);
        Assert.Equal(abe || relic, Visible());
        Send(ref game, 0, new("endTurn"));
        Drain(ref game);
        Assert.Equal(abe, Visible());
        Send(ref game, 1, new("endTurn"));
        Drain(ref game);
        Assert.False(Visible());
        Assert.Equal(0, game.State.Players[0].Field[1][1]!.ImmortalUses);
    }

    [Fact]
    public void SpendingTheOnlySharedSubstituteLeavesAnAutomaticImmortal()
    {
        var game = Create(0, "S01-01M1");
        var owner = game.State.Players[0];
        Fund(owner, 5);
        Fund(game.State.Players[1], 5);
        owner.Field[0][0] = Card("S02-0515", "ward", 0);
        owner.Field[0][2] = Card("S02-0515", "other", 0);
        owner.Hand.Add(Card("S01-0003", "fuel", 0));
        Play(ref game, 0, "S01-0411", "grant");
        Send(ref game, 0, new("endTurn"));
        Drain(ref game);
        Play(ref game, 1, "S01-0005", "front");
        var pending = game.State.PendingPrompts;
        Assert.Equal(2, pending.Count);
        var ward = Assert.Single(pending, q => q.Data["cardInstanceId"] == "ward");
        var other = Assert.Single(pending, q => q.Data["cardInstanceId"] == "other");
        Assert.Contains("immortal", ward.ValidChoices);
        Assert.DoesNotContain("immortal", other.ValidChoices);
        Send(ref game, 0, new("resolvePrompt", PromptId: other.PromptId, Choice: "fuel"));
        Assert.Empty(game.State.PendingPrompts);
        RejectWithoutMutation(game, 0, new("resolvePrompt", PromptId: ward.PromptId, Choice: "fuel"));
        owner = game.State.Players[0];
        Assert.Equal(1000, owner.Field[0][0]!.Troops);
        Assert.Equal(0, owner.Field[0][0]!.ImmortalUses);
        Assert.Equal(2000, owner.Field[0][2]!.Troops);
        Assert.Single(owner.Graveyard, c => c.InstanceId == "fuel");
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
            if (q.Continuation is "effect-lethal-replacement" or "combat-lethal-replacement") return;
            var pick = q.ValidChoices.Contains("pass") ? "pass" : q.ValidChoices.First();
            if (q.ValidChoices.Contains("mode:front")) pick = key == "single" ? "mode:single" : "mode:front";
            if (key is "grant" or "single" && q.ValidChoices.Contains("ward")) pick = "ward";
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
