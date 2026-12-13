using System.Security.Cryptography;
using System.Text.Json;

namespace TwelveLegions.Server;

public sealed record L12SwissRelaxedRound(int Round, int WinGap);
public sealed record L12SwissPairingPolicyView(int SwissPairingVersion, int? ClosedAfterRound,
    IReadOnlyList<L12SwissRelaxedRound> RelaxedRounds);
public sealed record L12SwissClosurePreview(string Proof, long Version, int PlannedRounds,
    int CompletedRounds, int? CutSize, IReadOnlyList<L12TournamentStandingView> Standings);

public sealed partial class L12PlatformStore
{
    private sealed record SwissClosureRow(int PlannedRounds, int CompletedRounds, DateTimeOffset ClosedAt,
        string ActorAccountId, string Reason, string CommandId);

    private static L12SwissPairingPolicyView? SwissPairingPolicy(TournamentRow row)
        => row.SwissPairingVersion is 1
            ? new(1, row.SwissClosure?.CompletedRounds, row.Rounds
                .Where(r => r.PairingWinGap is > 1 && r.PairingReason == "win-gap")
                .Select(r => new L12SwissRelaxedRound(r.Number, r.PairingWinGap!.Value)).ToArray())
            : null;

    // A preview grants no power on its own. Bind it to the actor, reason and exact snapshot.
    // No preview row is written. A server restart or version change requires a fresh preview.
    private readonly byte[] _closureKey = RandomNumberGenerator.GetBytes(32);

    private string ClosureProof(TournamentRow row, string actorId, string reason)
        => Convert.ToHexString(HMACSHA256.HashData(_closureKey,
            JsonSerializer.SerializeToUtf8Bytes(new { row.Id, row.Version, actorId, reason })));

    public L12SwissClosurePreview PreviewSwissClosure(L12AccountView actor, string tournamentId,
        long expectedVersion, string reason)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            var text = RequireText(reason, "提前结束理由", 200);
            var standings = VerifySwissClosure(row);
            return new(ClosureProof(row, actor.Id, text), row.Version, row.SwissRounds, row.Rounds.Count,
                row.CutSize, standings.Select(ToStandingView).ToArray());
        }
    }

    public L12TournamentView CloseSwissEarly(L12AccountView actor, string tournamentId, long expectedVersion,
        string reason, string proof, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            var text = RequireText(reason, "提前结束理由", 200);
            if (proof != ClosureProof(row, actor.Id, text))
                throw new L12TournamentVersionConflictException("预览已失效，请重新核对提前结束的影响");
            VerifySwissClosure(row);
            return Mutate(actor, row, "swiss-close", tournamentId, context with { Reason = text }, apply, working =>
            {
                var now = DateTimeOffset.UtcNow;
                working.SwissClosure = new(working.SwissRounds, working.Rounds.Count, now, actor.Id, text,
                    context.CommandId ?? context.CorrelationId);
                if (working.Format == "swiss-cut")
                {
                    working.Phase = "running";
                    CreateNextRoundCore(working, now);
                }
                else
                {
                    working.FinalSwissStandings = working.Rounds[^1].Standings.Select(CloneStanding).ToList();
                    CompleteTournamentCore(working, now);
                }
            });
        }
    }

    private IReadOnlyList<TournamentStandingRow> VerifySwissClosure(TournamentRow row)
    {
        if (row.Status != "running" || row.Format is not ("swiss" or "swiss-cut")
            || row.SwissPairingVersion != 1 || row.SwissClosure is not null
            || row.Rounds.Count == 0 || row.Rounds.Count >= row.SwissRounds)
            throw new L12TournamentVersionConflictException("本场不适用提前结束瑞士阶段");
        if (row.JudgeCases.Any(BlocksProgress)
            || row.Rounds.Where((r, i) => r.Stage != "swiss" || r.Number != i + 1 || r.Status != "completed"
                || r.Paused || r.StandingsCapturedAt is null || r.Standings.Count == 0 || r.Matches.Count == 0
                || r.Matches.Any(m => m.Status != "completed" || m.Paused || m.Result is null)).Any())
            throw new L12TournamentVersionConflictException("仍有未结桌次、裁判事项或缺失成绩，请先复核");

        RequireConfirmedSwiss(row);
        var last = row.Rounds[^1];
        if (WithdrawalDeadline(row, last) is { } until && DateTimeOffset.UtcNow < until)
            throw new L12TournamentVersionConflictException("请等待选手退出窗口结束后再收赛");
        var active = row.Participants.Where(p => !p.Dropped && !p.Removed && !p.Waitlisted
            && !p.Eliminated && p.TournamentCheckedInAt is not null).Select(p => p.AccountId).ToHashSet();
        if (active.Count == 0)
            throw new L12TournamentVersionConflictException("没有有效参赛者，请复核或取消赛事");
        if (active.Count > 1)
        {
            try
            {
                _ = CreateSwissRound(row, last.Number + 1);
                throw new L12TournamentVersionConflictException("仍可生成完整配对，请创建下一轮");
            }
            catch (L12TournamentPairingException ex) when (ex.NoMatching)
            {
                // Timeouts and other failures must propagate, never count as proof of infeasibility.
            }
        }
        var standings = last.Standings.OrderBy(s => s.Rank).ToArray();
        if (!active.IsSubsetOf(standings.Select(s => s.AccountId))
            || standings.Select(s => s.AccountId).Distinct().Count() != standings.Length
            || standings.Where((s, i) => s.Rank != i + 1 || s.RoundNumber != last.Number).Any())
            throw new L12TournamentVersionConflictException("排名快照不完整，请复核或取消赛事");
        if (row.Format == "swiss") return standings;
        var qualifiers = standings.Where(s => active.Contains(s.AccountId)).ToArray();
        if (row.CutSize is not { } cut || cut < 2 || qualifiers.Length < cut)
            throw new L12TournamentVersionConflictException("有效人数不足原定晋级人数，请复核或取消赛事");
        if (row.SwissRankingVersion is null && qualifiers.Length > cut)
        {
            // Avoid relying on a seeded fallback or a circular head-to-head across the cut line.
            var boundary = qualifiers[cut - 1];
            bool SameScore(TournamentStandingRow s) => s.Wins == boundary.Wins
                && s.OpponentScore == boundary.OpponentScore
                && s.OpponentsOpponentScore == boundary.OpponentsOpponentScore;
            var other = qualifiers[cut];
            if (SameScore(other) && (qualifiers.Count(SameScore) != 2
                || !row.Rounds.SelectMany(r => r.Matches).Any(m =>
                    WinnerAccountId(m) == boundary.AccountId &&
                    (m.PlayerAAccountId == other.AccountId || m.PlayerBAccountId == other.AccountId))))
                throw new L12TournamentVersionConflictException("晋级线同分且无法确认晋级者，请复核或取消赛事");
        }
        return qualifiers.Take(cut).ToArray();
    }
}
