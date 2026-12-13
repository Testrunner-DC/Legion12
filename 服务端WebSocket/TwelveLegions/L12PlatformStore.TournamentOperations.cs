using System.Text;
using System.Text.Json.Serialization;

namespace TwelveLegions.Server;

public sealed record L12TournamentStartCheckView(
    bool CanStart, IReadOnlyList<string> Blockers, IReadOnlyList<string> Warnings,
    int EligiblePlayers, int WaitlistedPlayers, int OpenJudgeCases, long TournamentVersion,
    int CheckedInWaitlistedPlayers, string Format, int? SwissRounds, int? CutSize,
    int? ProjectedEligiblePlayers = null, int? PromotedWaitlistedPlayers = null,
    int? SuggestedSwissRounds = null, int? MaxSwissRounds = null, int? RemainingWaitlisted = null,
    int? DroppedPlayers = null, int? RegisteredPlayers = null);

public sealed record L12TournamentSummaryView(
    string Id, string Code, string Name, string OrganizerName, string Status, string Phase,
    string Format, string Visibility, int MaxPlayers, DateTimeOffset? StartAt,
    L12TournamentCountsView Counts, string ViewerRole, bool RequiresAction, long Version,
    DateTimeOffset UpdatedAt, string OperationMode);

public sealed record L12TournamentSummaryPage(
    long PlatformVersion, IReadOnlyList<L12TournamentSummaryView> Items,
    int Page, int PageSize, int Total, int TotalPages);

public sealed record L12TournamentCareerEntryView(
    string TournamentId, string Code, string Name, string Status, string Format,
    DateTimeOffset? CompletedAt, int? FinalRank, int Wins, int Losses, int Draws,
    bool Organized, bool Refereed,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] L12TournamentFinishView? Finish = null);

public sealed record L12TournamentCareerView(
    string AccountId, int Participated, int Organized, int Refereed,
    int Wins, int Losses, int Draws, IReadOnlyList<L12TournamentCareerEntryView> Items,
    int Page, int PageSize, int Total, int TotalPages);

internal sealed record L12TournamentRoomCommandView(
    string Id, string TournamentId, string Kind, string MatchId, string RoomCode, bool? Paused,
    string Reason, DateTimeOffset CreatedAt, int Attempts, string? LastError, string? Decision = null);

public sealed partial class L12PlatformStore
{
    public L12TournamentSummaryPage TournamentSummaries(L12AccountView viewer, string? section,
        string? format, string? search, int page = 1, int pageSize = 24,
        DateTimeOffset? startFrom = null, DateTimeOffset? startTo = null)
    {
        lock (_gate)
        {
            EnsurePermission(viewer, L12Permission.TournamentsRead);
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var normalizedSection = string.IsNullOrWhiteSpace(section)
                ? "discover" : section.Trim().ToLowerInvariant();
            var globalStaff = CanGloballyAccessTournaments(viewer);
            var query = _data.Tournaments.Where(row => globalStaff || row.Visibility == "public"
                || IsConfiguredStaff(row, viewer.Id)
                || row.Participants.Any(item => item.AccountId == viewer.Id));
            query = normalizedSection switch
            {
                "mine" => query.Where(row => IsConfiguredStaff(row, viewer.Id)
                    || row.Participants.Any(item => item.AccountId == viewer.Id)),
                "history" => query.Where(row => row.Status is "completed" or "canceled"),
                "host" => query.Where(row => row.OrganizerAccountId == viewer.Id),
                _ => query.Where(row => row.Visibility == "public"
                    && row.Status is not ("completed" or "canceled")),
            };
            if (!string.IsNullOrWhiteSpace(format))
                query = query.Where(row => row.Format == format.Trim().ToLowerInvariant());
            if (startFrom is not null) query = query.Where(row => row.StartAt >= startFrom);
            if (startTo is not null) query = query.Where(row => row.StartAt < startTo);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var value = search.Trim();
                query = query.Where(row => row.Name.Contains(value, StringComparison.OrdinalIgnoreCase)
                    || row.Code.Contains(value, StringComparison.OrdinalIgnoreCase)
                    || (AccountById(row.OrganizerAccountId)?.Username ?? string.Empty)
                        .Contains(value, StringComparison.OrdinalIgnoreCase));
            }
            var rows = query.OrderByDescending(row => TournamentNeedsViewerAction(row, viewer.Id))
                .ThenBy(row => row.StartAt ?? DateTimeOffset.MaxValue)
                .ThenByDescending(row => row.UpdatedAt).ToArray();
            var total = rows.Length;
            var items = rows.Skip((page - 1) * pageSize).Take(pageSize)
                .Select(row => ToSummary(row, viewer)).ToArray();
            return new L12TournamentSummaryPage(Version, items, page, pageSize, total,
                total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize));
        }
    }

    public L12TournamentStartCheckView TournamentStartCheck(L12AccountView actor, string tournamentId)
    {
        lock (_gate)
        {
            var row = _data.Tournaments.FirstOrDefault(item => item.Id == tournamentId)
                ?? throw new KeyNotFoundException("赛事不存在");
            RequireOrganizerOrGlobalManager(actor, row);
            return BuildTournamentStartCheck(row);
        }
    }

    public L12TournamentView SetTournamentPhase(L12AccountView actor, string tournamentId,
        L12TournamentPhasePayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            var target = Allowed(payload.Phase, "赛事阶段", "registration-open", "registration-closed",
                "pre-check-in", "running", "result-confirmation");
            if (row.Phase == target) return ToView(row, actor);
            if (row.Status == "registration" && row.Supplement is not null)
                throw new L12TournamentVersionConflictException("补录开始后不可重新开放报名或签到");
            var legal = row.Phase switch
            {
                "registration-open" => target is "registration-closed" or "pre-check-in",
                "registration-closed" => target is "registration-open" or "pre-check-in",
                "pre-check-in" => target is "registration-open" or "registration-closed",
                "running" => target == "result-confirmation",
                "result-confirmation" => target == "running",
                _ => false,
            };
            if (!legal) throw new L12TournamentVersionConflictException($"不能从 {row.Phase} 切换到 {target}");
            if (target == "result-confirmation" && row.Rounds.Any(round => round.Status != "completed"))
                throw new L12TournamentVersionConflictException("仍有未完成轮次，不能进入成绩确认");
            var reason = RequireText(payload.Reason, "赛事阶段变更理由", 500);
            return Mutate(actor, row, $"phase-{target}",
                tournamentId, context, apply, working =>
                {
                    working.Phase = target;
                    if (target == "pre-check-in")
                        CaptureTournamentCheckInStart(working, DateTimeOffset.UtcNow, "manual", actor.Id, context.CorrelationId);
                    working.RegistrationOpen = target == "registration-open";
                    // Status follows the phase family, not "anything that is not result-confirmation".
                    // Demoting a running tournament back to registration on the way out of
                    // result-confirmation would silently reopen a started event.
                    working.Status = target is "registration-open" or "registration-closed" or "pre-check-in"
                        ? "registration"
                        : "running";
                });
        }
    }

    public L12TournamentView SetTournamentAnnouncement(L12AccountView actor, string tournamentId,
        string? announcement, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            var text = announcement ?? string.Empty;
            if (text.Length > 2000) throw new ArgumentException("公告不能超过 2000 个字符");
            return Mutate(actor, row, "announcement", tournamentId, context, apply,
                working => working.Announcement = text);
        }
    }
    public L12TournamentView SetTournamentRegistrationWindow(L12AccountView actor, string tournamentId,
        DateTimeOffset? opensAt, DateTimeOffset? closesAt, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            if (row.Status != "registration")
                throw new L12TournamentVersionConflictException("赛事已开赛，不能修改报名时间");
            if (row.Supplement is not null)
                throw new L12TournamentVersionConflictException("补录开始后不可调整报名或延期");
            if (opensAt is { } start && closesAt is { } end && start >= end)
                throw new ArgumentException("报名开放时间必须早于截止时间");
            return Mutate(actor, row, "registration-window", tournamentId, context, apply, working =>
            {
                working.RegistrationOpensAt = opensAt?.ToUniversalTime();
                working.RegistrationClosesAt = closesAt?.ToUniversalTime();
            });
        }
    }
    public L12TournamentView PostponeTournament(L12AccountView actor, string tournamentId,
        L12TournamentPostponePayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            if (row.Status != "registration")
                throw new L12TournamentVersionConflictException("赛事开赛后不能改为延期；请暂停推进并处理当前桌次");
            if (row.Supplement is not null)
                throw new L12TournamentVersionConflictException("补录开始后不可调整报名或延期");
            if (payload.NewStartAt <= DateTimeOffset.UtcNow)
                throw new ArgumentException("新的计划开赛时间必须晚于当前时间");
            var reason = RequireText(payload.Reason, "延期理由", 500);
            return Mutate(actor, row, "postpone", tournamentId, context, apply, working =>
            {
                working.Postponements.Add(new TournamentPostponementRow
                {
                    PreviousStartAt = working.StartAt,
                    NewStartAt = payload.NewStartAt,
                    Reason = reason,
                    ActorId = actor.Id,
                });
                working.StartAt = payload.NewStartAt;
                AppendTournamentCheckInPlan(working, DateTimeOffset.UtcNow, actor.Id, context.CorrelationId);
                if (working.OperationMode == "automated")
                {
                    working.AutomationStatus = "scheduled";
                    working.AutomationAttentionReason = null;
                    working.NextAutomaticActionAt = payload.NewStartAt.AddMinutes(-working.CheckInMinutes);
                }
            });
        }
    }

    public L12TournamentView CancelTournament(L12AccountView actor, string tournamentId,
        L12TournamentCancelPayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            if (row.Status is "completed" or "canceled")
                throw new L12TournamentVersionConflictException("赛事已经结束或取消");
            var reason = RequireText(payload.Reason, "取消理由", 1000);
            return Mutate(actor, row, "cancel", tournamentId, context, apply, working =>
            {
                var now = DateTimeOffset.UtcNow;
                working.Status = "canceled";
                working.Phase = "canceled";
                working.RegistrationOpen = false;
                working.CanceledAt = now;
                working.CancellationReason = reason;
                working.AutomationStatus = working.OperationMode == "automated" ? "completed" : "disabled";
                working.NextAutomaticActionAt = null;
                working.AutomationAttentionReason = null;
                foreach (var round in working.Rounds.Where(candidate => candidate.Status != "completed"))
                {
                    round.Status = "completed";
                    round.Paused = false;
                    foreach (var match in round.Matches.Where(candidate => candidate.Status != "completed"))
                    {
                        if (match.Status == "running")
                            working.RoomCommands.Add(new TournamentRoomCommandRow
                            {
                                Kind = "cancel", MatchId = match.Id, Reason = reason,
                            });
                        match.Status = "completed";
                        match.Paused = false;
                        match.Events.Add(NewMatchEvent("tournament-canceled", null, null, actor.Id, reason));
                    }
                }
            });
        }
    }

    public L12TournamentView PauseTournamentMatch(L12AccountView actor, string tournamentId, string matchId,
        L12TournamentMatchPausePayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentRulingsWrite);
            var (_, match) = RequireMatch(row, matchId);
            if (match.Status != "running")
                throw new L12TournamentVersionConflictException("只有进行中的桌次可以暂停或恢复");
            if (match.Paused == payload.Paused) return ToView(row, actor);
            var reason = RequireText(payload.Reason, "单桌暂停/恢复理由", 500);
            return Mutate(actor, row, payload.Paused ? "match-pause" : "match-resume",
                matchId, context, apply, working =>
                {
                    var target = RequireMatch(working, matchId).Match;
                    var now = DateTimeOffset.UtcNow;
                    if (payload.Paused)
                    {
                        target.Paused = true;
                        target.PausedAt = now;
                        target.PauseReason = reason;
                    }
                    else
                    {
                        if (target.PausedAt is { } pausedAt)
                            target.TotalPausedSeconds += Math.Max(0, (int)(now - pausedAt).TotalSeconds);
                        target.Paused = false;
                        target.PausedAt = null;
                        target.PauseReason = reason;
                    }
                    target.Events.Add(NewMatchEvent(payload.Paused ? "judge-pause" : "judge-resume",
                        null, null, actor.Id, reason));
                    working.RoomCommands.Add(new TournamentRoomCommandRow
                    {
                        Kind = "pause", MatchId = matchId, Paused = payload.Paused, Reason = reason,
                    });
                });
        }
    }

    internal IReadOnlyList<L12TournamentRoomCommandView> PendingTournamentRoomCommands(
        string? tournamentId = null)
    {
        lock (_gate)
        {
            return _data.Tournaments
                .Where(row => tournamentId is null || row.Id == tournamentId)
                .SelectMany(row => row.RoomCommands.Where(command => command.CompletedAt is null)
                    .Select(command => new L12TournamentRoomCommandView(command.Id, row.Id, command.Kind,
                        command.MatchId, RequireMatch(row, command.MatchId).Match.RoomCode,
                        command.Paused, command.Reason, command.CreatedAt,
                        command.Attempts, command.LastError, command.Decision)))
                // RoomCommands is an append-only persisted list. Preserve its durable
                // insertion order; wall clocks can move and random IDs are not a sequence.
                .ToArray();
        }
    }

    internal void RecordTournamentRoomCommandAttempt(string tournamentId, string commandId,
        bool completed, string? error)
    {
        using var deployment = EnterDeploymentMutation();
        lock (_gate)
        {
            var row = _data.Tournaments.FirstOrDefault(item => item.Id == tournamentId)
                ?? throw new KeyNotFoundException("赛事不存在");
            var command = row.RoomCommands.FirstOrDefault(item => item.Id == commandId)
                ?? throw new KeyNotFoundException("赛事房间待办不存在");
            if (command.CompletedAt is not null) return;
            command.Attempts++;
            command.LastError = completed ? null : OptionalText(error, 1000);
            if (completed) command.CompletedAt = DateTimeOffset.UtcNow;
            Save(businessChange: false);
        }
    }

    public L12TournamentView CreateTournamentJudgeCase(L12AccountView actor, string tournamentId,
        L12TournamentJudgeCaseCreatePayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireActiveTournament(row);
            var (round, match) = RequireMatch(row, RequireText(payload.MatchId, "桌次", 128));
            if (match.PlayerAAccountId != actor.Id && match.PlayerBAccountId != actor.Id)
                throw new L12TournamentScopeException("只能为自己所在的桌次呼叫裁判");
            var category = Allowed(payload.Category, "案件类别", "rules", "technical", "late", "result");
            var urgency = Allowed(payload.Urgency, "紧急程度", "normal", "urgent");
            var message = RequireText(payload.Message, "问题说明", 1000);
            if (row.JudgeCases.Any(item => item.MatchId == match.Id && item.RequesterAccountId == actor.Id
                    && item.Status is not ("closed" or "rejected")))
                throw new L12TournamentVersionConflictException("该桌已有你提交的未关闭裁判请求");
            return Mutate(actor, row, "judge-case-create", match.Id, context, apply, working =>
                working.JudgeCases.Add(new TournamentJudgeCaseRow
                {
                    RoundNumber = round.Number,
                    MatchId = match.Id,
                    Category = category,
                    Urgency = urgency,
                    RequesterAccountId = actor.Id,
                    PlayerMessage = message,
                }));
        }
    }

    public L12TournamentView AssignTournamentJudgeCase(L12AccountView actor, string tournamentId,
        L12TournamentJudgeCaseAssignPayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentRulingsWrite);
            var judgeCase = RequireJudgeCase(row, payload.CaseId);
            var assigneeId = RequireText(payload.AssigneeAccountId, "受理裁判", 128);
            if (!IsConfiguredStaff(row, assigneeId))
                throw new L12TournamentScopeException("受理人必须是本场主办者或裁判");
            var match = RequireMatch(row, judgeCase.MatchId).Match;
            RequireIndependentMatchStaff(actor.Id, match);
            RequireIndependentMatchStaff(assigneeId, match);
            RequireIndependentReviewer(judgeCase, assigneeId);
            if (judgeCase.Status is "closed" or "ruled" or "rejected")
                throw new L12TournamentVersionConflictException("已裁决案件不能重新分派");
            _ = RequireText(payload.Reason, "分派理由", 500);
            return Mutate(actor, row, "judge-case-assign", judgeCase.Id, context, apply, working =>
            {
                var target = RequireJudgeCase(working, judgeCase.Id);
                target.AssigneeAccountId = assigneeId;
                target.BlocksProgress = null;
                target.Status = "assigned";
                target.UpdatedAt = DateTimeOffset.UtcNow;
            });
        }
    }

    public L12TournamentView ResolveTournamentJudgeCase(L12AccountView actor, string tournamentId,
        L12TournamentJudgeCaseResolvePayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentRulingsWrite);
            var judgeCase = RequireJudgeCase(row, payload.CaseId);
            var match = RequireMatch(row, judgeCase.MatchId).Match;
            RequireIndependentMatchStaff(actor.Id, match);
            if (judgeCase.AssigneeAccountId is not null && judgeCase.AssigneeAccountId != actor.Id
                && row.OrganizerAccountId != actor.Id)
                throw new L12TournamentScopeException("案件已分派给其他裁判");
            RequireIndependentReviewer(judgeCase, actor.Id);
            var status = Allowed(payload.Status, "案件状态", "investigating", "ruled", "closed", "rejected", "consultation");
            var consultation = status == "consultation";
            if (judgeCase.Status is "closed" or "rejected" ||
                judgeCase.Status == "ruled" && status != "closed")
                throw new L12TournamentVersionConflictException("裁定后只可结案或由参赛者申诉");
            if (consultation && (judgeCase.Category is not ("rules" or "technical") || judgeCase.AppealedAt is not null))
                throw new L12TournamentVersionConflictException("迟到、赛果和申诉必须先完成裁判复核");
            var resolution = status is "ruled" or "closed" or "consultation" or "rejected"
                ? RequireText(payload.Resolution, "处理结论", 1000)
                : OptionalText(payload.Resolution, 1000);
            var staffNote = OptionalText(payload.StaffNote, 2000);
            return Mutate(actor, row, "judge-case-resolve", judgeCase.Id, context, apply, working =>
            {
                var target = RequireJudgeCase(working, judgeCase.Id);
                if (target.Status != "ruled") target.AssigneeAccountId = actor.Id;
                target.BlocksProgress = consultation ? false : null;
                target.Status = consultation ? "investigating" : status;
                target.Resolution = resolution;
                target.StaffNote = staffNote;
                target.UpdatedAt = DateTimeOffset.UtcNow;
                if (!BlocksProgress(target))
                    ResumeAutomationAfterClosedCases(working, target.UpdatedAt);
            });
        }
    }

    public L12TournamentView AppealTournamentJudgeCase(L12AccountView actor, string tournamentId,
        L12TournamentJudgeCaseAppealPayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            var judgeCase = RequireJudgeCase(row, payload.CaseId);
            var match = RequireMatch(row, judgeCase.MatchId).Match;
            if (match.PlayerAAccountId != actor.Id && match.PlayerBAccountId != actor.Id)
                throw new L12TournamentScopeException("只有该桌参赛者可以申诉");
            if (judgeCase.Status is not ("ruled" or "closed"))
                throw new L12TournamentVersionConflictException("案件尚未裁决，不能申诉");
            if (judgeCase.AppealedAt is not null)
                throw new L12TournamentVersionConflictException("该案件已经申诉");
            var reason = RequireText(payload.Reason, "申诉理由", 1000);
            return Mutate(actor, row, "judge-case-appeal", judgeCase.Id, context, apply, working =>
            {
                var target = RequireJudgeCase(working, judgeCase.Id);
                target.OriginalRuler = target.AssigneeAccountId;
                target.BlocksProgress = null;
                target.Status = "appealed";
                target.AppealedAt = DateTimeOffset.UtcNow;
                target.AppealReason = reason;
                target.AssigneeAccountId = null;
                target.UpdatedAt = DateTimeOffset.UtcNow;
            });
        }
    }

    public L12TournamentCareerView TournamentCareer(L12AccountView viewer, string? accountId = null,
        int page = 1, int pageSize = 20)
    {
        lock (_gate)
        {
            EnsurePermission(viewer, L12Permission.TournamentsRead);
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var target = string.IsNullOrWhiteSpace(accountId) ? viewer.Id : accountId.Trim();
            if (target != viewer.Id && !CanGloballyAccessTournaments(viewer))
                throw new L12TournamentScopeException("只能查看自己的赛事履历");
            var entries = new List<L12TournamentCareerEntryView>();
            foreach (var row in _data.Tournaments.Where(item => item.Participants.Any(p => p.AccountId == target)
                         || item.OrganizerAccountId == target || item.RefereeAccountIds.Contains(target)))
            {
                var wins = 0; var losses = 0; var draws = 0;
                foreach (var match in row.Rounds.SelectMany(round => round.Matches)
                             .Where(match => match.Status == "completed"
                                 && (match.PlayerAAccountId == target || match.PlayerBAccountId == target)))
                {
                    if (match.Result == "draw") draws++;
                    else if (WinnerAccountId(match) == target) wins++;
                    else if (WinnerAccountId(match) is not null) losses++;
                }
                var finish = row.Participants.Any(p => p.AccountId == target)
                    ? TournamentFinishes(row, target).GetValueOrDefault(target) : null;
                var rank = row.Format == "league"
                    ? row.FinalSwissStandings.FirstOrDefault(item => item.AccountId == target)?.Rank : finish?.FinalRank;
                entries.Add(new L12TournamentCareerEntryView(row.Id, row.Code, row.Name, row.Status,
                    row.Format, row.CompletedAt, rank, wins, losses, draws,
                    row.OrganizerAccountId == target, row.RefereeAccountIds.Contains(target), finish));
            }
            var ordered = entries.OrderByDescending(item => item.CompletedAt ?? DateTimeOffset.MaxValue).ToArray();
            var total = ordered.Length;
            var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
            return new L12TournamentCareerView(target,
                _data.Tournaments.Count(item => item.Participants.Any(p => p.AccountId == target)),
                _data.Tournaments.Count(item => item.OrganizerAccountId == target),
                _data.Tournaments.Count(item => item.RefereeAccountIds.Contains(target)),
                ordered.Sum(item => item.Wins), ordered.Sum(item => item.Losses), ordered.Sum(item => item.Draws),
                items, page, pageSize, total,
                total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize));
        }
    }

    public string TournamentCsv(L12AccountView viewer, string idOrCode)
    {
        lock (_gate)
        {
            var tournament = Tournament(viewer, idOrCode) ?? throw new KeyNotFoundException("赛事不存在");
            var lines = new List<string> { "round,stage,table,player_a,player_b,result,status,recorded_match_id" };
            foreach (var round in tournament.Rounds)
            foreach (var match in round.Matches)
                lines.Add(string.Join(',', round.Number, Csv(round.Stage), match.Table, Csv(match.PlayerAName),
                    Csv(match.PlayerBName), Csv(match.Result ?? string.Empty), Csv(match.Status),
                    Csv(match.RecordedMatchId ?? string.Empty)));
            return string.Join("\r\n", lines);
        }
    }

    private L12TournamentSummaryView ToSummary(TournamentRow row, L12AccountView viewer)
    {
        var view = ToView(row, viewer);
        var role = row.OrganizerAccountId == viewer.Id ? "organizer"
            : row.RefereeAccountIds.Contains(viewer.Id) ? "referee"
            : row.Participants.Any(item => item.AccountId == viewer.Id) ? "participant" : "viewer";
        return new L12TournamentSummaryView(row.Id, row.Code, row.Name, view.OrganizerName,
            row.Status, row.Phase, row.Format, row.Visibility, row.MaxPlayers, row.StartAt,
            view.Counts, role, TournamentNeedsViewerAction(row, viewer.Id), row.Version, row.UpdatedAt,
            row.OperationMode);
    }

    private static bool TournamentNeedsViewerAction(TournamentRow row, string accountId)
    {
        var participant = row.Participants.FirstOrDefault(item => item.AccountId == accountId);
        if (participant is { Removed: false, Dropped: false, Waitlisted: false }
            && row.Status == "registration" && participant.TournamentCheckedInAt is null) return true;
        if (row.OrganizerTransfers.Any(item => item.ToAccountId == accountId && item.Status == "pending"
                && item.ExpiresAt > DateTimeOffset.UtcNow)) return true;
        if (row.JudgeCases.Any(item => item.AssigneeAccountId == accountId
                && item.Status is "assigned" or "investigating" or "appealed")) return true;
        return row.Rounds.LastOrDefault()?.Matches.Any(match => match.Status != "completed"
            && (match.PlayerAAccountId == accountId || match.PlayerBAccountId == accountId)) == true;
    }

    internal static int MaxSwissRounds(int players)
        => players < 2 ? 0 : Math.Min(20, players % 2 == 0 ? players - 1 : players);

    public L12TournamentStartCheckView? TournamentScheduleSuggestion(L12AccountView actor, string id)
    {
        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentsRead);
            var row = _data.Tournaments.FirstOrDefault(t => t.Id == id);
            if (row is null || row.Status != "registration") return null;
            if (!IsConfiguredStaff(row, actor.Id) && !CanGloballyAccessTournaments(actor)
                && (row.Visibility != "public" || row.RegistrationVisibility != "public")) return null;
            return BuildTournamentStartCheck(row);
        }
    }

    private L12TournamentStartCheckView BuildTournamentStartCheck(TournamentRow row, DateTimeOffset? asOf = null)
    {
        var now = asOf ?? DateTimeOffset.UtcNow;
        var planned = CloneTournament(row);
        ApplyTournamentStartingRoster(planned);
        var blockers = new List<string>();
        var warnings = new List<string>();
        if (row.Status != "registration") blockers.Add("赛事不在赛前阶段");
        if (IsSupplementOpen(row, now)) blockers.Add("补录仍在进行，请先结束补录");
        if (row.Rounds.Count > 0) blockers.Add("赛事已有轮次，不能重复开赛");
        var actualEligible = row.Participants.Count(item => !item.Dropped && !item.Removed && !item.Waitlisted
            && item.TournamentCheckedInAt is not null);
        var eligible = planned.Participants.Where(item => !item.Dropped && !item.Removed && !item.Waitlisted
            && item.TournamentCheckedInAt is not null).ToArray();
        if (eligible.Length < 2) blockers.Add("至少需要两名已签到并锁牌的正式参赛者");
        if (eligible.Any(item => string.IsNullOrWhiteSpace(item.Deck.Hash) || item.Deck.LockedAt is null))
            blockers.Add("存在牌库快照缺失或未锁定的正式参赛者");
        if (row.Format == "swiss-cut" && (row.CutSize is null || eligible.Length < row.CutSize))
            blockers.Add("有效参赛人数少于 Cut 人数");
        var swiss = row.Format is "swiss" or "swiss-cut";
        int? suggested = swiss && eligible.Length >= 2 ? SuggestedSwissRounds(eligible.Length) : null;
        int? maxRounds = swiss ? MaxSwissRounds(eligible.Length) : null;
        if (swiss && eligible.Length >= 2)
        {
            if (row.SwissRounds > maxRounds)
                blockers.Add($"预计出席 {eligible.Length} 人，不重复交手最多 {maxRounds} 轮。请减少瑞士轮数或等待更多选手签到");
            else if (row.SwissRounds > suggested)
                warnings.Add($"建议 {suggested} 轮，当前计划 {row.SwissRounds} 轮，后续可能因胜差或退赛无法配对");
        }
        if (row.TimeControl is null) blockers.Add("赛事计时快照缺失");
        else _ = NormalizeRankedTimeControl(row.TimeControl);
        var waiting = row.Participants.Count(item => item.Waitlisted && !item.Dropped && !item.Removed);
        var remainingWaiting = planned.Participants.Count(item => item.Waitlisted && !item.Dropped && !item.Removed);
        if (remainingWaiting > 0) warnings.Add($"历史候补 {remainingWaiting} 人未取得正式席位，不参加首轮配对");
        var pendingCheckIn = row.Participants.Count(item => !item.Waitlisted && !item.Dropped && !item.Removed
            && item.TournamentCheckedInAt is null);
        if (pendingCheckIn > 0) warnings.Add($"仍有 {pendingCheckIn} 名正式报名者未完成签到锁牌");
        var openCases = row.JudgeCases.Count(item => item.Status is not ("closed" or "rejected"));
        if (openCases > 0) warnings.Add($"仍有 {openCases} 个未关闭裁判案件");
        if (IsRegistrationAvailable(row, DateTimeOffset.UtcNow)) warnings.Add("报名仍开放；开赛时将自动关闭报名");
        return new L12TournamentStartCheckView(blockers.Count == 0, blockers, warnings,
            actualEligible, waiting, openCases, row.Version,
            row.Participants.Count(item => item.Waitlisted && !item.Dropped && !item.Removed
                && item.TournamentCheckedInAt is not null), row.Format,
            row.Format is "swiss" or "swiss-cut" or "league" ? row.SwissRounds : null,
            row.Format == "swiss-cut" ? row.CutSize : null, eligible.Length,
            0,
            suggested, maxRounds, remainingWaiting, row.Participants.Count(p => p.Dropped && !p.Removed),
            row.Participants.Count(p => !p.Removed && !p.Dropped && !p.Waitlisted));
    }

    private static void ApplyTournamentStartingRoster(TournamentRow row)
    {
        if (row.ReputationRuleVersion != TournamentReputationRuleVersion) return;
        foreach (var participant in row.Participants.Where(item => !item.Dropped && !item.Removed
                     && !item.Waitlisted && item.TournamentCheckedInAt is null))
        {
            participant.Dropped = true;
            participant.AutomaticDropMatchId = null;
            participant.CheckedIn = false;
        }
    }

    private static bool BlocksProgress(TournamentJudgeCaseRow c)
        => c.Status is not ("closed" or "rejected") &&
           !(c.BlocksProgress == false && c.AppealedAt is null && c.Status == "investigating"
             && c.Category is "technical" or "rules" && !string.IsNullOrWhiteSpace(c.Resolution));

    private static void RequireNoBlockingDispute(TournamentRow row)
    {
        if (row.JudgeCases.Any(BlocksProgress))
            throw new L12TournamentVersionConflictException("存在待复核的裁判案件，请先处理再推进比赛");
    }

    private static void RequireIndependentReviewer(TournamentJudgeCaseRow item, string account)
    {
        if (item.AppealedAt is not null && (string.IsNullOrEmpty(item.OriginalRuler) || item.OriginalRuler == account))
            throw new L12TournamentScopeException("申诉需由原裁决以外的独立裁判复核，原裁决人不明时请先核实");
    }

    private static TournamentJudgeCaseRow RequireJudgeCase(TournamentRow row, string caseId)
        => row.JudgeCases.FirstOrDefault(item => item.Id == caseId)
           ?? throw new KeyNotFoundException("裁判案件不存在");

    private static bool JudgeCaseIncludesViewer(TournamentRow row, TournamentJudgeCaseRow judgeCase,
        string accountId)
    {
        var match = row.Rounds.SelectMany(round => round.Matches)
            .FirstOrDefault(item => item.Id == judgeCase.MatchId);
        return judgeCase.RequesterAccountId == accountId || match?.PlayerAAccountId == accountId
            || match?.PlayerBAccountId == accountId;
    }

    private L12TournamentJudgeCaseView ToJudgeCaseView(TournamentRow row, TournamentJudgeCaseRow judgeCase,
        L12AccountView viewer, bool configuredStaff)
    {
        var match = RequireMatch(row, judgeCase.MatchId).Match;
        var requester = AccountById(judgeCase.RequesterAccountId);
        var assignee = judgeCase.AssigneeAccountId is null ? null : AccountById(judgeCase.AssigneeAccountId);
        var conflict = IsTournamentMatchParticipant(viewer.Id, match);
        var canManage = configuredStaff && !conflict && (judgeCase.AppealedAt is null ||
                judgeCase.OriginalRuler is { Length: > 0 } id && id != viewer.Id);
        return new L12TournamentJudgeCaseView(judgeCase.Id, judgeCase.RoundNumber, judgeCase.MatchId,
            match.Table, judgeCase.Category, judgeCase.Urgency, judgeCase.Status,
            judgeCase.RequesterAccountId, requester is null ? "已删除账号" : PublicUsername(requester),
            judgeCase.PlayerMessage, judgeCase.AssigneeAccountId,
            assignee is null ? null : PublicUsername(assignee), canManage ? judgeCase.StaffNote : null,
            judgeCase.Resolution, judgeCase.CreatedAt, judgeCase.UpdatedAt, judgeCase.AppealedAt,
            judgeCase.AppealReason, canManage, judgeCase.BlocksProgress);
    }

    private static string Csv(string value)
        => value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
