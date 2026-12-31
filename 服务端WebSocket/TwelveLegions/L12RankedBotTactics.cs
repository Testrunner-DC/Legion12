namespace TwelveLegions.Server;

internal static partial class L12RankedBotStrategy
{
    // Timing is only an estimate. All options come from the acting seat's projection.
    internal static int CounterValue(L12CardInstance card, Model model, int mode, bool underThreat,
        int handSize, int hp)
    {
        int observed = model.Response.GetValueOrDefault(card.CardId);
        if (mode == 0 || !card.IsCounterTactic) return observed;
        if (mode == 2 && card.CardId == "S01-0016" && !underThreat && hp > 2 && handSize <= 3) return 0;
        return 1 + observed + (card.CardId switch
        {
            "S01-0223" or "S01-0320" or "S01-0420" => 45,
            "S01-0016" or "S01-0120" when underThreat => 100,
            _ => 0
        });
    }

    private static bool ThreatensBoard(L12GameSnapshot view, L12CardInstance[] own)
    {
        if (view.PendingDefense is L12PendingDefense d && d.AttackerPlayer != view.You) return true;
        foreach (dynamic effect in view.EffectStack)
        {
            if ((int)effect.Controller == view.You || (bool)effect.Negated) continue;
            var targets = (string[])effect.publicTargetIds;
            if (own.Any(c => targets.Contains(c.InstanceId))) return true;
        }
        return false;
    }

    internal static List<string>? PlanPrompt(L12Catalog catalog, L12GameSnapshot view, Weights plan,
        Model model, string? source, string kind, string[] options, int min, int max,
        IReadOnlyDictionary<string,string> data)
    {
        dynamic player = view.Players[view.You];
        if (plan.Counters != 0 && kind == "response" && options.Contains("pass"))
        {
            if (options.Length==1) return ["pass"];
            var own = ((object?[][])player.field).SelectMany(r => r).OfType<L12CardInstance>().ToArray();
            var hand = (L12CardInstance[])player.hand;
            bool danger = ThreatensBoard(view,own);
            var best = own.Concat(hand).Where(c => options.Contains(c.InstanceId))
                .Select(c => (c.InstanceId, Value: CounterValue(c,model,plan.Counters,danger,hand.Length,(int)player.master.Hp)))
                .Where(t => t.Value > 0).OrderByDescending(t => t.Value).FirstOrDefault();
            return [best.InstanceId ?? "pass"];
        }
        if (source == "S01-0223" && plan.Counters != 0 && options.Contains("mode:use"))
            return ["mode:use"];
        if (plan.Sequence == 0 && !(plan.Counters != 0 && source == "S01-0223")) return null;
        if (source == "S01-0213" && options.Contains("mode:use")) return ["mode:use"];
        if (source == "S02-01M1" && kind == "active-target" && min == 2 && max >= 2)
        {
            var morale = ((object[])player.morale).Where(c => options.Contains((string)((dynamic)c).InstanceId))
                .OrderByDescending(c => (bool)((dynamic)c).Tapped).Select(c => (string)((dynamic)c).InstanceId).ToArray();
            if (morale.Length >= min)
            {
                dynamic rival = view.Players[1-view.You];
                int power = ((object?[][])rival.field).SelectMany(r=>r).OfType<L12CardInstance>()
                    .Where(c=>c.CardType=="legion").Select(c=>c.CurrentTroops).DefaultIfEmpty(0).Max();
                int need = (int)rival.master.Hp <= 1 ? max : Math.Max(2, (power+999)/1000);
                int limit = plan.Sequence == 2 ? max : Math.Max(2,morale.Length-3);
                return morale.Take(Math.Min(max,Math.Min(need,limit))).ToList();
            }
        }
        if (source == "S01-01M2" && kind == "active-target" && max == 1 ||
            source == "S01-0221" && kind == "enemy-legion")
        {
            var enemies = ((object?[][])((dynamic)view.Players[1-view.You]).field)
                .SelectMany(r=>r).OfType<L12CardInstance>().Where(c=>options.Contains(c.InstanceId));
            if (enemies.MaxBy(c => c.CurrentTroops) is { } target) return [target.InstanceId];
        }
        if (source is "S01-0223" or "S01-0221" && kind == "optional-card" && max == 1)
        {
            var grave = ((L12CardInstance[])player.Graveyard).Where(c=>options.Contains(c.InstanceId));
            if (grave.MaxBy(c => (c.CardType=="legion" ? 100 : 0) + model.Keep.GetValueOrDefault(c.CardId,50))
                is { } recover) return [recover.InstanceId];
        }
        if (source == "S01-04M2" && kind == "active-target" && max == 1)
        {
            var legal = ((object?[][])player.field)[0].OfType<L12CardInstance>()
                .Where(c => options.Contains(c.InstanceId) && view.LegalAttackTargets.ContainsKey(c.InstanceId));
            if (legal.MaxBy(c=>c.CurrentTroops) is { } attacker) return [attacker.InstanceId];
        }
        if (data.GetValueOrDefault("action") is "festival-hand" or "festival-grave" && min==1 && max==1)
        {
            bool keep = data["action"] == "festival-hand";
            int Value(string id)
            {
                if (!data.TryGetValue(id+":cardId",out var cid) || !catalog.Cards.TryGetValue(cid,out var c)) return 0;
                return (c.CardType == "legion" ? 100 : 0) + model.Keep.GetValueOrDefault(cid,50);
            }
            return options.OrderByDescending(id=>keep ? Value(id) : -Value(id)).Take(1).ToList();
        }
        if (data.GetValueOrDefault("action") == "canopic-four" && max > 0)
        {
            var targets = ((object?[][])player.field).SelectMany(row=>row).OfType<L12CardInstance>()
                .Where(c=>options.Contains(c.InstanceId)).OrderByDescending(c=>c.CurrentTroops)
                .Take(max).Select(c=>c.InstanceId).ToList();
            if (targets.Count >= min) return targets;
        }
        return null;
    }

    private sealed record MoveChoice(L12Command Action, int Value, int Cost, bool Attacks = false);

    // Estimate the first two uses of this turn's resources. Never commit the follow-up:
    // the engine can change slots, costs or attack permissions between commands.
    private static L12Command? PlanSequence(L12GameSnapshot view, Model model, Weights w,
        L12CardInstance[] hand, object?[][] field, L12CardInstance[] allies, L12CardInstance[] foes,
        L12CardInstance[] grave, int available, L12Command? master, L12Command? attack,
        Func<L12CardInstance,bool> canPlay, Func<string,IEnumerable<L12AbilityView>,L12Command?> ability)
    {
        dynamic player = view.Players[view.You];
        string leader = player.master.MasterId;
        int front=Array.IndexOf(field[0],null), back=Array.IndexOf(field[1],null);
        var moves = new List<MoveChoice>();
        bool guardReady = grave.Any(c=>c.CardId=="S01-0212") && front>=0;
        bool canAttack = attack != null;
        int mana = available;
        if (master != null)
        {
            var (value,cost) = master.Ability switch
            {
                "medjedDebuff" => (foes.Any(c=>c.CurrentTroops<=1000) ? 144 : 64,1),
                "wukongTransform" => (front>=0 && field[0].Count(c=>c==null)==1 ? 135 : 64,2),
                "amaterasuKill" => (135,1),
                "amaterasuReady" => (mana==0 || allies.Length>1 ? 112 : 45,0),
                "frontBuff" => (canAttack ? 128 : 10,1),
                "mengpoSilence" => (canAttack ? 99 : 61,1),
                "sifCycle" => (hand.Length<=3 ? 145 : 87,0),
                _ => (68,1)
            };
            moves.Add(new(master,value,cost));
        }
        if (guardReady)
        foreach (var unit in allies.Where(c=>c.CardId=="S01-0214" && !c.Tapped))
        {
            var summon=ability(unit.InstanceId,unit.Abilities.Where(a=>a.Id=="cleopatraGuard"));
            if (summon != null)
                moves.Add(new(summon,view.LegalAttackTargets.ContainsKey(unit.InstanceId) && w.Sequence==1 ? 46 : 155,1));
        }
        var relic = player.Relic as L12CardInstance;
        if (relic != null && ability(relic.InstanceId,relic.Abilities) is { } use)
            moves.Add(new(use,use.Ability is "ankhDraw" or "shennongReset" ? 105 : 84,0));
        if (attack != null) moves.Add(new(attack,w.Sequence==1 ? 56 : 79,0,true));
        foreach (var card in hand.Where(canPlay))
        {
            int cost=card.PlayCost ?? card.CurrentCost;
            int value=model.Opening.GetValueOrDefault(card.CardId)/8;
            if (card.CardType=="legion")
            {
                var profile=L12StructuredCardRules.CombatProfile(card,1);
                bool ranged=profile.HasRangeBonus && profile.HasRangedNoLoss;
                int row=ranged && back>=0 && (!w.CheckCosts && w.Finish==0 && w.Depth==0 && (w.Planner & Chain)==0 ||
                    !L12ActiveDisasterRules.ForbidsBackRowLegionPlacement((view.ActiveDisaster as L12CardInstance)?.CardId)) && (leader=="S01-02M3" || front<0 || w.Sequence==2) ? 1 : 0;
                int slot=row==0 ? front : back;
                if (slot<0) continue;
                value+=70+card.CurrentTroops/200-2*cost;
                if (guardReady && card.CardId is "S01-0208" or "S01-0214") value+=45;
                if (card.CardId=="S01-0210" && allies.Any(c=>c.Tapped && c.CardId=="S01-0212")) value+=38;
                moves.Add(new(new("playCard",card.InstanceId,row,slot),value,cost));
            }
            else if (card.CardType=="artifact" && (relic==null || card.CardId is "S01-0217" or "S01-0218" or "S01-0219" or "S01-0220"))
            {
                bool bonus = card.CardId=="S01-0219" || card.CardId=="S01-0218" && hand.Any(c=>c.CardType=="tactic");
                moves.Add(new(new("playCard",card.InstanceId),value+(bonus ? 155 : 78),cost));
            }
            else if (card.IsCounterTactic && back>=0)
            {
                int rank=CounterValue(card,model,w.Counters,true,hand.Length,(int)player.master.Hp);
                if (rank>0) moves.Add(new(new("playCard",card.InstanceId,1,back),48+rank/5,cost));
            }
            else if (card.CardType=="tactic" && !card.IsCounterTactic)
            {
                int score=card.CardId switch
                {
                    "S01-0221" when foes.Any(c=>c.CurrentTroops<=5000) => 121,
                    "S01-0222" when !hand.Any(c=>c.CardType=="legion") => 123,
                    _ => 68
                };
                moves.Add(new(new("playCard",card.InstanceId),value+score,cost));
            }
        }
        if (moves.Count==0) return null;
        if ((w.Planner & Chain)!=0)
        {
            // Merge deployment, relics, buffs and attacks into one three-source
            // search even for profiles previously using deployment-only planning.
            var plan=w with { Depth=2,Read=Math.Max(1,w.Read),Future=Math.Max(1,w.Future) };
            return BestSequence(moves,mana,field,hand,model,plan,((object[])player.morale).Length+1,
                foes.Length+1-(int)player.master.Hp,ResponseRisk(view,model));
        }
        if (w.Depth!=0)
            return BestSequence(moves,mana,field,hand,model,w,((object[])player.morale).Length+1,
                foes.Length+1-(int)player.master.Hp,w.Read>0 ? ResponseRisk(view,model) : 0);
        int PairValue(MoveChoice first)
        {
            int next = 0;
            foreach (var second in moves)
            {
                if (first==second || first.Action.CardInstanceId==second.Action.CardInstanceId ||
                    first.Cost+second.Cost>mana) continue;
                if (first.Action.Row is int row && second.Action.Row==row && field[row].Count(c=>c==null)<2) continue;
                int bonus=first.Action.Type=="playCard" && second.Action.Ability=="amaterasuReady" ? 24 : 0;
                if (first.Action.Ability=="frontBuff" && second.Attacks) bonus+=25;
                next=Math.Max(next,second.Value+bonus);
            }
            return 10*first.Value+6*next;
        }
        return moves.MaxBy(PairValue)!.Action;
    }
}
