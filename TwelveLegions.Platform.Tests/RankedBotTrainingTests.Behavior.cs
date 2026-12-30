using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    private sealed class Behavior
    {
        public int Longest, Games, Net, Rejected, Commands, Attacks, Face, Defenses, Blocks, Revivals, Strong;
        public void Record(L12Command command, L12GameSnapshot view)
        {
            if (command.Type == "attack") { Attacks++; if (command.Target?.Type == "master") Face++; }
            if (command.Type == "resolveDefense") { Defenses++; if (command.CardInstanceIds is { Count: > 0 }) Blocks++; }
            if (view.Prompts.FirstOrDefault() is not { } prompt || command.CardInstanceIds is not [var choice]) return;
            dynamic p = prompt;
            if ((string?)p.SourceCardId != "S01-02M3") return;
            if (choice == "mode:strong") Strong++;
            if (((IEnumerable<string>)p.ValidChoices).Contains("mode:none") && choice != "mode:none") Revivals++;
        }
        public double FaceRate => 100d * Face / Math.Max(1, Attacks);
        public double BlockRate => 100d * Blocks / Math.Max(1, Defenses);
        public double Distance(Model m) => Math.Abs(FaceRate - m.FacePercent) + Math.Abs(BlockRate - m.DefensePercent);
        public object Summary(Model m) => new { Games, Longest, Net, Commands, Rejected, Face, Attacks, Blocks, Defenses,
            Revivals, Strong, FaceRate, BlockRate, error = Distance(m) };
    }

    // The prior model and the human aggregates are local inputs. No replay or account information is exported.
    [Fact]
    public void EvaluateBehaviorOnPairedSeats()
    {
        if (Environment.GetEnvironmentVariable("L12_BEHAVIOR_SOURCE") is not { } source) return;
        string dest = Environment.GetEnvironmentVariable("L12_BEHAVIOR_OUTPUT")!;
        Assert.True(Path.IsPathFullyQualified(dest) && !Directory.EnumerateFileSystemEntries(dest).Any());
        var d = JsonSerializer.Deserialize<Draft>(File.ReadAllText(Path.Join(source,"draft.json")),Json)!;
        var policy = Policy(d);
        var pool = Assert.IsType<L12RankedBots>(L12RankedBots.Load(Catalog,source));
        var entries = L12RankedBots.Ids.Take(6).Select(pool.For).ToArray();
        var picks = entries.Select(e => new Selection(e.Deck,0,0,[],[])).ToArray();
        var models = entries.Select(e => e.Model).ToArray();
        var prior = entries.Select(e => e.Weights).ToArray();
        var seen = new HashSet<string>();
        var timing = new List<double>();
        var report = new List<object>();
        int games = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            var master = Masters[i];
            Assert.Equal(master,picks[i].Deck.MasterId);
            Assert.True(L12DeckValidator.TryValidatePreset(Catalog,picks[i].Deck,out _,policy.CardRestrictions));
            var previous = prior[i];
            var m = models[i];
            Behavior Play(Weights w, int start, int pairs)
            {
                var observed = new Behavior();
                for (int j = 0; j < pairs; j++)
                for (int seat = 0; seat < 2; seat++)
                {
                    var outcome = Spar(policy,picks,models,i,(i+1+j%5)%6,seat,start+i*100+j,w,timing,seen,
                        prior,observed.Record);
                    games++;
                    observed.Games++;
                    observed.Longest = Math.Max(observed.Longest, outcome.Commands);
                    observed.Net += outcome.Value;
                    observed.Rejected += outcome.Rejected;
                    observed.Commands += outcome.Commands;
                }
                return observed;
            }
            var grid = new List<Weights> { previous, previous with { Style=1 }, previous with { Style=2 } };
            if (master == "S01-02M3")
                foreach (int plan in new[] { 1,2,3 })
                foreach (int style in new[] { 0,1,2 })
                    grid.Add(previous with { GuardPlan=plan, Style=style });
            var trials = grid.Select(w => (weights:w, measure:Play(w,122000,15))).ToList();
            double Score(Behavior x) => x.Net - x.Distance(m)*0.25;
            var best = trials.MaxBy(t => Score(t.measure)).weights;
            var oldCheck = Play(previous,145000,25);
            var newCheck = Play(best,145000,25);
            bool adopt = newCheck.Net >= oldCheck.Net && Score(newCheck) > Score(oldCheck);
            var locked = adopt ? best : previous;
            var a = Play(previous,179000,50);
            var b = Play(locked,179000,50);
            report.Add(new { master, m.FacePercent, m.DefensePercent,
                trials = trials.Select(t => new { t.weights, results=t.measure.Summary(m) }),
                oldCheck=oldCheck.Summary(m), newCheck=newCheck.Summary(m), locked,
                before=a.Summary(m), after=b.Summary(m) });
            File.WriteAllText(Path.Join(dest,master+".json"),JsonSerializer.Serialize(new {
                policy.VersionId, selection = new { deck = picks[i].Deck }, model=m,
                candidate=locked, baseline=previous, before=oldCheck.Net, after=adopt ? newCheck.Net : oldCheck.Net
            },Json));
            output.WriteLine($"{master} {a.Net}->{b.Net} distance {a.Distance(m):F1}->{b.Distance(m):F1}");
        }
        Assert.Equal(2610,games);
        Assert.True(seen.SetEquals(policy.DisasterCardIds));
        File.Copy(Path.Join(source,"season.json"),Path.Join(dest,"season.json"));
        Assert.NotNull(L12RankedBots.Load(Catalog,dest));
        File.WriteAllText(Path.Join(dest,"metrics.json"),JsonSerializer.Serialize(new { games,report },Json));
    }
}
