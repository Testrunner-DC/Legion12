namespace TwelveLegions.Server;

// Consume the same player projection in training and ranked rooms.
internal static partial class L12RankedBotStrategy
{
    internal sealed record Weights(int KeepThreshold, int BodyWeight, int AttackBias, int TransformAt = 2, int BlockAt = 3000,
        int Style = 0, int GuardPlan = 0, int Combat = 0, int Economy = 0, int Defense = 0,
        int Lookahead = 0, int Reserve = 0, int GuardTempo = 0, int Sequence = 0, int Counters = 0,
        int Finish = 0, int Depth = 0, int Read = 0, int Future = 0, bool CheckCosts = false, int Rollout = 0, int Battle = 0, int Planner = 0, int Rhythm = 0);
    internal sealed record Model(Dictionary<string, int> Keep, Dictionary<string, int> Opening,
        Dictionary<string, int> Combo, Dictionary<string, int> Ban, Dictionary<string, int> Pick,
        Dictionary<string, int> Response, int FacePercent, int DefensePercent, int ReservePercent,
        Dictionary<string,int>? Tempo = null, Dictionary<string,int>? CounterRates = null,
        double[]? PositionValue = null, BattleRates? Rates = null, Dictionary<string,int>? Follow = null);

    // A minimal-card block is enough. Start with the strongest possible set of that size,
    // then save expensive cards whenever the remaining total still covers the attack.
    internal static List<string> SelectBlock(IReadOnlyList<L12CardInstance> hand, L12PendingDefense attack,
        int hp, Model model, int defense)
    {
        if (attack.SureHit || attack.Target.Type != "master" || attack.AttackValue <= 0) return [];
        int spare = hand.Count - attack.DefenseExtraDiscardRequired;
        if (spare <= 0) return [];
        bool lethal = hp <= attack.MasterDamage;
        int limit = lethal ? spare : Math.Min(spare, defense switch
        {
            1 => hp <= attack.MasterDamage + 1 || attack.MasterDamage > 1 ? 1 : 0,
            2 => hp <= attack.MasterDamage + 1 ? 2 : spare >= 3 || attack.MasterDamage > 1 ? 1 : 0,
            _ => hp <= 3 || attack.MasterDamage > 1 ? 2 : 1
        });
        if (limit <= 0) return [];
        var units = hand.Where(c => c.CardType == "legion" && c.CurrentTroops > 0)
            .OrderByDescending(c => c.CurrentTroops).ToArray();
        int total = 0, count = 0;
        while (total < attack.AttackValue && count < Math.Min(limit, units.Length))
            total += units[count++].CurrentTroops;
        if (total < attack.AttackValue) return [];
        int Value(L12CardInstance c) => c.CurrentTroops / 100 + model.Keep.GetValueOrDefault(c.CardId,50);
        for (int i = 0; i < count; i++)
        {
            int best = i;
            for (int j = count; j < units.Length; j++)
                if (total - units[i].CurrentTroops + units[j].CurrentTroops >= attack.AttackValue &&
                    Value(units[j]) < Value(units[best])) best = j;
            total += units[best].CurrentTroops - units[i].CurrentTroops;
            (units[i], units[best]) = (units[best], units[i]);
        }
        return units.Take(count).Select(c => c.InstanceId).ToList();
    }

    // Score all legal attacker/target pairs together. Only the public board and the
    // acting seat's own hand enter the estimate. Responses still go through the engine.
    internal static L12Command? ChooseAttack(L12GameSnapshot view, L12CardInstance[] allies,
        L12CardInstance[] foes, int enemyHp, int handCount, int plan, bool finishOnly, BattleRates? rates=null)
    {
        var options = allies.Where(c => view.LegalAttackTargets.TryGetValue(c.InstanceId, out var targets)
            && targets.Length != 0 && (handCount > 0 || !L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(
                (view.ActiveDisaster as L12CardInstance)?.CardId, c))).ToArray();
        int opposingHand = rates==null ? 0 : (int)((dynamic)view.Players[1-view.You]).handCount;
        int direct = options.Count(c => view.LegalAttackTargets[c.InstanceId].Contains("master"));
        bool finish = direct >= enemyHp;
        if (finishOnly && !finish) return null;
        L12Command? best = null;
        int high = int.MinValue;
        foreach (var unit in options)
        foreach (string id in view.LegalAttackTargets[unit.InstanceId])
        {
            int score;
            if (id == "master")
            {
                int pressure = plan switch { 1 => 150, 2 => 95, 3 => 60, _ => 35 };
                if (rates!=null) pressure+=rates.Pressure(unit.CurrentTroops,enemyHp,opposingHand>0 && !unit.HasSureHit);
                score = (finish ? 500 : pressure + (enemyHp <= direct + 1 ? 22 : 0)) + unit.CurrentTroops / 1000;
            }
            else
            {
                var target = foes.FirstOrDefault(c => c.InstanceId == id);
                if (target == null) continue;
                int margin = unit.CurrentTroops - target.CurrentTroops;
                // Prefer a surviving attacker and remove larger threats with less overkill.
                score = (margin > 0 ? 105 : margin == 0 ? 67 : 0)
                    + Math.Min(30, target.CurrentTroops / 500) - Math.Abs(margin) / 1000;
            }
            if (score <= high) continue;
            high = score;
            best = new("attack", unit.InstanceId, Target: id == "master" ? new("master") : new("legion",id));
        }
        return best;
    }

    // Estimate two attacks from this public position. Issue just the first command,
    // then score again from a fresh projection after blocks, counters and triggers.
    internal static L12Command? PlanAttacks(L12GameSnapshot view, L12CardInstance[] allies,
        L12CardInstance[] foes, int enemyHp, int handCount, int mode, bool finishOnly, BattleRates? rates=null)
    {
        dynamic opponent = view.Players[1 - view.You];
        int opposingHand = opponent.handCount;
        var rear = ((object?[][])opponent.field)[1];
        int covered = rear.Count(c => c != null && (c is not L12CardInstance card || card.Hidden));
        var moves = new List<(L12CardInstance Unit, L12CardInstance? Enemy, int Tax)>();
        foreach (var unit in allies)
        {
            if (!view.LegalAttackTargets.TryGetValue(unit.InstanceId, out var targets)) continue;
            int tax = L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(
                (view.ActiveDisaster as L12CardInstance)?.CardId, unit) ? 1 : 0;
            if (tax > handCount) continue;
            foreach (var id in targets)
            {
                var target = id == "master" ? null : foes.FirstOrDefault(c => c.InstanceId == id);
                if (target != null || id == "master") moves.Add((unit,target,tax));
            }
        }
        int direct = moves.Count(m => m.Enemy == null && m.Tax == 0)
            + Math.Min(handCount, moves.Count(m => m.Enemy == null && m.Tax == 1));
        bool finish = direct >= enemyHp;
        if (finishOnly && !finish) return null;

        int Score(L12CardInstance unit, L12CardInstance? target, int remaining)
        {
            int power = unit.CurrentTroops / 1000;
            if (target == null)
            {
                // Hand size indicates possible blocks. Covered cards indicate response
                // risk only. Never inspect their identity or the opposing hand.
                int risk = Math.Min(3,opposingHand) * Math.Max(0,6-power) + 6 * covered;
                int adjust=finish || rates==null ? 0 : rates.Pressure(unit.CurrentTroops,enemyHp,opposingHand>0 && !unit.HasSureHit);
                return (finish ? 400 : mode == 1 ? 95 : 52) + power - risk + adjust;
            }
            int margin = unit.CurrentTroops - remaining;
            int threat = Math.Min(30, target.CurrentTroops / 250);
            return margin > 0 ? 110 + threat - margin / 1000
                : margin == 0 ? 70 + threat - power
                : 5 + power;
        }

        int best = int.MinValue;
        L12Command? chosen = null;
        foreach (var first in moves)
        {
            if (finish && first.Enemy != null) continue;
            int immediate = Score(first.Unit,first.Enemy,first.Enemy?.CurrentTroops ?? 0);
            int next = 0;
            if (first.Enemy != null || enemyHp > 1)
            foreach (var second in moves)
            {
                if (first.Unit == second.Unit || first.Tax + second.Tax > handCount) continue;
                int remaining = second.Enemy?.CurrentTroops ?? 0;
                if (second.Enemy != null && second.Enemy == first.Enemy)
                {
                    remaining -= first.Unit.CurrentTroops;
                    if (remaining <= 0) continue;
                }
                next = Math.Max(next,Score(second.Unit,second.Enemy,remaining));
            }
            int value = 10 * immediate + 9 * next - 60 * first.Tax;
            if (value <= best) continue;
            best = value;
            chosen = new("attack", first.Unit.InstanceId, Target: first.Enemy == null
                ? new("master") : new("legion",first.Enemy.InstanceId));
        }
        return chosen;
    }

    // Keep a single sufficient blocker when the next enemy turn is dangerous.
    // Avoid reserving the whole hand or passing up an empty-board deployment.
    internal static string? ReserveBlocker(L12CardInstance[] hand, L12CardInstance[] foes,
        int hp, int allies, int reserve)
    {
        if (reserve == 0 || allies == 0 || foes.Length == 0 || hp > foes.Length + reserve) return null;
        var threats = foes.Where(c => c.CurrentTroops > 0).OrderByDescending(c => c.CurrentTroops);
        foreach (var threat in threats)
        {
            var card = hand.Where(c => c.CardType == "legion" && c.CurrentTroops >= threat.CurrentTroops)
                .MinBy(c => c.CurrentTroops);
            if (card != null) return card.InstanceId;
        }
        return null;
    }

    internal sealed class Memory
    {
        private int _turn = -1;
        public bool ResetTried { get; private set; }
        public int Debuff { get; private set; } = 1000;
        private int _attacks, _face, _defenses, _blocked;
        // Track only this seat's public decisions. Repeated reads of a snapshot have no side effects.
        public bool PreferFace(int percent) => (_attacks + 1) * percent >= 100 * _face + 50;
        public bool PreferBlock(int percent) => (_defenses + 1) * percent >= 100 * _blocked + 50;
        public string? Previous { get; private set; }
        public HashSet<string> Attempted { get; } = new(StringComparer.Ordinal);
        public void Begin(int turn)
        {
            if (_turn == turn) return;
            _turn = turn;
            Attempted.Clear();
            ResetTried=false;
            Previous = null;
        }
        public void Record(L12Command cmd, L12GameSnapshot snap)
        {
            if (cmd.Type=="activateAbility" && cmd.Ability is "shennongReset" or "wukongTransform")
                ResetTried=cmd.Ability=="shennongReset";
            if (cmd.Type == "activateAbility" && cmd.Ability == "medjedDebuff") Debuff = 1000;
            if (cmd.CardInstanceIds is ["mode:strong"]) Debuff = 3000;
            if (cmd.Type == "attack") { _attacks++; if (cmd.Target?.Type == "master") _face++; }
            if (cmd.Type == "resolveDefense") { _defenses++; if (cmd.CardInstanceIds is { Count: > 0 }) _blocked++; }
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
        bool transform=(w.Rhythm & TransformPlan)!=0;
        bool guardPlan=(w.Rhythm & GuardPlan)!=0;
        bool preferTrade=(w.Rhythm & StrikePlan)!=0;
        dynamic player = view.Players[view.You];
        if (view.Prompts.FirstOrDefault() is { } prompt)
        {
            dynamic p = prompt;
            string kind = p.Kind;
            int n = p.MinChoose;
            var options = ((IEnumerable<string>)p.ValidChoices).ToArray();
            List<string> chosen;
            var medjed = w.GuardPlan > 0 && (string?)p.SourceCardId == "S01-02M3";
            var enemies = medjed ? ((object?[][])((dynamic)view.Players[1 - view.You]).field)
                .SelectMany(row => row).OfType<L12CardInstance>().Where(c => c.CardType == "legion").ToArray() : [];
            bool useTargets=(w.Planner & Targeting)!=0;
            if (transform && (string?)p.SourceCardId=="S02-01M1" && kind=="active-target" && n==2 &&
                TransformPayment(view,options,(int)p.MaxChoose,preferTrade) is { } payment)
                chosen=payment;
            else if (transform && (string?)p.SourceCardId is "S02-01M1" or "S01-01C1" or "S02-0104" &&
                options.Contains("mode:use") && options.Contains("mode:none") &&
                ((string?)p.SourceCardId!="S02-0104" || (int)player.libraryCount>1))
                chosen=["mode:use"];
            else if (guardPlan && kind=="response" && options.Contains("pass") &&
                view.EffectStack.Count(e=>(int)((dynamic)e).Controller!=view.You && !(bool)((dynamic)e).Negated)>0 &&
                view.EffectStack.Length>=2 && ((object?[][])player.field).SelectMany(row=>row)
                    .OfType<L12CardInstance>().Concat((L12CardInstance[])player.hand)
                    .FirstOrDefault(c=>c.CardId=="S01-0016" && options.Contains(c.InstanceId)) is { } counter)
                chosen=[counter.InstanceId];
            else if (w.Planner>=8 && (string?)p.SourceCardId=="S01-03C1" && options.Contains("mode:use") &&
                ((IReadOnlyDictionary<string,string>)p.Data).GetValueOrDefault("operation")=="heal-master")
                chosen=["mode:use"];
            else if (useTargets && (string?)p.SourceCardId=="S01-01M2" && kind=="active-target" &&
                (int)p.MaxChoose==1 && SuppressionTarget(view,options) is { } victimId)
                chosen=[victimId];
            else if ((useTargets || w.Sequence != 0 || w.Counters != 0) && PlanPrompt(catalog,view,
                useTargets && w.Sequence==0 ? w with { Sequence=1 } : w,model,
                (string?)p.SourceCardId,kind,options,n,(int)p.MaxChoose,(IReadOnlyDictionary<string,string>)p.Data)
                is { } planned)
                chosen = planned;
            else if (w.Economy != 0 && (string?)p.SourceCardId == "S01-04M1" && kind == "target-morale")
                chosen = options.Take((int)p.MaxChoose).ToList();
            else if (w.Economy != 0 && (string?)p.SourceCardId == "S01-04M1" && n == 1 &&
                kind is "active-target" or "public-enemy-after-declared-cost-debuff" &&
                ((object?[][])((dynamic)view.Players[1-view.You]).field).SelectMany(r => r).OfType<L12CardInstance>()
                    .Where(c => options.Contains(c.InstanceId) && c.CurrentCost <= 1)
                    .MaxBy(c => c.CurrentTroops) is { } victim)
                chosen = [victim.InstanceId];
            else if (medjed && options.Contains("mode:none") &&
                ((L12CardInstance[])player.Graveyard).FirstOrDefault(c => c.CardId == "S01-0212" &&
                    options.Contains(c.InstanceId)) is { } guard)
                chosen = [guard.InstanceId];
            else if (medjed && options.Contains("mode:strong") && (w.GuardTempo == 0 ||
                enemies.Any(c => c.CurrentTroops is > 1000 and <= 3000)) && (w.GuardPlan == 3 ||
                w.GuardPlan == 2 && enemies.Any(c => c.CurrentTroops is > 1000 and <= 3000)))
                chosen = ["mode:strong"];
            else if (medjed && kind == "active-target" && n == 1 &&
                enemies.Where(c => options.Contains(c.InstanceId)).OrderByDescending(c =>
                    c.CurrentTroops <= memory.Debuff ? 10000 + c.CurrentTroops : -c.CurrentTroops)
                    .FirstOrDefault() is { } target)
                chosen = [target.InstanceId];
            else if (kind is "disaster-ban" or "disaster-pick")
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
                Redraw(c,model,w)).Select(c => c.InstanceId).ToList());
        var attackRates=(w.Battle & 1)!=0 ? model.Rates : null;
        var guardRates=(w.Battle & 2)!=0 ? model.Rates : null;
        if (view.PendingDefense is L12PendingDefense defense)
        {
            if (guardPlan && GuardNow(view,defense,(int)player.master.Hp))
                return new("resolveDefense",CardInstanceIds:SelectBlock(hand,defense,(int)player.master.Hp,model,3));
            if (guardRates!=null)
                return new("resolveDefense",CardInstanceIds:GuardChoice(hand,defense,(int)player.master.Hp,model,guardRates));
            if (w.Finish != 0 && ((int)player.master.Hp <= defense.MasterDamage || w.Finish == 2 &&
                (int)player.master.Hp <= defense.MasterDamage+1))
                return new("resolveDefense",CardInstanceIds:SelectBlock(hand,defense,(int)player.master.Hp,model,3));
            if (w.Defense != 0)
                return new("resolveDefense", CardInstanceIds: SelectBlock(hand,defense,(int)player.master.Hp,model,w.Defense));
            var blocker = !defense.SureHit && defense.Target.Type == "master" && hand.Length >= Math.Max(3, 1 + defense.DefenseExtraDiscardRequired) &&
                (w.Style == 0 ? defense.AttackValue >= w.BlockAt || model.DefensePercent >= 35
                    : defense.AttackValue >= 6000 || memory.PreferBlock(model.DefensePercent))
                ? hand.Where(c => c.CardType == "legion" && c.CurrentTroops >= defense.AttackValue)
                    .OrderBy(c => c.CurrentTroops).FirstOrDefault() : null;
            return new("resolveDefense", CardInstanceIds: blocker == null ? [] : [blocker.InstanceId]);
        }
        object?[][] field = player.field;
        int available = player.spendableResourceCount;
        // Preserve the frozen benchmark. New policies follow current field roles,
        // including masters and relics temporarily fighting as legions.
        bool OnBoard(L12CardInstance c) => w.Rhythm==0 ? c.CardType=="legion" : BattleUnit(c);
        var foes = ((object?[][])((dynamic)view.Players[1 - view.You]).field)
            .SelectMany(row => row).OfType<L12CardInstance>().Where(OnBoard).ToArray();
        var allies = field.SelectMany(row => row).OfType<L12CardInstance>().Where(OnBoard).ToArray();
        int enemyHp = ((dynamic)view.Players[1-view.You]).master.Hp;
        bool reply=(w.Planner & Reply)!=0;
        bool search = reply || w.Rollout>0 && model.PositionValue is { Length: Position.Width };
        L12Command? Attack(bool finishOnly) => search && !finishOnly
            ? SearchCombat(view,allies,foes,model.PositionValue ?? ReplyPrior,w.Rollout==0 ? 2 : w.Rollout,attackRates,reply)
            : w.Lookahead > 0
            ? PlanAttacks(view,allies,foes,enemyHp,hand.Length,w.Lookahead,finishOnly,attackRates)
            : ChooseAttack(view,allies,foes,enemyHp,hand.Length,w.Combat,finishOnly,attackRates);
        if (w.Finish != 0 || search || attackRates!=null)
        {
            if (FindFinish(view,allies,enemyHp,hand.Length,Math.Max(1,w.Finish)) is { } strike) return strike;
        }
        else if ((w.Lookahead > 0 || w.Combat != 0) && Attack(true) is { } finish) return finish;
        if (transform && MasterStrike(view,allies,foes,enemyHp,hand.Length,preferTrade) is { } strikeNow)
            return strikeNow;
        var reserved = w.Future>0 ? SaveForNextTurn(hand,foes,(int)player.master.Hp,available,
            ((object[])player.morale).Length+1,allies.Length,model,w.Future) : null;
        if (guardRates!=null)
            reserved=GuardReserve(hand,foes,(int)player.master.Hp,allies.Length,guardRates) ?? reserved;
        reserved ??= ReserveBlocker(hand, foes, (int)player.master.Hp, allies.Length, w.Reserve);
        bool canStrike = w.GuardTempo > 0 && allies.Any(c => c.CardId == "S01-0212" &&
            view.LegalAttackTargets.TryGetValue(c.InstanceId, out var targets) && targets.Length > 0);
        L12CardInstance[] grave = player.Graveyard;
        bool checkCosts = (w.Planner & Chain)!=0 || w.CheckCosts || w.Finish != 0 || w.Depth != 0;
        bool TargetAvailable(string key) => (!checkCosts || Feasible(view,memory,key,allies,foes,field)) && key switch
        {
            "amaterasuKill" when w.Economy != 0 => foes.Any(c => c.CurrentCost <= 1),
            "amaterasuReady" when w.Economy != 0 => hand.Length > 0 &&
                (((object[])player.morale).Any(c => (bool)((dynamic)c).Tapped) || allies.Length > 1),
            "mengpoSilence" when w.Economy != 0 => foes.Length > 0 && hand.Length <= 5 &&
                ((object[])player.morale).Length >= (w.Economy == 1 ? 4 : 6),
            "ankhReady" when w.GuardTempo > 0 => !canStrike && hand.Length >= 2 &&
                allies.Any(c => c.CardId == "S01-0212" && c.Tapped),
            "ankhDraw" when w.GuardTempo > 0 => !canStrike && allies.Any(c => c.CardId == "S01-0212" && !c.Tapped),
            "medjedDebuff" when w.GuardTempo > 0 => foes.Any(c => c.CurrentTroops <= 1000 ||
                c.CurrentTroops <= 3000 && (!canStrike || w.GuardTempo == 2)),
            "ankhReady" when w.Economy != 0 => hand.Length > 0 && allies.Any(c => c.CardId == "S01-0212" && c.Tapped),
            "wukongTransform" => ((object[])player.morale).Length >= w.TransformAt && field[0].Contains(null)
                && (!transform || !allies.Any(c=>c.IsMasterLegion)),
            "shennongReset" when transform => !allies.Any(c=>c.IsMasterLegion) && ((object[])player.morale).Length>=1,
            "amaterasuKill" or "medjedDebuff" or "kusanagiDebuff" or "S01-0010" or "S01-0011" or "S02-0011" => foes.Length > 0,
            "kusanagiStrong" or "frontBuff" => allies.Length > 0,
            "ankhReady" => allies.Any(c => c.Tapped) && hand.Length > 0,
            "artifactSearch" => player.Relic is L12CardInstance { Tapped: false },
            "S01-0318" => (!checkCosts || (int)player.master.Hp > 1 && (field[0].Contains(null)
                    || field[1].Contains(null) && !L12ActiveDisasterRules.ForbidsBackRowLegionPlacement((view.ActiveDisaster as L12CardInstance)?.CardId)))
                && grave.Any(c => c.CardType == "legion" && catalog.Cards[c.CardId].Faction == "asgard" && c.CurrentCost <= 5),
            "S01-0319" => grave.Length >= 4 && foes.Any(c => c.CurrentTroops <= 6000),
            "S01-0418" => foes.Any(c => c.CurrentCost <= 7),
            _ => true
        };
        bool CanPlay(L12CardInstance card) => card.InstanceId != reserved && !memory.Attempted.Contains(card.InstanceId + "/")
            && TargetAvailable(card.CardId) && card.PlayBlockedReason is null && (card.PlayCost ?? card.CurrentCost) <= available;
        L12Command? Ability(string id, IEnumerable<L12AbilityView> abilities)
        {
            var a = abilities.FirstOrDefault(a => a.Enabled && TargetAvailable(a.Id) && !a.TriggerOnly &&
                (!memory.Attempted.Contains(id + "/" + a.Id) ||
                    transform && a.Id=="wukongTransform" && memory.ResetTried));
            return a == null ? null : new("activateAbility", id, Ability: a.Id);
        }
        L12Command? faction=null;
        if (w.Planner>=8)
        {
            bool CanUse(L12AbilityView a) => a.Id switch
            {
                "factionZeroRecovery" => ((object[])player.morale).Length==0 && (int)player.MoraleDeck.Count>=2,
                "factionAddActive" => available>=2 && (int)player.MoraleDeck.Count>0,
                "factionDrawMove" or "asgardDraw" => available>=2 && (int)player.libraryCount>1,
                "sunGuard" => available>=2 && field[0].Contains(null) && grave.Any(c=>c.CardId=="S01-0212"),
                "sunDraw" => available>=1 && hand.Length<=3 && (int)player.libraryCount>1,
                _ => false
            };
            var powers=(IEnumerable<L12AbilityView>)player.factionEffect.abilities;
            faction=Ability($"faction-{view.You}",powers.Where(CanUse));
            if (w.Planner>=16 && faction!=null) return faction;
        }
        var master = Ability($"master-{view.You}", (IEnumerable<L12AbilityView>)player.master.abilities);
        if (transform && !allies.Any(c=>c.IsMasterLegion))
        {
            if (player.Relic is not L12CardInstance &&
                hand.FirstOrDefault(c=>c.CardId=="S02-0104" && CanPlay(c)) is { } cauldron)
                return new("playCard",cauldron.InstanceId);
            if (master?.Ability=="wukongTransform" && field[0].Count(c=>c==null)==1) return master;
        }
        if ((w.Rhythm & FollowPlan)!=0 && previous!=null)
        {
            var next=hand.Where(c=>!c.IsCounterTactic && CanPlay(c) &&
                (c.CardType=="tactic" || c.CardType=="legion" && field[0].Contains(null)))
                .MaxBy(c=>FollowBonus(model,w,previous,c));
            if (next!=null && FollowBonus(model,w,previous,next)>=8)
                return next.CardType=="legion"
                    ? new("playCard",next.InstanceId,0,Array.IndexOf(field[0],null))
                    : new("playCard",next.InstanceId);
        }
        if ((w.Planner & Chain)!=0 || w.Sequence != 0 || w.Depth is 1 or 2)
            return PlanSequence(view,model,w,hand,field,allies,foes,grave,available,master,Attack(false),CanPlay,Ability)
                ?? faction ?? new("endTurn");
        bool deployFirst = w.Economy != 0 && field[0].Contains(null)
            && hand.Any(c => c.CardType == "legion" && CanPlay(c));
        if (master != null && !deployFirst)
        {
            if (transform && master.Ability=="wukongTransform" && faction?.Ability=="factionAddActive") return faction;
            return master;
        }
        if (!deployFirst && player.Relic is L12CardInstance relic)
        {
            if (Ability(relic.InstanceId, relic.Abilities) is { } use) return use;
        }
        else if (!deployFirst && hand.FirstOrDefault(c => c.CardType == "artifact" && CanPlay(c)) is { } artifact)
            return new("playCard", artifact.InstanceId);
        int slot = Array.IndexOf(field[0], null);
        if (slot >= 0)
        {
            if (w.Depth == 3 && DeploymentOrder(hand.Where(c=>c.CardType=="legion" && CanPlay(c)).ToArray(),
                field,available,((object[])player.morale).Length+1,model,w,previous,
                foes.Length+1-(int)player.master.Hp) is { } deployment) return deployment;
            var card = hand.Where(c => c.CardType == "legion" && CanPlay(c))
                .OrderByDescending(c => FollowBonus(model,w,previous,c)+(w.Economy == 2
                    ? 4 * c.CurrentTroops / 1000 - 3 * (c.PlayCost ?? c.CurrentCost) : 0))
                .ThenByDescending(c => w.BodyWeight * c.CurrentTroops / 1000
                    + (previous == null ? model.Opening.GetValueOrDefault(c.CardId) :
                        Math.Min(20, model.Combo.GetValueOrDefault(previous + ">" + c.CardId)))
                    + (available > c.PlayCost ? model.ReservePercent / 10 : 0)).FirstOrDefault();
            if (card != null) return new("playCard", card.InstanceId, 0, slot);
        }
        var tactic = hand.Where(c => c.CardType == "tactic" && !c.IsCounterTactic && CanPlay(c))
            .MaxBy(c => model.Opening.GetValueOrDefault(c.CardId)+FollowBonus(model,w,previous,c));
        if (tactic != null) return new("playCard", tactic.InstanceId);
        int back = Array.IndexOf(field[1], null);
        if (back >= 0)
        {
            int Priority(L12CardInstance c) => CounterValue(c,model,w.Counters,true,hand.Length,(int)player.master.Hp);
            var response = hand.Where(c => c.IsCounterTactic && CanPlay(c)).MaxBy(Priority);
            if (response != null && Priority(response) > 0)
                return new("playCard", response.InstanceId, 1, back);
        }
        if (search || w.Lookahead > 0 || w.Combat != 0)
            return Attack(false) ?? faction ?? new("endTurn");
        foreach (var (id, targets) in view.LegalAttackTargets)
        {
            var attacker = field.SelectMany(r => r).OfType<L12CardInstance>().Single(c => c.InstanceId == id);
            if (hand.Length == 0 && L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(
                (view.ActiveDisaster as L12CardInstance)?.CardId, attacker)) continue;
            var enemy = targets.FirstOrDefault(x => x != "master");
            if (w.Style != 0 && enemy != null)
            {
                var trade = foes.Where(c => targets.Contains(c.InstanceId) && c.CurrentTroops <= attacker.CurrentTroops)
                    .MaxBy(c => c.CurrentTroops);
                enemy = trade?.InstanceId ?? enemy;
                if (targets.Contains("master") && (memory.PreferFace(model.FacePercent)
                    || (w.Style == 2 && trade == null)))
                    return new("attack", id, Target: new("master"));
            }
            if (targets.Contains("master") && (enemy == null || w.Style == 0 && model.FacePercent + w.AttackBias >= 50))
                return new("attack", id, Target: new("master"));
            if (enemy != null) return new("attack", id, Target: new("legion", enemy));
        }
        return faction ?? new("endTurn");
    }

}
