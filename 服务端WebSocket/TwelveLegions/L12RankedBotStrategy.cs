namespace TwelveLegions.Server;

// Consume the same player projection in training and ranked rooms.
internal static class L12RankedBotStrategy
{
    internal sealed record Weights(int KeepThreshold, int BodyWeight, int AttackBias, int TransformAt = 2, int BlockAt = 3000);
    internal sealed record Model(Dictionary<string, int> Keep, Dictionary<string, int> Opening,
        Dictionary<string, int> Combo, Dictionary<string, int> Ban, Dictionary<string, int> Pick,
        Dictionary<string, int> Response, int FacePercent, int DefensePercent, int ReservePercent);

    internal sealed class Memory
    {
        private int _turn = -1;
        public string? Previous { get; private set; }
        public HashSet<string> Attempted { get; } = new(StringComparer.Ordinal);
        public void Begin(int turn)
        {
            if (_turn == turn) return;
            _turn = turn;
            Attempted.Clear();
            Previous = null;
        }
        public void Record(L12Command cmd, L12GameSnapshot snap)
        {
            if (cmd.CardInstanceId is not { } id) return;
            Attempted.Add(id + "/" + cmd.Ability);
            if (cmd.Type == "playCard")
                Previous = ((L12CardInstance[])((dynamic)snap.Players[snap.You]).hand)
                    .FirstOrDefault(c => c.InstanceId == id)?.CardId;
        }
    }
    // Only the seat projection reaches decisions. A prompt is never resolved using the
    // opponent's choices, deck order, hidden cards or the game's random state.
    internal static L12Command Decide(L12Catalog catalog, L12GameSnapshot view, Model model, Weights w, Memory memory)
    {
        memory.Begin(view.TurnSerial);
        var previous = memory.Previous;
        dynamic player = view.Players[view.You];
        if (view.Prompts.FirstOrDefault() is { } prompt)
        {
            dynamic p = prompt;
            string kind = p.Kind;
            int n = p.MinChoose;
            var options = ((IEnumerable<string>)p.ValidChoices).ToArray();
            List<string> chosen;
            if (kind is "disaster-ban" or "disaster-pick")
            {
                var values = kind == "disaster-ban" ? model.Ban : model.Pick;
                var data = (IReadOnlyDictionary<string, string>)p.Data;
                chosen = options.OrderByDescending(id => values.FirstOrDefault(k =>
                    catalog.Cards[k.Key].NameZh == data[id]).Value).Take(n).ToList();
            }
            else if (kind == "response" && options.Contains("pass"))
            {
                var possible = ((object?[][])player.field).SelectMany(r => r).OfType<L12CardInstance>()
                    .Concat((L12CardInstance[])player.hand)
                    .Where(c => options.Contains(c.InstanceId) && model.Response.GetValueOrDefault(c.CardId) > 0);
                chosen = [possible.MaxBy(c => model.Response[c.CardId])?.InstanceId ?? "pass"];
            }
            else if (options.Contains("pass")) chosen = ["pass"];
            else if (options.Contains("mode:none")) chosen = ["mode:none"];
            else if (options.Contains("first") && options.Contains("second")) chosen = ["first"];
            else
            {
                var data = (IReadOnlyDictionary<string, string>)p.Data;
                var cards = (L12CardInstance[])player.hand;
                var board = ((object?[][])player.field).SelectMany(row => row).OfType<L12CardInstance>();
                int Rank(string id)
                {
                    if (id is "cancel" or "skip" or "no") return -100;
                    if (id is "yes" or "confirm" or "mode:normal") return 30;
                    if (cards.FirstOrDefault(c => c.InstanceId == id) is { } discard)
                        return 100 - model.Keep.GetValueOrDefault(discard.CardId, 50);
                    if (board.FirstOrDefault(c => c.InstanceId == id) is { } unit)
                        return unit.Tapped ? 0 : unit.CurrentTroops / 1000;
                    return data.TryGetValue(id + ":cardId", out var cid) ? model.Keep.GetValueOrDefault(cid, 0) : 0;
                }
                var ranked = options.OrderByDescending(Rank);
                if (data.GetValueOrDefault("selectionConstraint") == "grave-faction-exact"
                    && int.TryParse(data.GetValueOrDefault("representedCount"), out var count))
                    n = Math.Min(count, (int)p.MaxChoose);
                chosen = ranked.Take(n).ToList();
            }
            if (((IReadOnlyDictionary<string, string>)p.Data).GetValueOrDefault("placementMode")
                is "all-bottom" or "split-top-bottom" or "all-top-bottom")
                return new("resolvePrompt", PromptId: (string)p.PromptId, BottomCardInstanceIds: chosen);
            return new("resolvePrompt", PromptId: (string)p.PromptId, CardInstanceIds: chosen);
        }

        L12CardInstance[] hand = player.hand;
        if (view.Phase == L12Phase.Mulligan)
            return new("mulligan", CardInstanceIds: hand.Where(c =>
                model.Keep.GetValueOrDefault(c.CardId, 50) < w.KeepThreshold).Select(c => c.InstanceId).ToList());
        if (view.PendingDefense is L12PendingDefense defense)
        {
            var blocker = !defense.SureHit && defense.Target.Type == "master" && hand.Length >= Math.Max(3, 1 + defense.DefenseExtraDiscardRequired) &&
                (defense.AttackValue >= w.BlockAt || model.DefensePercent >= 35)
                ? hand.Where(c => c.CardType == "legion" && c.CurrentTroops >= defense.AttackValue)
                    .OrderBy(c => c.CurrentTroops).FirstOrDefault() : null;
            return new("resolveDefense", CardInstanceIds: blocker == null ? [] : [blocker.InstanceId]);
        }
        object?[][] field = player.field;
        int available = player.spendableResourceCount;
        var foes = ((object?[][])((dynamic)view.Players[1 - view.You]).field)
            .SelectMany(row => row).OfType<L12CardInstance>().Where(c => c.CardType == "legion").ToArray();
        var allies = field.SelectMany(row => row).OfType<L12CardInstance>().Where(c => c.CardType == "legion").ToArray();
        L12CardInstance[] grave = player.Graveyard;
        bool TargetAvailable(string key) => key switch
        {
            "wukongTransform" => ((object[])player.morale).Length >= w.TransformAt && field[0].Contains(null),
            "amaterasuKill" or "medjedDebuff" or "kusanagiDebuff" or "S01-0010" or "S01-0011" or "S02-0011" => foes.Length > 0,
            "kusanagiStrong" or "frontBuff" => allies.Length > 0,
            "ankhReady" => allies.Any(c => c.Tapped) && hand.Length > 0,
            "artifactSearch" => player.Relic is L12CardInstance { Tapped: false },
            "S01-0318" => grave.Any(c => c.CardType == "legion" && catalog.Cards[c.CardId].Faction == "asgard" && c.CurrentCost <= 5),
            "S01-0319" => grave.Length >= 4 && foes.Any(c => c.CurrentTroops <= 6000),
            "S01-0418" => foes.Any(c => c.CurrentCost <= 7),
            _ => true
        };
        bool CanPlay(L12CardInstance card) => !memory.Attempted.Contains(card.InstanceId + "/")
            && TargetAvailable(card.CardId) && card.PlayBlockedReason is null && (card.PlayCost ?? card.CurrentCost) <= available;
        L12Command? Ability(string id, IEnumerable<L12AbilityView> abilities)
        {
            var a = abilities.FirstOrDefault(a => a.Enabled && TargetAvailable(a.Id) && !a.TriggerOnly && !memory.Attempted.Contains(id + "/" + a.Id));
            return a == null ? null : new("activateAbility", id, Ability: a.Id);
        }
        var master = Ability($"master-{view.You}", (IEnumerable<L12AbilityView>)player.master.abilities);
        if (master != null) return master;
        if (player.Relic is L12CardInstance relic)
        {
            if (Ability(relic.InstanceId, relic.Abilities) is { } use) return use;
        }
        else if (hand.FirstOrDefault(c => c.CardType == "artifact" && CanPlay(c)) is { } artifact)
            return new("playCard", artifact.InstanceId);
        int slot = Array.IndexOf(field[0], null);
        if (slot >= 0)
        {
            var card = hand.Where(c => c.CardType == "legion" && CanPlay(c))
                .OrderByDescending(c => w.BodyWeight * c.CurrentTroops / 1000
                    + (previous == null ? model.Opening.GetValueOrDefault(c.CardId) :
                        Math.Min(20, model.Combo.GetValueOrDefault(previous + ">" + c.CardId)))
                    + (available > c.PlayCost ? model.ReservePercent / 10 : 0)).FirstOrDefault();
            if (card != null) return new("playCard", card.InstanceId, 0, slot);
        }
        var tactic = hand.Where(c => c.CardType == "tactic" && !c.IsCounterTactic && CanPlay(c))
            .MaxBy(c => model.Opening.GetValueOrDefault(c.CardId));
        if (tactic != null) return new("playCard", tactic.InstanceId);
        int back = Array.IndexOf(field[1], null);
        if (back >= 0)
        {
            var response = hand.Where(c => c.IsCounterTactic && CanPlay(c))
                .MaxBy(c => model.Response.GetValueOrDefault(c.CardId));
            if (response != null && model.Response.GetValueOrDefault(response.CardId) > 0)
                return new("playCard", response.InstanceId, 1, back);
        }
        foreach (var (id, targets) in view.LegalAttackTargets)
        {
            var attacker = field.SelectMany(r => r).OfType<L12CardInstance>().Single(c => c.InstanceId == id);
            if (hand.Length == 0 && L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(
                (view.ActiveDisaster as L12CardInstance)?.CardId, attacker)) continue;
            var enemy = targets.FirstOrDefault(x => x != "master");
            if (targets.Contains("master") && (enemy == null || model.FacePercent + w.AttackBias >= 50))
                return new("attack", id, Target: new("master"));
            if (enemy != null) return new("attack", id, Target: new("legion", enemy));
        }
        return new("endTurn");
    }

}
