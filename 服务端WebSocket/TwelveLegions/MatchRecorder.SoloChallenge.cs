namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // Lifetime progress for a fixed objective version, independent of season and replay retention.
    // A retry of this exact receipt cannot change its outcome or count a second completion.
    internal async Task<int> RecordSoloResultAsync(string match, string account, string goal,
        int version, bool achieved, string step, long sequence)
    {
        await EnterForegroundAppendAsync();
        try
        {
            await using var db = await OpenWriteConnectionAsync();
            using var tx = db.BeginTransaction();
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS solo_results (
                    account_id TEXT NOT NULL, version INTEGER NOT NULL, goal TEXT NOT NULL,
                    match_id TEXT NOT NULL, achieved INTEGER NOT NULL, step TEXT NOT NULL, sequence INTEGER NOT NULL,
                    PRIMARY KEY(account_id,version,goal,match_id), UNIQUE(match_id)
                );
                INSERT INTO solo_results(account_id,version,goal,match_id,achieved,step,sequence)
                    SELECT $a,$v,$g,match_id,$ok,$s,$n FROM matches
                    WHERE match_id=$m AND mode_id='sandbox' AND account_0=$a
                    ON CONFLICT(account_id,version,goal,match_id) DO NOTHING;
                """;
            cmd.Parameters.AddWithValue("$a", account);
            cmd.Parameters.AddWithValue("$m", match);
            cmd.Parameters.AddWithValue("$v", version);
            cmd.Parameters.AddWithValue("$g", goal);
            cmd.Parameters.AddWithValue("$ok", achieved ? 1 : 0);
            cmd.Parameters.AddWithValue("$s", step);
            cmd.Parameters.AddWithValue("$n", sequence);
            await cmd.ExecuteNonQueryAsync();
            cmd.CommandText = """
                SELECT COUNT(DISTINCT goal) FROM solo_results
                WHERE account_id=$a AND version=$v AND achieved=1
                HAVING EXISTS (SELECT 1 FROM solo_results WHERE account_id=$a AND match_id=$m
                    AND version=$v AND goal=$g AND achieved=$ok AND step=$s AND sequence=$n)
                """;
            var count = await cmd.ExecuteScalarAsync()
                ?? throw new InvalidOperationException("未能核对本局单人挑战结果");
            StorageFailureInjector?.Invoke("before-solo-commit");
            await tx.CommitAsync();
            return Convert.ToInt32(count);
        }
        finally { ExitForegroundAppend(); }
    }
}
