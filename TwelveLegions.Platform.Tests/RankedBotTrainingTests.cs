using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

// Offline harness. The normal suite only uses catalog fixtures. A supervised local run
// can supply anonymized counts + a frozen season, never production credentials.
public sealed partial class RankedBotTrainingTests(ITestOutputHelper output)
{
    private static readonly string[] Masters = ["S01-04M1","S02-01M1","ST03-M1","S01-01M2","S01-04M2","S01-02M3"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory,"TwelveLegions","Data"));
    private sealed record Draft(string SeasonId, long Revision, string Status, DateTimeOffset StartsAt,
        DateTimeOffset EndsAt, string[] Disasters, L12CardRestrictionConfig[] Restrictions);
    private sealed record Entry(string Section, string CardId, int Quantity);
    private sealed record Row(int Samples, Entry[] Cards);
    private sealed record Report(string MasterId, string Mode, string EffectVersion, DateOnly From, DateOnly To,
        int Total, Row[] Rows);
    private sealed record Counts(Dictionary<string,int> Seen, Dictionary<string,int> Keep,
        Dictionary<string,int> First, Dictionary<string,int> Play, Dictionary<string,int> Pair,
        Dictionary<string,int> Attack, Dictionary<string,int> Response, Dictionary<string,int> Defend);
    private sealed record Selection(L12PresetDeckDefinition Deck, int SourceSamples, int Total,
        string[] Removed, string[] Added);

    private static L12OperationsPolicySnapshot Policy(Draft d)
    {
        Assert.Equal("draft", d.Status);
        Assert.NotNull(d.Restrictions);
        Assert.True(d.Revision > 0 && d.EndsAt > d.StartsAt && !string.IsNullOrWhiteSpace(d.SeasonId));
        Assert.Equal(d.Disasters.Length, d.Disasters.Distinct().Count());
        Assert.All(d.Disasters, id => Assert.Equal("destruction", Catalog.Cards[id].CardType));
        Assert.All(d.Restrictions, r => Assert.True(Catalog.Cards.ContainsKey(r.CardId) && r.MaxCopies >= 0));
        var policy = L12OperationsPolicyDefaults.FromCatalog(Catalog) with
        {
            Season = new(d.SeasonId, d.SeasonId, "active", d.StartsAt, d.EndsAt),
            Version = d.Revision, VersionId = $"offline-{d.SeasonId}-{d.Revision}",
            DisasterCardIds = d.Disasters, CardRestrictions = d.Restrictions
        };
        Assert.True(policy.IsSeasonDisasterModeAvailable(d.StartsAt));
        return policy.ForRankedMatch(d.StartsAt);
    }

    private static Selection Pick(string master, Report report, Counts stats, L12OperationsPolicySnapshot policy)
    {
        Assert.Equal(master, report.MasterId);
        Assert.Equal("ranked", report.Mode);
        Assert.Equal("all", report.EffectVersion);
        Assert.Equal(report.From.AddDays(29), report.To);
        Assert.NotEmpty(report.Rows);
        Assert.True(report.Total >= report.Rows.Sum(r => r.Samples));
        int Cap(string id) => Math.Min(Catalog.Cards[id].DeckLimit,
            L12CardRestrictionConfig.Resolve(policy.CardRestrictions, id, master)?.MaxCopies ?? int.MaxValue);
        static List<string> Zone(Row row, string zone) => row.Cards.Where(c => c.Section == zone)
            .SelectMany(c => Enumerable.Repeat(c.CardId,c.Quantity)).Order(StringComparer.Ordinal).ToList();
        foreach (var row in report.Rows)
        {
            Assert.True(row.Samples > 0);
            Assert.All(row.Cards, c => Assert.True(c.Quantity is > 0 and <= 50 &&
                c.Section is "main" or "morale" or "special" && Catalog.Cards.ContainsKey(c.CardId)));
        }
        // Preserve an unmodified popular list when possible. Otherwise replace only excess
        // copies, favoring same-role cards with observed play and a similar cost.
        var ranked = report.Rows.OrderByDescending(r => r.Samples)
            .ThenByDescending(r => Zone(r,"main").Sum(id => stats.Play.GetValueOrDefault(id)))
            .ThenBy(r => string.Join('|', Zone(r,"main")),StringComparer.Ordinal).ToArray();
        foreach (bool adapt in new[] { false, true })
        foreach (var row in ranked)
        {
            var main = Zone(row,"main");
            var deck = new L12PresetDeckDefinition { MasterId = master, Name = "offline-" + master,
                CardIds = main, MoraleIds = Zone(row,"morale"), SpecialIds = Zone(row,"special") };
            if (!L12DeckValidator.TryValidatePreset(Catalog,deck,out _)) continue;
            var removed = main.GroupBy(id => id).SelectMany(g => g.Skip(Cap(g.Key))).ToArray();
            if (adapt != (removed.Length > 0)) continue;
            var added = new List<string>();
            foreach (string id in removed) main.Remove(id);
            foreach (string id in removed)
            {
                var old = Catalog.Cards[id];
                var replacement = ranked.SelectMany(r => Zone(r,"main")).Distinct()
                    .Where(c => main.Count(m => m == c) < Cap(c) && stats.Play.GetValueOrDefault(c) > 0)
                    .OrderByDescending(c => Catalog.Cards[c].CardType == old.CardType &&
                        Catalog.Cards[c].IsCounterTactic == old.IsCounterTactic)
                    .ThenBy(c => Math.Abs((Catalog.Cards[c].Cost ?? 0) - (old.Cost ?? 0)))
                    .ThenByDescending(c => stats.Play[c])
                    .ThenBy(c => c,StringComparer.Ordinal).FirstOrDefault();
                if (replacement is null) break;
                main.Add(replacement);
                added.Add(replacement);
            }
            if (removed.Length != added.Count || !L12DeckValidator.TryValidatePreset(Catalog, deck, out _, policy.CardRestrictions)) continue;
            main.Sort(StringComparer.Ordinal);
            return new(deck,row.Samples,report.Total,removed,added.ToArray());
        }
        throw new InvalidDataException("No legal ranked candidate for " + master);
    }

    [Fact]
    public void ValidateAndTrain()
    {
        var source = Environment.GetEnvironmentVariable("L12_OFFLINE_RANKED_INPUT");
        if (string.IsNullOrEmpty(source))
        {
            RunCatalogFixture();
            return;
        }
        T Read<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(source,file)),Json)
            ?? throw new InvalidDataException(file);
        var draft = Read<Draft>("draft.json");
        var policy = Policy(draft);
        var stats = Read<Dictionary<string,Counts>>("profile.json");
        var reports = Masters.Select(id => Read<Report>($"all-{id}.json")).ToArray();
        Assert.Single(reports.Select(r => r.From).Distinct());
        var picks = Masters.Select((id,i) => Pick(id,reports[i],stats[id],policy)).ToArray();
        foreach (var pick in picks)
            output.WriteLine($"{pick.Deck.MasterId} samples={pick.SourceSamples}/{pick.Total} edits={pick.Added.Length}");
        Train(policy,picks,stats,Read<Dictionary<string,Observations>>("season-stats.json"));
    }

    private static void RunCatalogFixture()
    {
        var defaults = L12OperationsPolicyDefaults.FromCatalog(Catalog);
        var date = DateTimeOffset.Parse("2027-02-01T00:00:00Z");
        var d = new Draft("sandbox",1,"draft",date,date.AddDays(10),defaults.DisasterCardIds.ToArray(),[]);
        var policy = Policy(d);
        var deck = Catalog.PresetDecks.First(x => Masters.Contains(x.MasterId) &&
            L12DeckValidator.TryValidatePreset(Catalog,x,out _));
        Entry[] Cards(string section, List<string> ids) => ids.GroupBy(x => x)
            .Select(g => new Entry(section,g.Key,g.Count())).ToArray();
        var row = new Row(12,[..Cards("main",deck.CardIds),..Cards("morale",deck.MoraleIds),..Cards("special",deck.SpecialIds)]);
        var day = new DateOnly(2027,1,1);
        var report = new Report(deck.MasterId,"ranked","all",day,day.AddDays(29),12,[row]);
        var empty = new Counts([],[],[],[],[],[],[],[]);
        var obs = new Observations([],[],[],[],[]);
        var selection = Pick(deck.MasterId,report,empty,policy);
        Assert.Empty(selection.Removed);
        var model = Fit(selection, empty, obs, policy.DisasterCardIds.SkipLast(1).ToArray());
        var visible = new HashSet<string>();
        var profile = Spar(policy,[selection,selection],[model,model],0,1,0,12300,Baseline,[],visible);
        Assert.True(profile.Commands > 0);
        Assert.NotEmpty(visible);
        Assert.Throws<InvalidDataException>(() => Pick(deck.MasterId,report,empty,
            Policy(d with { Restrictions = [new(deck.MasterId,0)] })));
        Assert.Throws<InvalidDataException>(() => Pick(deck.MasterId,report with { Rows = [row with { Cards = [] }] },empty,policy));
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => Pick("wrong",report,empty,policy));
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => Policy(d with { Disasters = d.Disasters[..6] }));
    }
}
