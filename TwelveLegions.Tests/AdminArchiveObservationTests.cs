using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class AdminArchiveObservationTests
{
    [Fact]
    public async Task FilterBeforePagingAndProjectVerifiedRoundWithoutDisclosingLiveDecks()
    {
        var path = Path.Combine(Path.GetTempPath(), "f05", Guid.NewGuid().ToString("N"), "matches.db");
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
        var own = catalog.DeckAt(0);
        var other = catalog.PresetDecks.First(x => x.MasterId != own.MasterId && own.CardIds.Except(x.CardIds).Any());
        var card = own.CardIds.Except(other.CardIds).First();
        await using var recorder = new MatchRecorder(path);
        await recorder.InitializeAsync();
        foreach (var id in new[] { "old", "done", "live" })
        {
            var game = new L12GameEngine(catalog, id, "F05QA", 73, ["甲", "乙"], [own, other], skipPreparation: true);
            await recorder.StartAsync(game, "ranked", "a", "b", [own, other]);
            if (id == "live") continue;
            game.ConcludeByAuthority(0, "测试结束");
            await recorder.AppendAuthorityAsync(game, 1, "测试结束");
            await recorder.CompleteAsync(game);
        }

        var filter = new L12AdminMatchQuery(MasterId: own.MasterId, OpponentMasterId: other.MasterId, CardId: card, Limit: 1);
        var first = await recorder.ListAdminMatchesAsync(filter);
        Assert.Equal(2, first.Total);
        Assert.NotNull(first.NextCursor);
        var last = await recorder.ListAdminMatchesAsync(filter with { Cursor = first.NextCursor });
        Assert.NotEqual(Assert.Single(first.Items).MatchId, Assert.Single(last.Items).MatchId);
        Assert.Empty((await recorder.ListAdminMatchesAsync(filter with { OpponentMasterId = own.MasterId })).Items);
        Assert.Empty((await recorder.ListAdminMatchesAsync(filter with { MasterId = other.MasterId, OpponentMasterId = own.MasterId })).Items);
        Assert.Empty((await recorder.ListAdminMatchesForAccountAsync("b", filter)).Items);
        await Assert.ThrowsAsync<ArgumentException>(() => recorder.ListAdminMatchesAsync(filter with { FactKind = "invalid" }));
        await Assert.ThrowsAsync<ArgumentException>(() => recorder.ListAdminMatchesAsync(filter with { CardId = null, FactKind = "play" }));

        await using var connection = new SqliteConnection($"Data Source={path}");
        await connection.OpenAsync();
        var now = DateTimeOffset.UtcNow;
        var payload = new L12RankedSettlementEnvelope(1, "done", "a", "b", own.MasterId, other.MasterId, 0,
            now.AddMinutes(-15), now, 17, "surrender", "", "", 9);
        var json = JsonSerializer.Serialize(payload);
        using var cmd = connection.CreateCommand();
        cmd.Parameters.AddWithValue("$json", json);
        cmd.Parameters.AddWithValue("$hash", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant());
        cmd.Parameters.AddWithValue("$card", card);
        cmd.Parameters.AddWithValue("$end", now.ToString("O"));
        cmd.CommandText = """
            UPDATE matches SET season_id='s1',ended_utc=$end WHERE match_id='done';
            INSERT INTO ranked_settlement_outbox(match_id,payload_json,payload_hash,status,created_utc)
              VALUES('done',$json,$hash,'applied',$end);
            DELETE FROM match_card_fact_compactions;
            DELETE FROM match_card_fact_summaries;
            INSERT INTO match_card_facts(match_id,fact_key,command_sequence,revision,round,turn,phase,occurred_utc,kind,player_index,card_id,coverage)
            VALUES('done','a',2,2,1,1,'main',$end,'play',0,$card,'exact'),
                  ('old','b',2,2,1,1,'main',$end,'play',0,$card,'partial'),
                  ('live','c',2,2,1,1,'main',$end,'play',0,$card,'exact');
            """;
        await cmd.ExecuteNonQueryAsync();
        var play = filter with { FactKind = "play" };
        var verified = Assert.Single((await recorder.ListAdminMatchesAsync(play)).Items);
        Assert.Equal("done", verified.MatchId);
        Assert.Equal(9, verified.FinalRound);
        Assert.Equal("surrender", verified.OutcomeReason);
        cmd.CommandText = "UPDATE ranked_settlement_outbox SET payload_hash='bad' WHERE match_id='done';";
        await cmd.ExecuteNonQueryAsync();
        var unknown = Assert.Single((await recorder.ListAdminMatchesAsync(play)).Items);
        Assert.Null(unknown.FinalRound);
        Assert.Equal("unknown", unknown.OutcomeReason);
    }
}
