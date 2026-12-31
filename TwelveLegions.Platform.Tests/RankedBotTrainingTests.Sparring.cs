using System.Diagnostics;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    private sealed record Observations(Dictionary<string, int> Ban, Dictionary<string, int> BanOffer,
        Dictionary<string, int> Pick, Dictionary<string, int> PickOffer, Dictionary<int, int> Reserve);
    private static Model Fit(Selection choice, Counts count, Observations obs, IReadOnlyList<string> pool)
    {
        var cards = choice.Deck.CardIds.Distinct().ToArray();
        int Rate(int n, int total, int prior) => (100 * n + 6 * prior) / (total + 6);
        Dictionary<string, int> Preference(Dictionary<string, int> taken, Dictionary<string, int> offered, int unseen)
            => pool.ToDictionary(id => id, id => Rate(taken.GetValueOrDefault(id), offered.GetValueOrDefault(id), offered.GetValueOrDefault(id) == 0 ? unseen : 0));
        return new(cards.ToDictionary(c => c, c => Rate(count.Keep.GetValueOrDefault(c),
                count.Seen.GetValueOrDefault(c), Catalog.Cards[c].Cost <= 3 ? 65 : 35)),
            cards.ToDictionary(c => c, c => Rate(count.First.GetValueOrDefault(c), count.Play.GetValueOrDefault(c), 0)),
            count.Pair.Where(k => k.Key.Split('>').All(cards.Contains)).ToDictionary(k => k.Key, k => k.Value),
            Preference(obs.Ban, obs.BanOffer, 0), Preference(obs.Pick, obs.PickOffer, 50),
            cards.ToDictionary(c => c, c => count.Response.GetValueOrDefault(c)),
            Rate(count.Attack.GetValueOrDefault("master"), count.Attack.Values.Sum(), 50),
            Rate(count.Defend.GetValueOrDefault("use"), count.Defend.Values.Sum(), 30),
            Rate(obs.Reserve.Where(k => k.Key > 0).Sum(k => k.Value), obs.Reserve.Values.Sum(), 20));
    }

    private static readonly Weights Baseline = new(50, 5, 0);
    private sealed record Outcome(int Value, int Commands, int Plays, int Attacks, int Responses, int Rejected, int Abilities);
    private static Outcome Spar(L12OperationsPolicySnapshot policy, Selection[] picks, Model[] models,
        int index, int rival, int seat, int seed, Weights weights, List<double> timings, HashSet<string> seen,
        Weights[]? opponents = null, Action<L12Command, L12GameSnapshot>? observe = null, Attempts? attempts = null)
    {
        int[] order = seat == 0 ? [index, rival] : [rival, index];
        var g = new L12GameEngine(Catalog, "local-" + seed, "OFFLINE", seed, ["A", "B"],
            order.Select(i => picks[i].Deck).ToArray(), disasterMode: "season", operationsPolicy: policy,
            stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion, utcNow: () => policy.Season.StartsAt!.Value);
        var s = g.State;
        Assert.Equal(policy.DisasterCardIds.SkipLast(1), s.DisasterPool.Select(c => c.CardId));
        var last = new string?[2];
        Memory[] memory = [new(), new()];
        int rejected = 0, abilities = 0;
        bool checkedHidden = false;
        int commands = 0, attacks = 0, plays = 0, responses = 0;
        int turn = -1, turnCommands = 0;
        while (s.Phase != L12Phase.GameOver)
        {
            if (turn != s.TurnSerial) { turn = s.TurnSerial; turnCommands = 0; }
            // Full prior-policy opponents can sustain long games. Require ongoing turn
            // progress past 500 commands and cap both a single turn and the whole game.
            int limit = attempts != null ? 1500 : opponents == null ? 500 : Math.Clamp(20 * s.TurnSerial, 500, 1500);
            if (++commands > limit || ++turnCommands > 150) throw new InvalidOperationException($"stalled {index}/{rival}/{seat}/{seed} turn={s.TurnSerial} attacks={attacks} plays={plays} rejected={rejected} abilities={abilities} {s.PendingPrompts.FirstOrDefault()?.Continuation}");
            if (s.ActiveDisaster is { } disaster)
            {
                Assert.Contains(disaster.CardId, policy.DisasterCardIds);
                seen.Add(disaster.CardId);
            }
            int actor = s.PendingPrompts.FirstOrDefault()?.PlayerIndex ??
                (s.Phase == L12Phase.Mulligan ? (s.Players[0].MulliganDone ? 1 : 0)
                : s.PendingDefense is { Stage: L12CombatStage.DefenseChoice } combat ? 1 - combat.AttackerPlayer : s.ActivePlayer);
            var snapshot = g.SnapshotFor(actor);
            string? context = s.PendingPrompts.FirstOrDefault()?.Continuation;
            var started = Stopwatch.GetTimestamp();
            var actingWeights = actor == seat ? weights : opponents?[order[actor]] ?? Baseline;
            var command = Decide(Catalog, snapshot, models[order[actor]], actingWeights, memory[actor]);
            if (actor==seat && attempts!=null)
                attempts.Before(command,snapshot,Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            if (!checkedHidden && command.Type == "mulligan")
            {
                var rivalState = s.Players[1 - actor];
                Assert.NotEmpty(rivalState.Hand);
                (rivalState.Hand[0], rivalState.Library[^1]) = (rivalState.Library[^1], rivalState.Hand[0]);
                var shadow = Decide(Catalog, g.SnapshotFor(actor), models[order[actor]], actingWeights, new());
                Assert.Equal(JsonSerializer.Serialize(command), JsonSerializer.Serialize(shadow));
                (rivalState.Hand[0], rivalState.Library[^1]) = (rivalState.Library[^1], rivalState.Hand[0]);
                checkedHidden = true;
            }
            memory[actor].Record(command, snapshot);
            timings.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            if (command.Type == "playCard")
            {
                last[actor] = s.Players[actor].Hand.Single(c => c.InstanceId == command.CardInstanceId).CardId;
                plays++;
            }
            if (context == "stack-response" && command.CardInstanceIds is [not "pass"]) responses++;
            if (command.Type == "attack") attacks++;
            if (command.Type == "endTurn") last[actor] = null;
            var result = g.Handle(actor, command);
            if (actor == seat) attempts?.Note(command,snapshot,result.Accepted ? null : result.Error ?? "unknown");
            if (!result.Accepted && command.Type is "activateAbility" or "playCard" && s.Revision == snapshot.Revision)
            {
                if (command.Type == "playCard") plays--;
                rejected++;
                continue;
            }
            if (result.Accepted && actor == seat) observe?.Invoke(command,snapshot);
            if (result.Accepted && command.Type == "activateAbility") abilities++;
            if (!result.Accepted) throw new InvalidOperationException($"{index}/{rival}/{seat}/{seed} {command.Type} {command.Ability} {context} {last[actor]} {result.Error}");
        }
        Assert.True(checkedHidden);
        var value = s.Winner is 0 or 1 ? (s.Winner == seat ? 1 : -1) : 0;
        return new(value, commands, plays, attacks, responses, rejected, abilities);
    }

    private void Train(L12OperationsPolicySnapshot policy, Selection[] picks, Dictionary<string, Counts> stats,
        Dictionary<string, Observations> observations)
    {
        var models = picks.Select(p => Fit(p, stats[p.Deck.MasterId], observations[p.Deck.MasterId],
            policy.DisasterCardIds.Take(policy.DisasterCardIds.Count - 1).ToArray())).ToArray();
        var timings = new List<double>();
        var seen = new HashSet<string>();
        Weights[] candidates = [Baseline, new(60, 8, 15), new(45, 3, -15)];
        var all = new List<Outcome>();
        for (int i = 0; i < picks.Length; i++)
        {
            int Score(Weights w, int start, int rounds)
            {
                int sum = 0;
                for (int j = 0; j < rounds; j++)
                    for (int seat = 0; seat < 2; seat++)
                    {
                        var result = Spar(policy, picks, models, i, (i + 1 + j % 5) % picks.Length, seat, start + j, w, timings, seen);
                        all.Add(result);
                        sum += result.Value;
                    }
                return sum;
            }
            Weights[] grid = picks[i].Deck.MasterId switch
            {
                "S02-01M1" => [.. candidates, new(50,5,0,4), new(50,5,0,6), new(50,5,0,8),
                    new(45,8,60,5,2000), new(60,8,-60,7,2000), new(40,10,70,8,2000)],
                "S01-01M2" or "S01-02M3" => [.. candidates, new(45,9,60,2,2000),
                    new(60,10,-60,2,2000), new(35,4,60,2,4000)],
                _ => candidates
            };
            var w = grid.MaxBy(candidate =>
            {
                int score=Score(candidate,12300+i*100,10);
                output.WriteLine($"grid {picks[i].Deck.MasterId} {candidate} {score}");
                return score;
            })!;
            int before = Score(Baseline, 51200 + i * 100, 15);
            int after = Score(w, 51200 + i * 100, 15);
            // Report once on disjoint seeds after locking the fallback. Never use this to choose weights.
            int oldFinal=Score(Baseline,81100+i*100,15);
            int newFinal=Score(after>=before?w:Baseline,81100+i*100,15);
            output.WriteLine($"final {picks[i].Deck.MasterId} {oldFinal} -> {newFinal}");
            output.WriteLine($"baseline={before} candidate={after} {picks[i].Deck.MasterId}");
            output.WriteLine("PROFILE " + JsonSerializer.Serialize(new
            {
                policy.VersionId,
                Batch = i / 2 + 1,
                Selection = picks[i],
                Model = models[i],
                Candidate = w,
                Baseline,
                HoldoutGames = 30,
                Before = before,
                After = after, oldFinal, newFinal
            }, Json));
        }
        timings.Sort();
        output.WriteLine($"runs={all.Count} commands={all.Sum(r => r.Commands)} plays={all.Sum(r => r.Plays)} attacks={all.Sum(r => r.Attacks)} responses={all.Sum(r => r.Responses)} abilities={all.Sum(r => r.Abilities)} rejected={all.Sum(r => r.Rejected)} p95_ms={timings[timings.Count * 95 / 100]:F4} active={string.Join(',', seen)}");
        Assert.Equal(1320, all.Count);
        Assert.True(all.Sum(r => r.Attacks) > 0 && all.Sum(r => r.Plays) > 0);
        Assert.True(seen.SetEquals(policy.DisasterCardIds), "Not all season disasters reached active play");
    }
}
