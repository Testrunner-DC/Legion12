using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class HistorySeatIndexTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReopeningOldDatabaseKeepsBothSummaryOrdersAndNeverExposesLegacyDecks()
    {
        var path = Path.Combine(Path.GetTempPath(), $"history-order-{Guid.NewGuid():N}.db");
        await using var recorder = new MatchRecorder(path, () => Now);
        await recorder.InitializeAsync();
        await using (var connection = await recorder.OpenWriteConnectionAsync())
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                DROP INDEX ix_matches_account_player_0;
                DROP INDEX ix_matches_account_player_1;
                WITH fixture(id,start,seat,a0,a1) AS (VALUES
                    ('z','00:00',0,'owner','other'),
                    ('a','00:00',1,'other','owner'),
                    ('00','00:30',0,'owner','omit'),
                    ('old0','00:35',0,NULL,'other'),
                    ('old1','00:40',1,'other',NULL),
                    ('clone','00:45',0,'unrelated','other'))
                INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                    started_utc,ended_utc,mode_id,account_0,account_1,winner)
                SELECT id,'room',1,CASE seat WHEN 0 THEN 'legacy' ELSE 'other' END,
                    CASE seat WHEN 1 THEN 'legacy' ELSE 'other' END,'d0','d1',
                    '2026-12-01T'||start||':00Z','2026-12-01T01:00:00Z','ranked',a0,a1,seat FROM fixture;

                WITH seats(i) AS (VALUES(0),(1))
                INSERT INTO match_participants(match_id,player_index,account_id,display_name,master_id,master_name,deck_name)
                SELECT match_id,i,CASE i WHEN 0 THEN account_0 ELSE account_1 END,'name','master',
                    'name-'||match_id,CASE WHEN match_id LIKE 'old%' THEN 'private' ELSE 'mine' END
                FROM matches CROSS JOIN seats;
                """;
            await command.ExecuteNonQueryAsync();
        }

        static async Task Check(MatchRecorder subject)
        {
            var own = await subject.PlayerStatisticsAsync("owner", "legacy");
            Assert.Equal(5, own.Overall.Wins);
            Assert.Equal(5, own.Overall.Games);
            Assert.Equal("name-a", Assert.Single(own.Masters).MasterName);
            var deck = Assert.Single(own.Decks!);
            Assert.Equal("mine", deck.Name);
            Assert.Equal(3, deck.Overall.Games);
            var filtered = await subject.PlayerStatisticsAsync("owner", "legacy", ["a"], ["omit"]);
            Assert.Equal(3, filtered.Overall.Games);
            Assert.Equal("name-z", Assert.Single(filtered.Masters).MasterName);

            var season = new L12SeasonConfig("S01", "S01", "active", Now.AddDays(-30), Now.AddDays(10));
            var target = new L12FriendHistoryQuery("owner", "legacy", new L12StatisticsScope([], [], season));
            var friend = await subject.ReadFriendHistoryAsync(target, "7d", CancellationToken.None);
            Assert.Equal(3, friend.Statistics.Overall.Games);
            Assert.Null(friend.Statistics.Decks);
            Assert.Equal("name-a", Assert.Single(friend.Statistics.Masters).MasterName);
            Assert.Equal(new[] { "name-z", "name-a", "name-00" }, friend.RecentMatches.Select(m => m.MasterName));
        }

        await Check(recorder);
        await using var reopened = new MatchRecorder(path, () => Now);
        await reopened.InitializeAsync();
        await reopened.InitializeAsync();
        await Check(reopened);
    }

    [Fact]
    public async Task PlayerQuerySearchesBothSeatsForAccountAndLegacyName()
    {
        var path = Path.Combine(Path.GetTempPath(), $"history-plan-{Guid.NewGuid():N}.db");
        await using var recorder = new MatchRecorder(path, () => Now);
        await recorder.InitializeAsync();
        await using var connection = await recorder.OpenWriteConnectionAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + MatchRecorder.PlayerStatisticsSelect
            + MatchRecorder.StatisticsSummaryOrder;
        command.Parameters.AddWithValue("$account", "owner");
        command.Parameters.AddWithValue("$player", "legacy");
        var details = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) details.Add(reader.GetString(3));
        foreach (var seat in new[] { 0, 1 })
        {
            var accesses = details.Where(d =>
                d.Contains($"ix_matches_account_player_{seat}", StringComparison.Ordinal)).ToArray();
            Assert.Contains(accesses, d => d.Contains($"account_{seat}=?", StringComparison.Ordinal));
            Assert.Contains(accesses, d => d.Contains($"player_{seat}=?", StringComparison.Ordinal));
        }
    }
}
