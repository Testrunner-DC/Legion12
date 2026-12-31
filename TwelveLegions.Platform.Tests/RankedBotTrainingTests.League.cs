using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    private sealed record LeagueGame(int Master, int Opponent, int Seat, int Seed, Weights Policy, Weights Rival);
    private sealed record Window(long Revision, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt);
    private sealed record Experiment(string Input, string Season, LeagueGame[] Trials, int Workers, bool Sample = false);
    private sealed class Attempts(bool sample=false)
    {
        public List<double[]>? Positions { get; } = sample ? [] : null;
        public Dictionary<string,int>? Skips { get; } = sample ? [] : null;
        public Dictionary<string,int>? Actions { get; } = sample ? [] : null;
        private int lastTransform=-1;
        private void Count(string key)
        {
            if (Actions!=null) Actions[key]=Actions.GetValueOrDefault(key)+1;
        }
        public List<double> Decisions { get; } = [];
        public void Before(L12Command cmd,L12GameSnapshot snapshot,double elapsed)
        {
            Decisions.Add(elapsed);
            if (Skips != null && snapshot.Prompts.FirstOrDefault() is { } prompt &&
                cmd.CardInstanceIds is { Count: 0 })
            {
                dynamic p = prompt;
                if ((int)p.MinChoose == 0 && ((IEnumerable<string>)p.ValidChoices).Any())
                {
                    string key = $"{p.SourceCardId}/{p.Kind}";
                    Skips[key] = Skips.GetValueOrDefault(key) + 1;
                }
            }
            if (Positions is null || cmd.Type!="endTurn") return;
            var row=new double[Position.Width];
            Position.From(snapshot).Encode(row);
            Positions.Add(row);
        }
        public int Commands { get; private set; }
        public Dictionary<string,int> Errors { get; } = [];
        public void Note(L12Command command, L12GameSnapshot view, string? error)
        {
            Commands++;
            if (Actions!=null)
            {
                if (error!=null && command.Ability=="kusanagiStrong")
                {
                    var units=((object?[][])((dynamic)view.Players[view.You]).field)
                        .SelectMany(r=>r).OfType<L12CardInstance>().Where(c=>c.CardType=="legion");
                    foreach (var c in units) Count(c.Hidden ? "covered" : "visible/"+c.Faction);
                }
                if (error==null && command.Ability=="wukongTransform")
                {
                    Count("transform");
                    if (lastTransform==view.TurnSerial) Count("repeat");
                    lastTransform=view.TurnSerial;
                }
                if (error==null && command.Ability=="shennongReset") Count("reset");
                if (error==null && command.Type=="attack" &&
                    ((object?[][])((dynamic)view.Players[view.You]).field).SelectMany(r=>r).OfType<L12CardInstance>()
                    .Any(c=>c.IsMasterLegion && c.InstanceId==command.CardInstanceId))
                    Count("strike/"+command.Target?.Type);
            }
            if (error == null) return;
            var hand = (L12CardInstance[])((dynamic)view.Players[view.You]).hand;
            string label = command.Ability ?? hand.FirstOrDefault(c => c.InstanceId == command.CardInstanceId)?.CardId ?? command.Type;
            string key = label + "/" + error;
            Errors[key] = Errors.GetValueOrDefault(key) + 1;
        }
    }

    // Opt-in only. All games use the frozen six-deck input and the normal seat projection.
    [Fact]
    public void OfflinePairedLeague()
    {
        if (Environment.GetEnvironmentVariable("L12_BOT_LEAGUE") is not { Length: > 0 } path) return;
        foreach (string file in path.Split(Path.PathSeparator,StringSplitOptions.RemoveEmptyEntries))
            RunExperiment(file);
    }

    private void RunExperiment(string path)
    {
        Assert.True(Path.IsPathFullyQualified(path));
        var job = JsonSerializer.Deserialize<Experiment>(File.ReadAllText(path),Json)!;
        Assert.InRange(job.Workers,1,32);
        var pool = L12RankedBots.Load(Catalog,job.Input)!;
        var items = L12RankedBots.Ids.Take(6).Select(pool.For).ToArray();
        var policy = Policy(JsonSerializer.Deserialize<Draft>(File.ReadAllText(job.Season),Json)!);
        // The legacy season has no wall-clock window. Its offline draft supplies a synthetic clock only.
        var manifest = JsonSerializer.Deserialize<Window>(File.ReadAllText(Path.Combine(job.Input,"season.json")),Json)!;
        Assert.Equal(manifest.Revision,policy.Version);
        Assert.True(pool.Matches(manifest.StartsAt == default && manifest.EndsAt == default
            ? policy with { Season = policy.Season with { StartsAt = null, EndsAt = null } } : policy));
        var models = items.Select(e => e.Model).ToArray();
        var picks = items.Select(e => new Selection(e.Deck,0,0,[],[])).ToArray();
        var answers = new object[job.Trials.Length];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        int completed = 0;
        Parallel.For(0, answers.Length, new ParallelOptions { MaxDegreeOfParallelism=job.Workers }, i =>
        {
            var t = job.Trials[i];
            Assert.InRange(t.Seat,0,1);
            var timings = new List<double>();
            var seen = new HashSet<string>();
            var stats = new Attempts(job.Sample);
            var result = Spar(policy,picks,models,t.Master,t.Opponent,t.Seat,t.Seed,t.Policy,
                timings,seen,Enumerable.Repeat(t.Rival,6).ToArray(),attempts:stats);
            timings.Sort();
            var micros = stats.Decisions.Select(ms=>(int)Math.Ceiling(ms*1000))
                .GroupBy(t=>t).ToDictionary(g=>g.Key,g=>g.Count());
            answers[i] = new { result.Value, result.Commands, result.Rejected, own=stats.Commands, stats.Errors, stats.Positions, stats.Skips, stats.Actions, micros,
                disasters=seen.Order().ToArray(), p95=timings[timings.Count*95/100] };
            int n = Interlocked.Increment(ref completed);
            if (n%500==0) lock (answers) File.AppendAllText(path+".progress",$"{n} {watch.Elapsed.TotalSeconds:F1}\n");
        });
        File.WriteAllText(path+".result",JsonSerializer.Serialize(answers,Json));
    }
}
