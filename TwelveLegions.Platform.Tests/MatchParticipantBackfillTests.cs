using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class MatchParticipantBackfillTests
{
    [Fact]
    public async Task ReopenRepairsEitherMissingSeatWithoutReplacingExactSnapshots()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                                started_utc,account_0,account_1)
            VALUES ('m2','r',2,'l2','r2','a2','b2','2026-10-17T00:00:00Z','p2','q2'),
                   ('m1','r',1,'l1','r1','a1','b1','2026-10-17T00:00:00Z','p1','q1');
            """);

        async Task Reopen()
        {
            await using var recorder = new MatchRecorder(f.Database, () => f.Now);
            await recorder.InitializeAsync();
        }

        await Reopen();
        Assert.Equal(4, await f.Scalar("SELECT COUNT(*) FROM match_participants WHERE deck_snapshot_coverage='legacy-unavailable'"));
        await f.Execute("""
            DELETE FROM match_participants WHERE (match_id='m1' AND player_index=0) OR (match_id='m2' AND player_index=1);
            UPDATE match_participants SET account_id='original',master_id='M',deck_snapshot_coverage='exact';
            """);
        await Reopen();
        await Reopen();
        Assert.Equal(4, await f.Scalar("SELECT COUNT(*) FROM match_participants"));
        Assert.Equal(2, await f.Scalar("""
            SELECT COUNT(*) FROM match_participants
            WHERE account_id='original' AND master_id='M' AND deck_snapshot_coverage='exact'
            """));
        Assert.Equal(2, await f.Scalar("""
            SELECT COUNT(*) FROM match_participants WHERE deck_snapshot_coverage='legacy-unavailable'
            AND master_id IS NULL AND (
                (match_id='m1' AND player_index=0 AND account_id='p1' AND display_name='l1' AND deck_name='a1')
             OR (match_id='m2' AND player_index=1 AND account_id='q2' AND display_name='r2' AND deck_name='b2'))
            """));
    }
}
