namespace TwelveLegions.Server;

internal static partial class L12RankedBotStrategy
{
    private static int PredictedHits(L12CardInstance c,string? disaster,int turn) =>
        1 + (L12StructuredCardSemantics.HasEffectiveStrongAttack(c) ? 1 : 0)
        + (c.DisasterLevel > 0 && L12ActiveDisasterRules.DisasterLegionMasterDamageBonus(disaster) ? 1 : 0)
        + (c.MasterAttackDamageBonusUntilTurn == turn ? c.MasterAttackDamageBonus : 0)
        + (c.CardId == "S02-0607" && c.GawainMasterDamageBonusUntilTurn == turn ? c.GawainMasterDamageBonus : 0);

    // Direct damage is a public upper bound before responses. Attack legality, blocks,
    // actual damage and all triggers still come from the engine after each decision.
    internal static L12Command? FindFinish(L12GameSnapshot view, L12CardInstance[] allies,
        int hp, int hand, int mode)
    {
        if (hp <= 0) return null;
        string? disaster = (view.ActiveDisaster as L12CardInstance)?.CardId;
        var moves = new List<(L12CardInstance Unit,int Damage,int Tax)>();
        foreach (var c in allies)
        {
            if (!view.LegalAttackTargets.TryGetValue(c.InstanceId,out var targets) || !targets.Contains("master")) continue;
            int tax = L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(disaster,c) ? 1 : 0;
            if (tax > hand) continue;
            int damage = PredictedHits(c,disaster,view.TurnSerial);
            if (damage > 0) moves.Add((c,damage,tax));
        }
        if (moves.Sum(m => m.Damage) < hp) return null;
        int best = int.MinValue;
        string? first = null;
        void Search(int start,int left,int spent,int steps,int strength,string? id)
        {
            if (left <= 0)
            {
                int score = strength - steps*200 - spent*30;
                if (score > best) { best = score; first = id; }
                return;
            }
            for (int i=start; i<moves.Count; i++)
            {
                var m = moves[i];
                if (spent + m.Tax > hand) continue;
                int priority = (mode == 1 ? 10*m.Damage : 0) + Math.Clamp(m.Unit.CurrentTroops/500,0,40) - m.Tax;
                Search(i+1,left-m.Damage,spent+m.Tax,steps+1,Math.Max(strength,priority),
                    priority > strength ? m.Unit.InstanceId : id);
            }
        }
        Search(0,hp,0,0,int.MinValue,null);
        return first == null ? null : new("attack",first,Target:new("master"));
    }

    private static bool Feasible(L12GameSnapshot view, Memory memory, string key, L12CardInstance[] allies,
        L12CardInstance[] foes, object?[][] field)
    {
        dynamic player = view.Players[view.You];
        var relic = player.Relic as L12CardInstance;
        var morale = (object[])player.morale;
        bool Available(string ability) => relic != null && !memory.Attempted.Contains(relic.InstanceId+"/"+ability);
        bool Faction(L12CardInstance card, string faction) => card.Faction == faction ||
            card.Faction == "universal" && (string)player.Faction == faction &&
            (relic?.CardId == "S02-0008" || ((L12CardInstance[])player.ExtraRelics).Any(c=>c.CardId=="S02-0008"));
        bool CanMoveEnemy()
        {
            var other = (object?[][])((dynamic)view.Players[1-view.You]).field;
            for (int r=0; r<2; r++)
            {
                if (r==0 && L12ActiveDisasterRules.ForbidsBackRowLegionPlacement((view.ActiveDisaster as L12CardInstance)?.CardId)) continue;
                for (int slot=0;slot<other[r].Length;slot++)
                    if (other[r][slot] is L12CardInstance { CardType:"legion", Hidden:false } && other[1-r][slot]==null)
                        return true;
            }
            return false;
        }
        return key switch
        {
            "kusanagiStrong" => Available("kusanagiDebuff") && allies.Any(c=>Faction(c,"gaotianyuan")),
            "kusanagiDebuff" => Available("kusanagiStrong"),
            "shennongReset" => relic is { Tapped:false } && morale.Length>0 &&
                memory.Attempted.Any(id=>id.StartsWith($"master-{view.You}/",StringComparison.Ordinal)),
            "ankhReady" => relic is { Tapped:false } && allies.Any(c=>L12StructuredCardSemantics.IsTombGuard(c.CardId)
                && c.Tapped && c.CannotReadyByEffectUntilTurn<view.TurnSerial),
            "ankhDraw" => relic is { Tapped:false },
            "artifactSearch" => ((L12CardInstance[])player.hand).Length>0,
            "artifactDraw" => relic is { Tapped:false } && morale.Any(c=>!(bool)((dynamic)c).Tapped),
            "S02-0011" => foes.Any(c=>c.OriginalTroops<=2000),
            "S02-0206" => field[0].OfType<L12CardInstance>().Any(c=>c.CardType=="legion" && Faction(c,"taiyangcheng")),
            "ST03-10" => allies.Any(c=>Faction(c,"asgard")),
            "S01-0010" => CanMoveEnemy(),
            _ => true
        };
    }

    // Limit branching to three different sources. A projected move only reserves slots and
    // resources, never draws a hypothetical card or resolves an effect on a copied board.
    private static L12Command? BestSequence(List<MoveChoice> moves, int mana, object?[][] field,
        L12CardInstance[] hand, Model model, Weights weights, int nextMana, int threat, int risk)
    {
        int front = field[0].Count(c=>c==null), back = field[1].Count(c=>c==null);
        var options = moves.Select(m => (Move:m, Card:hand.FirstOrDefault(c=>c.InstanceId==m.Action.CardInstanceId))).ToArray();
        int best = int.MinValue;
        L12Command? chosen = null;
        int Search(int depth, int left, int freeFront, int freeRear, int relics, int a, int b)
        {
            int high = 0;
            for (int i=0;i<options.Length;i++)
            {
                var (m,c) = options[i];
                var cmd = m.Action;
                if (a>=0 && cmd.CardInstanceId==options[a].Move.Action.CardInstanceId ||
                    b>=0 && cmd.CardInstanceId==options[b].Move.Action.CardInstanceId) continue;
                if (m.Cost>left || cmd.Row==0 && freeFront==0 || cmd.Row==1 && freeRear==0) continue;
                int artifact = c?.CardType=="artifact" ? 1 : 0;
                if (artifact+relics>1) continue;
                int score=m.Value;
                int prev=b>=0 ? b : a;
                if (prev>=0)
                {
                    var previous=options[prev];
                    if (previous.Card!=null && c!=null)
                        score+=Math.Min(32,model.Combo.GetValueOrDefault(previous.Card.CardId+">"+c.CardId));
                    if (previous.Card!=null && c!=null)
                        score+=FollowBonus(model,weights,previous.Card.CardId,c);
                    if (previous.Move.Action.Ability=="frontBuff" && m.Attacks) score+=32;
                    if (previous.Card!=null && cmd.Ability=="amaterasuReady") score+=24;
                }
                if (weights.Depth==2 && m.Attacks && cmd.Target?.Type=="legion") score+=34;
                if (weights.Read>0)
                {
                    if (c!=null) score+=(model.Tempo?.GetValueOrDefault(c.CardId) ?? 0)/3;
                    if (m.Attacks) score-=risk/4;
                    if (c?.IsCounterTactic==true && threat>0) score+=15;
                }
                if (weights.Future>0 && c!=null)
                {
                    int danger=threat>0 ? 1 : 0;
                    if (c.CardType=="legion") score+=Math.Min(30,c.CurrentTroops/300)*(1+danger);
                    if (c.CardType=="tactic" && !c.IsCounterTactic && hand.Length<=2 && danger==0) score-=35;
                    // Price the lost option of keeping this card for a stronger next turn.
                    if (weights.Future==2 && c.CurrentCost<=nextMana && c.CardType=="legion" && danger==0)
                        score-=model.Keep.GetValueOrDefault(c.CardId,50)/3;
                }
                if ((weights.Planner & Chain)!=0)
                {
                    // Encourage preparing a cheap attack before spending the remaining
                    // morale. Keep a last blocker when under pressure.
                    if (m.Attacks && cmd.Target?.Type=="master") score+=20;
                    if (cmd.Ability=="frontBuff" && a<0 && moves.Any(option=>option.Attacks)) score+=32;
                    if (c?.CardType=="legion" && threat>0 && hand.Length==1 && front<field[0].Length) score-=50;
                    if (c!=null && depth>1 && left==m.Cost) score+=12;
                }
                int value=score*10;
                if (depth<3)
                {
                    int future=Search(depth+1,left-m.Cost,freeFront-(cmd.Row==0?1:0),freeRear-(cmd.Row==1?1:0),
                        artifact+relics,depth==1 ? i:a,depth==2 ? i:-1);
                    value+=future*(weights.Depth==1?7:8)/10;
                }
                if (depth==1 && value>best) { best=value; chosen=cmd; }
                high=Math.Max(high,value);
            }
            return high;
        }
        Search(1,mana,front,back,0,-1,-1);
        return chosen;
    }

    internal static L12Command? DeploymentOrder(L12CardInstance[] cards, object?[][] field, int available,
        int next, Model model, Weights plan, string? previous, int threat)
    {
        int slot=Array.IndexOf(field[0],null);
        if (slot<0 || cards.Length==0) return null;
        var moves=new List<MoveChoice>();
        foreach (var c in cards)
        {
            int cost=c.PlayCost??c.CurrentCost;
            int value=50+Math.Clamp(c.CurrentTroops/150,0,70)-Math.Max(0,cost)*2;
            if (previous!=null) value+=Math.Min(24,model.Combo.GetValueOrDefault(previous+">"+c.CardId));
            else value+=model.Opening.GetValueOrDefault(c.CardId)/5;
            moves.Add(new(new("playCard",c.InstanceId,0,slot),value+FollowBonus(model,plan,previous,c),cost));
        }
        return BestSequence(moves,available,field,cards,model,plan,next,threat,0);
    }

    internal static int ResponseRisk(L12GameSnapshot view, Model model)
    {
        dynamic opponent=view.Players[1-view.You];
        int covered=((object?[][])opponent.field)[1].Count(x=>x!=null && (x is not L12CardInstance card || card.Hidden));
        if (covered==0) return 0;
        int rate=model.CounterRates?.GetValueOrDefault((string)opponent.master.MasterId,50) ?? 50;
        // Historical frequency is match-level. This is a risk score, not a calibrated
        // probability of this specific covered card being a counter.
        return Math.Min(100,rate+10*(covered-1));
    }

    internal static bool Redraw(L12CardInstance card, Model model, Weights plan)
    {
        int keep=model.Keep.GetValueOrDefault(card.CardId,50);
        int tempo=model.Tempo?.GetValueOrDefault(card.CardId) ?? 0;
        if (plan.Read>0) keep+=Math.Min(25,tempo/(plan.Read==1?4:2));
        if (plan.Future>0 && card.CardType=="legion")
            keep+=card.CurrentCost<=3 ? 20 : card.CurrentCost>=6 ? -12 : 0;
        return keep<plan.KeepThreshold;
    }

    internal static string? SaveForNextTurn(L12CardInstance[] hand, L12CardInstance[] foes, int hp,
        int active, int next, int board, Model model, int mode)
    {
        if (board==0 || hand.Length==0 || hand.Length<2 && mode!=3) return null;
        var bodies=hand.Where(c=>c.CardType=="legion").ToArray();
        if (foes.Length>=hp-1)
        {
            var blocker=ReserveBlocker(bodies,foes,hp,board,2);
            if (blocker!=null) return blocker;
        }
        // Save a cheap follow-up only if another deployment this turn leaves no
        // other playable legion for the next turn. Re-check after a draw or removal.
        if (mode==3 && board>=2 && foes.Length<board && bodies.Length==1 && bodies[0].CurrentCost<=next)
            return bodies[0].InstanceId;
        if (mode!=2 || board<2 || foes.Length>=board || bodies.Length!=2) return null;
        var ready=bodies.Where(c=>(c.PlayCost??c.CurrentCost)<=active && c.CurrentCost<=next).ToArray();
        if (ready.Length!=2) return null;
        var keep=ready.MaxBy(c=>model.Keep.GetValueOrDefault(c.CardId,50)+model.Opening.GetValueOrDefault(c.CardId));
        return keep?.InstanceId;
    }
}
