using System.Text.Json;
using Microsoft.Data.Sqlite;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Server;

internal sealed class L12RankedBots
{
    internal static readonly string[] Ids = Enumerable.Range(1, 20).Select(n => $"ranked-bot-{n:D2}").ToArray();
    internal static bool IsBot(string? id) => id is { Length: 13 } && id.StartsWith("ranked-bot-", StringComparison.Ordinal)
        && Array.IndexOf(Ids, id) >= 0;
    internal static bool ContainsBot(string? first, string? second) => IsBot(first) || IsBot(second);
    internal static string Name(string id) => $"排位陪练{Array.IndexOf(Ids, id) + 1:D2}";
    internal static int WaitSeconds(int tier, Random random)
    {
        int low = 300 + 35 * Math.Clamp(tier, 0, 4);
        return random.Next(low, low + 61);
    }

    internal sealed record Entry(L12PresetDeckDefinition Deck, Model Model, Weights Weights);
    private sealed record Selection(L12PresetDeckDefinition Deck);
    private sealed record CandidateFile(string VersionId, Selection Selection, Model Model, Weights Candidate,
        Weights Baseline, int Before, int After);
    private sealed record SeasonFile(string SeasonId, long Revision, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt,
        string[] Disasters, L12CardRestrictionConfig[] Restrictions);
    // All packages are loaded once. Only the live, effective ranked policy can select one.
    private readonly List<L12RankedBots> _alternatives = [];
    internal L12RankedBots? Resolve(L12OperationsPolicySnapshot policy) =>
        Matches(policy) ? this : _alternatives.FirstOrDefault(pool => pool.Matches(policy));

    internal L12RankedBots? ForAdmission(L12OperationsPolicySnapshot policy, DateTimeOffset now) =>
        policy.IsSeasonDisasterModeAvailable(now) ? Resolve(policy.ForRankedMatch(now)) : null;

    private readonly Entry[] _entries;
    private readonly L12OperationsPolicySnapshot _policy;
    internal L12RankedBots(L12OperationsPolicySnapshot policy, Entry[] entries, params L12RankedBots[] alternatives)
    {
        _policy = policy;
        _entries = entries;
        foreach (var candidate in alternatives)
        {
            if (Resolve(candidate._policy) != null)
                throw new InvalidDataException("排位陪练配置重复");
            _alternatives.Add(candidate);
        }
    }
    internal Entry For(string id) => _entries[Array.IndexOf(Ids, id) % _entries.Length];
    private static IEnumerable<string> Rules(L12OperationsPolicySnapshot policy) =>
        policy.CardRestrictions.Select(r => $"{r.CardId}/{r.MasterId}/{r.MaxCopies}/{string.Join(',', (r.ExcludedMasterIds ?? []).Order(StringComparer.Ordinal))}")
            .Order(StringComparer.Ordinal);
    internal bool Matches(L12OperationsPolicySnapshot policy) =>
        policy.Season.Status == "active" && policy.Season.Id == _policy.Season.Id && policy.Season.StartsAt == _policy.Season.StartsAt
        && policy.Season.EndsAt == _policy.Season.EndsAt
        && policy.DisasterCardIds.SequenceEqual(_policy.DisasterCardIds)
        && Rules(policy).SequenceEqual(Rules(_policy));

    internal static L12RankedBots? Configured(L12Catalog catalog)
    {
        try { return Load(catalog, Environment.GetEnvironmentVariable("L12_RANKED_BOT_DIRECTORY")); }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException
            or NullReferenceException or ArgumentException or KeyNotFoundException or InvalidOperationException)
        {
            L12Log.Error("rankedbot", $"Ranked bots disabled: {ex.GetType().Name}");
            return null;
        }
    }
    internal static L12RankedBots? Load(L12Catalog catalog, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return null;
        if (!Path.IsPathFullyQualified(directory)) throw new InvalidDataException("需要绝对路径");
        var alternatives = new[] { "unlocked", "next" }.Select(name => Path.Combine(directory, name))
            .Where(Directory.Exists).Select(folder => LoadOne(catalog, folder)).ToArray();
        return LoadOne(catalog, directory, alternatives);
    }

    internal static bool ValidValue(double[]? values,bool required) => values is null ? !required :
        values.Length==Position.Width && values.All(v=>double.IsFinite(v) && Math.Abs(v)<=10);

    private static L12RankedBots LoadOne(L12Catalog catalog, string directory, params L12RankedBots[] alternatives)
    {
        static bool Invalid(Weights? w) => w is null || w.TransformAt is < 2 or > 8 ||
            w.Style is < 0 or > 2 || w.GuardPlan is < 0 or > 3 || w.Combat is < 0 or > 4 ||
            w.Economy is < 0 or > 2 || w.Defense is < 0 or > 3 || w.Lookahead is < 0 or > 2 ||
            w.Reserve is < 0 or > 2 || w.GuardTempo is < 0 or > 2 ||
            w.Sequence is < 0 or > 2 || w.Counters is < 0 or > 2 || w.Finish is < 0 or > 2 ||
            w.Depth is < 0 or > 3 || w.Read is < 0 or > 2 || w.Future is < 0 or > 3 || w.Rollout is < 0 or > 5 || w.Battle is < 0 or > 3 || w.Planner is < 0 or > 23 || w.Rhythm is < 0 or > 15;
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        T Read<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(directory, file + ".json")), json)
            ?? throw new InvalidDataException("排位机器人训练文件为空");
        var season = Read<SeasonFile>("season");
        if (season.Revision <= 0 || season.StartsAt.HasValue != season.EndsAt.HasValue || season.StartsAt >= season.EndsAt || string.IsNullOrWhiteSpace(season.SeasonId)
            || season.Restrictions is null || season.Disasters is not { Length: 10 }
            || season.Disasters.Distinct().Count() != 10 || season.Disasters.Any(id => catalog.Cards[id].CardType != "destruction"))
            throw new InvalidDataException("排位陪练赛季无效");
        var policy = L12OperationsPolicyDefaults.FromCatalog(catalog) with
        {
            Season = new(season.SeasonId, season.SeasonId, "active", season.StartsAt, season.EndsAt),
            DisasterCardIds = season.Disasters,
            CardRestrictions = season.Restrictions
        };
        string[] masters = ["S01-04M1", "S02-01M1", "ST03-M1", "S01-01M2", "S01-04M2", "S01-02M3"];
        return new(policy, masters.Select(master =>
        {
            var data = Read<CandidateFile>(master);
            if (data.VersionId != $"offline-{season.SeasonId}-{season.Revision}" || data.Selection.Deck.MasterId != master
                || !L12DeckValidator.TryValidatePreset(catalog, data.Selection.Deck, out _, season.Restrictions)
                || data.Model is not { Keep: not null, Opening: not null, Combo: not null, Ban: not null, Pick: not null, Response: not null }
                || data.Model.Tempo?.Values.Any(v=>v is < 0 or > 100)==true
                || data.Model.CounterRates?.Values.Any(v=>v is < 0 or > 100)==true
                || Invalid(data.Candidate) || Invalid(data.Baseline)
                || data.Model.Follow?.Values.Any(x=>x is < 0 or > 32)==true
                || data.Model.Follow==null && ((data.Candidate.Rhythm | data.Baseline.Rhythm) & 2)!=0
                || data.Model.Rates is { Valid:false }
                || data.Model.Rates==null && (data.Candidate.Battle!=0 || data.Baseline.Battle!=0)
                || !ValidValue(data.Model.PositionValue,data.Candidate.Rollout!=0 || data.Baseline.Rollout!=0))
                throw new InvalidDataException("排位机器人训练版本或构筑无效");
            return new Entry(data.Selection.Deck, data.Model, data.After >= data.Before ? data.Candidate : data.Baseline);
        }).ToArray(), alternatives);
    }
}

public sealed partial class MatchRecorder
{
    internal async Task<List<string>> BotStartsAsync(string human, DateTimeOffset now)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        return await BotStartsAsync(connection, null, human, now);
    }

    private static async Task<List<string>> BotStartsAsync(SqliteConnection connection, SqliteTransaction? transaction,
        string human, DateTimeOffset now)
    {
        var zone = TimeSpan.FromHours(8);
        var start = new DateTimeOffset(now.ToOffset(zone).Date, zone).ToUniversalTime();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT account_0 FROM matches
            WHERE mode_id='ranked' AND account_0 GLOB 'ranked-bot-*' AND account_1=$human
              AND started_utc >= $start AND started_utc < $end LIMIT 10
            """;
        command.Parameters.AddWithValue("$human", human);
        command.Parameters.AddWithValue("$start", start.ToString("O"));
        command.Parameters.AddWithValue("$end", start.AddDays(1).ToString("O"));
        var ids = new List<string>();
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) ids.Add(reader.GetString(0));
        return ids;
    }

    private static async Task GuardBotStartAsync(SqliteConnection connection, SqliteTransaction transaction,
        string? first, string? second, DateTimeOffset now)
    {
        if (first is null || second is null || !L12RankedBots.IsBot(first) || L12RankedBots.IsBot(second))
            throw new InvalidOperationException("排位陪练席位无效");
        var starts = await BotStartsAsync(connection, transaction, second, now);
        if (starts.Count >= 10 || starts.Count(id => id == first) >= 2)
            throw new InvalidOperationException("今日排位陪练次数已达上限");
    }
}

public sealed partial class L12PlatformStore
{
    internal int BotWaitTier(string id)
    {
        lock (_gate) return TierIndex(RequireRankedProfile(id));
    }
}
