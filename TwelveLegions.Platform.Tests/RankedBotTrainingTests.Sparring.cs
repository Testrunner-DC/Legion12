using System.Diagnostics;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    private sealed record Observations(Dictionary<string,int> Ban, Dictionary<string,int> BanOffer,
        Dictionary<string,int> Pick, Dictionary<string,int> PickOffer, Dictionary<int,int> Reserve);
    private sealed record Weights(int KeepThreshold, int BodyWeight, int AttackBias);
    private sealed record Model(Dictionary<string,int> Keep, Dictionary<string,int> Opening,
        Dictionary<string,int> Combo, Dictionary<string,int> Ban, Dictionary<string,int> Pick,
        Dictionary<string,int> Response, int FacePercent, int DefensePercent, int ReservePercent);
    private static Model Fit(Selection choice, Counts count, Observations obs, IReadOnlyList<string> pool)
    {
        var cards = choice.Deck.CardIds.Distinct().ToArray();
        int Rate(int n,int total,int prior) => (100*n + 6*prior)/(total+6);
        Dictionary<string,int> Preference(Dictionary<string,int> taken, Dictionary<string,int> offered, int unseen)
            => pool.ToDictionary(id => id,id => Rate(taken.GetValueOrDefault(id),offered.GetValueOrDefault(id),offered.GetValueOrDefault(id)==0 ? unseen : 0));
        return new(cards.ToDictionary(c => c,c => Rate(count.Keep.GetValueOrDefault(c),
                count.Seen.GetValueOrDefault(c),Catalog.Cards[c].Cost <= 3 ? 65 : 35)),
            cards.ToDictionary(c => c,c => Rate(count.First.GetValueOrDefault(c),count.Play.GetValueOrDefault(c),0)),
            count.Pair.Where(k => k.Key.Split('>').All(cards.Contains)).ToDictionary(k => k.Key,k => k.Value),
            Preference(obs.Ban,obs.BanOffer,0),Preference(obs.Pick,obs.PickOffer,50),
            cards.ToDictionary(c => c,c => count.Response.GetValueOrDefault(c)),
            Rate(count.Attack.GetValueOrDefault("master"),count.Attack.Values.Sum(),50),
            Rate(count.Defend.GetValueOrDefault("use"),count.Defend.Values.Sum(),30),
            Rate(obs.Reserve.Where(k => k.Key > 0).Sum(k => k.Value),obs.Reserve.Values.Sum(),20));
    }

    // Only the seat projection reaches decisions. A prompt is never resolved using the
    // opponent's choices, deck order, hidden cards or the game's random state.
    private static L12Command Decide(L12GameSnapshot view, Model model, Weights w, string? previous)
    {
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
                var data = (IReadOnlyDictionary<string,string>)p.Data;
                chosen = options.OrderByDescending(id => values.Single(k =>
                    Catalog.Cards[k.Key].NameZh == data[id]).Value).Take(n).ToList();
            }
            else if (kind == "response" && options.Contains("pass"))
            {
                var possible = ((object?[][])player.field).SelectMany(r=>r).OfType<L12CardInstance>()
                    .Concat((L12CardInstance[])player.hand)
                    .Where(c=>options.Contains(c.InstanceId) && model.Response.GetValueOrDefault(c.CardId)>0);
                chosen = [possible.MaxBy(c=>model.Response[c.CardId])?.InstanceId ?? "pass"];
            }
            else if (options.Contains("pass")) chosen = ["pass"];
            else if (options.Contains("mode:none")) chosen = ["mode:none"];
            else if (options.Contains("first") && options.Contains("second")) chosen = ["first"];
            else chosen = options.Take(n).ToList();
            if (((IReadOnlyDictionary<string,string>)p.Data).GetValueOrDefault("placementMode")
                is "all-bottom" or "split-top-bottom" or "all-top-bottom")
                return new("resolvePrompt",PromptId:(string)p.PromptId,BottomCardInstanceIds:chosen);
            return new("resolvePrompt",PromptId:(string)p.PromptId,CardInstanceIds:chosen);
        }

        L12CardInstance[] hand = player.hand;
        if (view.Phase == L12Phase.Mulligan)
            return new("mulligan", CardInstanceIds:hand.Where(c =>
                model.Keep.GetValueOrDefault(c.CardId,50) < w.KeepThreshold).Select(c => c.InstanceId).ToList());
        if (view.PendingDefense is L12PendingDefense defense)
        {
            var blocker = !defense.SureHit && defense.Target.Type == "master" && hand.Length >= Math.Max(3,1+defense.DefenseExtraDiscardRequired) &&
                (defense.AttackValue >= 3000 || model.DefensePercent >= 35)
                ? hand.Where(c => c.CardType == "legion" && c.CurrentTroops >= defense.AttackValue)
                    .OrderBy(c => c.CurrentTroops).FirstOrDefault() : null;
            return new("resolveDefense",CardInstanceIds:blocker == null ? [] : [blocker.InstanceId]);
        }
        object?[][] field = player.field;
        int available = player.spendableResourceCount;
        int slot = Array.IndexOf(field[0],null);
        if (slot >= 0)
        {
            var card = hand.Where(c => c.CardType == "legion" && c.PlayBlockedReason is null &&
                (c.PlayCost ?? c.CurrentCost) <= available)
                .OrderByDescending(c => w.BodyWeight * c.CurrentTroops / 1000
                    + (previous == null ? model.Opening.GetValueOrDefault(c.CardId) :
                        Math.Min(20,model.Combo.GetValueOrDefault(previous+">"+c.CardId)))
                    + (available > c.PlayCost ? model.ReservePercent / 10 : 0)).FirstOrDefault();
            if (card != null) return new("playCard",card.InstanceId,0,slot);
        }
        int back = Array.IndexOf(field[1],null);
        if (back >= 0)
        {
            var response = hand.Where(c => c.IsCounterTactic && c.PlayBlockedReason is null && c.PlayCost <= available)
                .MaxBy(c => model.Response.GetValueOrDefault(c.CardId));
            if (response != null && model.Response.GetValueOrDefault(response.CardId)>0)
                return new("playCard",response.InstanceId,1,back);
        }
        foreach (var (id,targets) in view.LegalAttackTargets)
        {
            var attacker = field.SelectMany(r=>r).OfType<L12CardInstance>().Single(c=>c.InstanceId==id);
            if (hand.Length == 0 && L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(
                (view.ActiveDisaster as L12CardInstance)?.CardId,attacker)) continue;
            var enemy = targets.FirstOrDefault(x => x != "master");
            if (targets.Contains("master") && (enemy == null || model.FacePercent+w.AttackBias >= 50))
                return new("attack",id,Target:new("master"));
            if (enemy != null) return new("attack",id,Target:new("legion",enemy));
        }
        return new("endTurn");
    }

    private static readonly Weights Baseline = new(50,5,0);
    private sealed record Outcome(int Value,int Commands,int Plays,int Attacks,int Responses);
    private static Outcome Spar(L12OperationsPolicySnapshot policy, Selection[] picks, Model[] models,
        int index, int rival, int seat, int seed, Weights weights, List<double> timings, HashSet<string> seen)
    {
        int[] order = seat == 0 ? [index,rival] : [rival,index];
        var g = new L12GameEngine(Catalog,"local-"+seed,"OFFLINE",seed,["A","B"],
            order.Select(i => picks[i].Deck).ToArray(),disasterMode:"season",operationsPolicy:policy,
            stateFormatVersion:L12PersistenceContract.CurrentStateFormatVersion,utcNow:() => policy.Season.StartsAt!.Value);
        var s = g.State;
        Assert.Equal(policy.DisasterCardIds.SkipLast(1),s.DisasterPool.Select(c => c.CardId));
        var last = new string?[2];
        int commands = 0, attacks = 0, plays = 0, responses = 0;
        while (s.Phase != L12Phase.GameOver)
        {
            if (++commands > 500) throw new InvalidOperationException($"stalled {seed} {s.PendingPrompts.FirstOrDefault()?.Continuation}");
            if (s.ActiveDisaster is { } disaster)
            {
                Assert.Contains(disaster.CardId,policy.DisasterCardIds);
                seen.Add(disaster.CardId);
            }
            int actor = s.PendingPrompts.FirstOrDefault()?.PlayerIndex ??
                (s.Phase == L12Phase.Mulligan ? (s.Players[0].MulliganDone ? 1 : 0)
                : s.PendingDefense is {Stage:L12CombatStage.DefenseChoice} combat ? 1-combat.AttackerPlayer : s.ActivePlayer);
            var snapshot = g.SnapshotFor(actor);
            string? context = s.PendingPrompts.FirstOrDefault()?.Continuation;
            var started = Stopwatch.GetTimestamp();
            var command = Decide(snapshot,models[order[actor]],actor == seat ? weights : Baseline,last[actor]);
            timings.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            if (command.Type == "playCard")
            {
                last[actor] = s.Players[actor].Hand.Single(c => c.InstanceId == command.CardInstanceId).CardId;
                plays++;
            }
            if (context == "stack-response" && command.CardInstanceIds is [not "pass"]) responses++;
            if (command.Type == "attack") attacks++;
            if (command.Type == "endTurn") last[actor] = null;
            var result = g.Handle(actor,command);
            if (!result.Accepted) throw new InvalidOperationException($"{index}/{rival}/{seat}/{seed} {command.Type} {context} {last[actor]} {result.Error}");
        }
        var value = s.Winner is 0 or 1 ? (s.Winner == seat ? 1 : -1) : 0;
        return new(value,commands,plays,attacks,responses);
    }

    private void Train(L12OperationsPolicySnapshot policy, Selection[] picks, Dictionary<string,Counts> stats,
        Dictionary<string,Observations> observations)
    {
        var models = picks.Select(p => Fit(p,stats[p.Deck.MasterId],observations[p.Deck.MasterId],
            policy.DisasterCardIds.Take(policy.DisasterCardIds.Count-1).ToArray())).ToArray();
        var timings = new List<double>();
        var seen = new HashSet<string>();
        Weights[] candidates = [Baseline,new(60,8,15),new(45,3,-15)];
        var all = new List<Outcome>();
        for (int i=0;i<picks.Length;i++)
        {
            int Score(Weights w, int start, int rounds)
            {
                int sum=0;
                for (int j=0;j<rounds;j++)
                for (int seat=0;seat<2;seat++)
                {
                    var result = Spar(policy,picks,models,i,(i+1+j%5)%picks.Length,seat,start+j,w,timings,seen);
                    all.Add(result);
                    sum+=result.Value;
                }
                return sum;
            }
            var w = candidates.MaxBy(candidate => Score(candidate,12300+i*100,5))!;
            int before = Score(Baseline,51200+i*100,10);
            int after = Score(w,51200+i*100,10);
            output.WriteLine($"baseline={before} candidate={after} {picks[i].Deck.MasterId}");
            output.WriteLine("PROFILE "+JsonSerializer.Serialize(new { policy.VersionId, Batch=i/2+1,
                Selection=picks[i], Model=models[i], Candidate=w, Baseline, HoldoutGames=20, Before=before, After=after },Json));
        }
        timings.Sort();
        output.WriteLine($"runs={all.Count} commands={all.Sum(r => r.Commands)} plays={all.Sum(r => r.Plays)} attacks={all.Sum(r => r.Attacks)} responses={all.Sum(r => r.Responses)} p95_ms={timings[timings.Count*95/100]:F4} active={string.Join(',',seen)}");
        Assert.Equal(420, all.Count);
        Assert.True(all.Sum(r => r.Attacks)>0 && all.Sum(r => r.Plays)>0);
        Assert.True(seen.SetEquals(policy.DisasterCardIds), "Not all season disasters reached active play");
    }
}
