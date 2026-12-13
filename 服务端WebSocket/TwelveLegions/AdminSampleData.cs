using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

// Only instantiated for the isolated test profile. No path, account, deck or match
// identifiers come from the operator or from the live database.
internal sealed class AdminSampleData : IAsyncDisposable
{
    internal const string Season = "sample-60";
    internal static string Player(int index) => $"sample-player-{index + 1:00}";
    internal static string Name(int index) => index == 59 ? "验收玩家60用于长名称窄屏展示" : $"验收玩家{index + 1:00}";
    internal static string Match(int day, int slot) => $"sample-{day:00}-{slot}";
    internal static string Room(int day, int slot) => $"FX{day:00}{slot:00}";
    internal readonly string Revision = Guid.NewGuid().ToString("N");
    internal readonly DateOnly Until;
    internal readonly string DirectoryPath;
    internal readonly MatchRecorder Matches;
    internal readonly L12PlatformStore Platform;
    internal readonly string Card;
    private DateTimeOffset _clock;
    private AdminSampleData(L12Catalog catalog, DateOnly until, string root)
    {
        DirectoryPath = root;
        Until = until;
        Card = catalog.DeckAt(0).CardIds.First(id => catalog.PresetDecks.Skip(1).Take(5)
            .All(deck => !deck.CardIds.Contains(id)));
        Matches = new MatchRecorder(Path.Combine(root, "matches.db"), () => _clock);
        Matches.AttachCatalog(catalog);
        Platform = L12PlatformStore.CreateSamplePlatform(root, catalog, until);
    }

    internal static async Task<AdminSampleData> CreateAsync(L12Catalog catalog, DateOnly until)
    {
        var root = Directory.CreateTempSubdirectory("l12-fx-").FullName;
        try
        {
            var data = new AdminSampleData(catalog, until, root);
            await data.Matches.InitializeAsync();
            for (var day = 0; day < 8; day++) await data.RecordReplayAsync(catalog, day);
            await data.Matches.AddSampleSummariesAsync(catalog, until, data.Card);
            return data;
        }
        catch
        {
            RemoveTemporaryStore(root);
            throw;
        }
    }

    internal static DateTimeOffset Start(DateOnly until, int day, int slot)
        => new(until.AddDays(-day).ToDateTime(new TimeOnly(4 + slot * 3, 0)), TimeSpan.Zero);

    private async Task RecordReplayAsync(L12Catalog catalog, int day)
    {
        _clock = Start(Until, day, 4);
        var a = day * 2;
        var b = a + 1;
        var decks = new[] { catalog.DeckAt(day % 6), catalog.DeckAt((day + 1) % 6) };
        var game = new L12GameEngine(catalog, Match(day, 4), Room(day, 4), 4071 + day,
            [Name(a), Name(b)], decks, stateFormatVersion: 2, utcNow: () => _clock);
        await Matches.StartAsync(game, "tournament", Player(a), Player(b), decks);
        var sequence = 0;
        while (game.State.Phase is L12Phase.Initiative or L12Phase.DisasterPreparation)
        {
            if (++sequence > 16) throw new InvalidDataException("验收录像准备阶段未结束");
            _clock = _clock.AddSeconds(10);
            var p = game.State.PendingPrompts[0];
            var command = new L12Command("resolvePrompt", PromptId: p.PromptId,
                CardInstanceIds: p.Kind == "initiative" ? ["first"] : p.MinChoose == 0 ? [] : [p.ValidChoices[0]]);
            var result = game.Handle(p.PlayerIndex, command);
            if (!result.Accepted) throw new InvalidDataException("验收录像命令未通过");
            await Matches.AppendAsync(game, sequence, p.PlayerIndex, JsonSerializer.Serialize(command), result);
        }
        _clock = _clock.AddMinutes(1);
        game.ConcludeByAuthority(day % 2, "sample-result");
        await Matches.AppendAuthorityAsync(game, ++sequence, "sample-result");
        if (!await Matches.CompleteAsync(game)) throw new InvalidDataException("验收录像结算失败");
    }

    private static void RemoveTemporaryStore(string root)
    {
        using var pool = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = Path.Combine(root, "matches.db") }.ToString());
        SqliteConnection.ClearPool(pool);
        Directory.Delete(root, recursive: true);
    }

    public async ValueTask DisposeAsync()
    {
        await Matches.DisposeAsync();
        RemoveTemporaryStore(DirectoryPath);
    }
}

public sealed partial class MatchRecorder
{
    // Compact analytics evidence only. Never synthesize game commands, checkpoints,
    // or a final state hash for statistical rows. Eight real journals are separate.
    internal async Task AddSampleSummariesAsync(L12Catalog catalog, DateOnly until, string focus)
    {
        var effect = CurrentAnalyticsEffectVersion;
        await using var connection = await OpenWriteConnectionAsync();
        using (var transaction = connection.BeginTransaction())
        {
            using var sql = connection.CreateCommand();
            sql.Transaction = transaction;
            void Run(string statement, params object?[] values)
            {
                sql.CommandText = statement;
                sql.Parameters.Clear();
                for (var i = 0; i < values.Length; i++) sql.Parameters.AddWithValue($"@p{i}", values[i] ?? DBNull.Value);
                sql.ExecuteNonQuery();
            }
            using var cards = connection.CreateCommand();
            cards.Transaction = transaction;
            cards.CommandText = """
                INSERT INTO match_deck_cards(match_id,player_index,section,card_id,quantity)
                VALUES($id,$seat,$section,$card,$n)
                """;
            foreach (var key in new[] { "$id", "$seat", "$section", "$card", "$n" })
                cards.Parameters.Add(key, key is "$seat" or "$n" ? SqliteType.Integer : SqliteType.Text);
            cards.Prepare();
            var wins = 0;
            var losses = 0;
            for (var day = 0; day < 65; day++)
            {
                if (day % 30 == 0) wins = losses = 0;
                if (day < 60)
                {
                    var startDay = AdminSampleData.Start(until, day, 0);
                    var date = startDay.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                    var utc = startDay.ToString("O");
                    var active = Enumerable.Range(0, 12 + day % 8).Select(i => (day * 7 + i) % 59)
                        .Append(day * 2 % 58).Append((day * 2 + 1) % 58).Distinct().ToArray();
                    foreach (var player in active)
                    {
                        var user = AdminSampleData.Player(player);
                        var path = player % 2 == 0 ? "/decks" : "/rankings";
                        Run("INSERT INTO analytics_daily_accounts(activity_day,account_id,first_seen_utc,last_seen_utc) VALUES(@p0,@p1,@p2,@p2)", date, user, utc);
                        Run("INSERT INTO analytics_page_visitors(activity_day,path,account_id,first_seen_utc) VALUES(@p0,@p1,@p2,@p3)", date, path, user, utc);
                    }
                    foreach (var path in new[] { "/decks", "/rankings" })
                        Run("INSERT INTO analytics_page_views(activity_day,path,views,last_seen_utc) VALUES(@p0,@p1,@p2,@p3)", date, path, active.Length + day % 9, utc);
                    Run("INSERT INTO analytics_online_samples(sample_minute,activity_day,online_count,observed_utc) VALUES(@p0,@p1,@p2,@p3)", utc[..16], date, 4 + day % 6, utc);
                }
                for (var slot = 0; slot < (day < 60 ? 5 : 4); slot++)
                {
                    if (slot == 4 && day < 8) continue;
                    var tournament = slot == 4;
                    var edge = day >= 60;
                    var id = AdminSampleData.Match(day, slot);
                    var start = AdminSampleData.Start(until, day, slot);
                    var end = start.AddMinutes(8 + day % 11);
                    var first = slot < 2 ? (day % 4 == 0 ? 1 - slot : slot) : day % 2;
                    var (left, right, winner) = slot switch
                    {
                        0 => (0, 1, day % 5 == 4 ? 1 : 0),
                        1 => (day % 3 == 0 ? 0 : 1, 0, day % 3 == 1 ? 0 : 1),
                        2 => (day % 15 == 0 ? 5 : 2, 3, day % 15 == 0 ? 0 : day % 2),
                        // Prior month: six extra mirrors. One share crosses the reporting
                        // threshold (24 -> 30); a second clears it in both months (54 -> 60).
                        3 when day is >= 30 and < 60 && day % 5 == 0 => (2, 2, day % 3 == 0 ? 1 : 0),
                        3 => (4, 3, day % 3 == 0 ? 1 : 0),
                        _ => (day % 6, (day + 1) % 6, day % 2)
                    };
                    // Reserve player 60 for the disabled-account case. Production analytics
                    // deliberately excludes every ranked game with a disabled participant.
                    var a = tournament ? day * 2 % 58 : (day * 7 + slot * 2) % 59;
                    var b = (a + 1) % 59;
                    var players = new[] { AdminSampleData.Player(a), AdminSampleData.Player(b) };
                    var decks = new[] { catalog.DeckAt(left), catalog.DeckAt(right) };
                    var season = edge ? "sample-edge" : AdminSampleData.Season;
                    var interrupted = edge && slot == 2;
                    var missing = edge && slot == 3;
                    Run("""
                        INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                            started_utc,ended_utc,winner,mode_id,account_0,account_1,rules_version,season_id,
                            first_player,effect_version,analytics_version,error)
                        VALUES(@p0,@p1,17,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16,@p17)
                        """, id, AdminSampleData.Room(day, slot), AdminSampleData.Name(a), AdminSampleData.Name(b),
                        decks[0].Name, decks[1].Name, start.ToString("O"), end.ToString("O"), winner,
                        tournament ? "tournament" : "ranked", players[0], players[1], "sample-rules-1", season,
                        first, tournament ? null : edge && slot == 0 ? "sample-prior" : effect, tournament ? 0 : 3,
                        missing && day % 2 == 0 ? "sample-incomplete" : null);
                    var seats = new Dictionary<string, int>[] { new(), new() };
                    for (var seat = 0; seat < 2; seat++)
                    {
                        var deck = decks[seat];
                        Run("""
                            INSERT INTO match_participants(match_id,player_index,account_id,display_name,
                                master_id,master_name,deck_name,deck_snapshot_coverage)
                            VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)
                            """, id, seat, players[seat], AdminSampleData.Name(seat == 0 ? a : b), deck.MasterId,
                            catalog.Cards[deck.MasterId].NameZh, deck.Name, missing ? "legacy-unavailable" : "exact");
                        if (missing) continue;
                        cards.Parameters[0].Value = id;
                        cards.Parameters[1].Value = seat;
                        foreach (var (section, list) in DeckSections(deck))
                        foreach (var group in list.GroupBy(card => card))
                        {
                            cards.Parameters[2].Value = section;
                            cards.Parameters[3].Value = group.Key;
                            cards.Parameters[4].Value = group.Count();
                            cards.ExecuteNonQuery();
                            if (section != "main" || tournament) continue;
                            // Each full month gives the focus card 28/35 vs 16/35.
                            var seen = group.Key == focus
                                ? seat == winner ? wins++ % 11 < 7 : losses++ % 26 < 7
                                : (day + slot + seat + seats[seat].Count) % 3 == 0;
                            seats[seat][group.Key] = seen ? 1 : 256;
                        }
                    }
                    if (tournament || missing) continue;
                    Run("""
                        INSERT INTO match_card_fact_compactions(match_id,summary_schema_version,source_fact_count,
                            source_fact_max_id,compacted_utc,hand_summary_json) VALUES(@p0,1,0,0,@p1,@p2)
                        """, id, end.ToString("O"), JsonSerializer.Serialize(new
                        { v = 1, stage = interrupted ? "interrupted" : "complete", seats }));
                    var reason = edge ? slot == 1 ? "operation-timeout" : "surrender"
                        : day % 10 == 0 && slot == 3 ? "surrender" : "normal";
                    var settlement = new L12RankedSettlementEnvelope(2, id, players[0], players[1],
                        decks[0].MasterId, decks[1].MasterId, winner, start, end, 12, reason, "", "",
                        FinalRound: 4 + day % 6, SeasonId: season);
                    ValidateSettlement(settlement);
                    await InsertOrVerifyOutboxAsync(connection, transaction, settlement);
                }
            }
            Run("UPDATE ranked_settlement_outbox SET status='applied' WHERE status='pending' AND match_id LIKE 'sample-%'");
            transaction.Commit();
        }
        using var checkpoint = connection.CreateCommand();
        checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        checkpoint.ExecuteNonQuery();
    }
}
