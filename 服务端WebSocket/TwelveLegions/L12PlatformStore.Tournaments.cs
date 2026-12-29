using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TwelveLegions.Server;

public sealed record L12TournamentRulesSnapshotView(
    string Ruleset,
    string DisasterMode,
    string BanList,
    IReadOnlyList<string> DisasterCardIds,
    IReadOnlyList<L12CardRestrictionConfig> CardRestrictions,
    string DeckVisibility,
    string? RuleContentVersionId,
    string RuleContentHash,
    string Hash,
    DateTimeOffset CapturedAt);

public sealed record L12TournamentDeckSnapshotView(
    string Name,
    string? Code,
    string Hash,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? LockedAt,
    string MasterId,
    IReadOnlyList<string> CardIds,
    IReadOnlyList<string> MoraleIds,
    IReadOnlyList<string> SpecialIds);

public sealed record L12TournamentStaffView(string AccountId, string Username);

public sealed record L12TournamentParticipantView(
    string AccountId,
    string Username,
    bool CheckedIn,
    bool Dropped,
    bool Eliminated,
    bool Removed,
    bool RegistrationBanned,
    string? RemovalReason,
    DateTimeOffset? TournamentCheckedInAt,
    int Seed,
    L12TournamentDeckSnapshotView? Deck,
    bool Waitlisted,
    int? WaitlistPosition,
    DateTimeOffset? PromotedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] L12TournamentFinishView? Finish = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? AwardConsent = null);

public sealed record L12TournamentCountsView(
    int Registered,
    int PendingCheckIn,
    int CheckedIn,
    int Active,
    int Waitlisted,
    int Dropped,
    int Removed,
    int RegistrationBanned);

public sealed record L12TournamentOrganizerTransferView(
    string Id,
    string FromAccountId,
    string FromUsername,
    string ToAccountId,
    string ToUsername,
    string Status,
    string Reason,
    DateTimeOffset RequestedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ResolvedAt);

public sealed record L12TournamentStandingView(
    int RoundNumber,
    int Rank,
    string AccountId,
    string Username,
    int Wins,
    int Losses,
    int Draws,
    int Byes,
    int OpponentScore,
    int OpponentsOpponentScore,
    int Seed);

public sealed record L12TournamentMatchEventView(
    string Id,
    string Kind,
    string? Result,
    string? RecordedMatchId,
    string ActorId,
    string Detail,
    DateTimeOffset CreatedAt);

public sealed record L12TournamentRulingView(
    string Id,
    string MatchId,
    string Kind,
    string? TargetAccountId,
    string Decision,
    int Minutes,
    string Reason,
    string ActorId,
    string ActorName,
    DateTimeOffset CreatedAt);

public sealed record L12TournamentMatchView(
    string Id,
    int Table,
    string PlayerAAccountId,
    string PlayerAName,
    string? PlayerBAccountId,
    string PlayerBName,
    string RoomCode,
    bool ReadyA,
    bool ReadyB,
    string Status,
    string? Result,
    int TimeExtensionMinutes,
    DateTimeOffset? StartedAt,
    DateTimeOffset? Deadline,
    string? RecordedMatchId,
    IReadOnlyList<L12TournamentRulingView> Rulings,
    DateTimeOffset? GraceDeadline,
    IReadOnlyList<string> SourceMatchIds,
    string RulesHash,
    string? PlayerADeckHash,
    string? PlayerBDeckHash,
    int ReplayNumber,
    bool CanEnter,
    bool CanSpectate,
    IReadOnlyList<L12TournamentMatchEventView> Events,
    bool Paused,
    string? PauseReason,
    DateTimeOffset? PausedAt,
    int TotalPausedSeconds);

public sealed record L12TournamentPostponementView(
    string Id, DateTimeOffset? PreviousStartAt, DateTimeOffset NewStartAt, string Reason,
    string ActorId, string ActorName, DateTimeOffset CreatedAt);

public sealed record L12TournamentJudgeCaseView(
    string Id, int RoundNumber, string MatchId, int Table, string Category, string Urgency,
    string Status, string RequesterAccountId, string RequesterName, string PlayerMessage,
    string? AssigneeAccountId, string? AssigneeName, string? StaffNote, string? Resolution,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? AppealedAt,
    string? AppealReason, bool CanManage,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? BlocksProgress = null);

public sealed record L12TournamentRoundView(
    string Id,
    int Number,
    string Status,
    bool Paused,
    DateTimeOffset? StartedAt,
    DateTimeOffset? PausedAt,
    int TotalPausedSeconds,
    IReadOnlyList<L12TournamentMatchView> Matches,
    string Stage,
    DateTimeOffset? StandingsCapturedAt,
    IReadOnlyList<L12TournamentStandingView> Standings,
    string? PairingFailure);

public sealed record L12TournamentBracketMatchView(
    string Id,
    int Table,
    string PlayerAAccountId,
    string PlayerAName,
    string? PlayerBAccountId,
    string PlayerBName,
    string? Result,
    IReadOnlyList<string> SourceMatchIds);

public sealed record L12TournamentBracketRoundView(
    int Number,
    IReadOnlyList<L12TournamentBracketMatchView> Matches);

public sealed record L12TournamentKeyNotice(string EventId, string Kind, string TournamentCode,
    string TournamentName, IReadOnlyList<string> RecipientAccountIds);

public sealed record L12TournamentView(
    string Id,
    string Code,
    string Name,
    string OrganizerAccountId,
    string OrganizerName,
    IReadOnlyList<L12TournamentStaffView> Referees,
    string Status,
    string Format,
    string Visibility,
    int MaxPlayers,
    DateTimeOffset? StartAt,
    string Description,
    L12TournamentRulesSnapshotView Rules,
    int RoundMinutes,
    int CheckInMinutes,
    L12RankedTimeControlConfig TimeControl,
    bool UsesLegacyRoundClock,
    L12TournamentCountsView Counts,
    L12TournamentOrganizerTransferView? PendingOrganizerTransfer,
    IReadOnlyList<L12TournamentOrganizerTransferView> OrganizerTransferHistory,
    IReadOnlyList<L12TournamentParticipantView> Participants,
    IReadOnlyList<L12TournamentRoundView> Rounds,
    long Version,
    bool LegacyImported,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt,
    int SwissRounds,
    int? CutSize,
    string RegistrationVisibility,
    int LateGraceMinutes,
    IReadOnlyList<L12TournamentStandingView> FinalSwissStandings,
    IReadOnlyList<L12TournamentBracketRoundView> EliminationBracket,
    string Phase,
    bool RegistrationOpen,
    DateTimeOffset? CanceledAt,
    string? CancellationReason,
    IReadOnlyList<L12TournamentPostponementView> Postponements,
    IReadOnlyList<L12TournamentJudgeCaseView> JudgeCases,
    string OperationMode,
    int IntermissionMinutes,
    string AutomationStatus,
    DateTimeOffset? NextAutomaticActionAt,
    string? AutomationAttentionReason, DateTimeOffset? RegistrationOpensAt = null, DateTimeOffset? RegistrationClosesAt = null, string Announcement = "")
{
    [System.Text.Json.Serialization.JsonIgnore]
    public L12TournamentKeyNotice? KeyNotice { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12SwissPairingPolicyView? PairingPolicy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ServerTime { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12TournamentSupplementView? Supplement { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12TournamentProgress? Progress { get; init; }
}

public sealed record L12TournamentListView(long PlatformVersion, IReadOnlyList<L12TournamentView> Items);

public sealed record L12TournamentCreatePayload(
    string Name,
    string Format,
    string Visibility,
    int MaxPlayers,
    DateTimeOffset? StartAt,
    string Ruleset,
    string Description,
    string DeckVisibility,
    string DisasterMode,
    string BanList,
    int RoundMinutes,
    int CheckInMinutes,
    IReadOnlyList<string>? RefereeAccountIds = null,
    IReadOnlyList<string>? DisasterCardIds = null,
    IReadOnlyList<L12CardRestrictionConfig>? CardRestrictions = null,
    int SwissRounds = 1,
    int? CutSize = null,
    string RegistrationVisibility = "public",
    int LateGraceMinutes = 5,
    L12RankedTimeControlConfig? TimeControl = null,
    string OperationMode = "managed",
    int IntermissionMinutes = 3, DateTimeOffset? RegistrationOpensAt = null, DateTimeOffset? RegistrationClosesAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SupplementMinutes = null);

public sealed record L12TournamentRegistrationPayload(string? DeckName = null, string? DeckCode = null);
public sealed record L12TournamentPreCheckInPayload(string DeckName, string DeckCode, string? DeckId = null);
public sealed record L12TournamentStaffPayload(IReadOnlyList<string> RefereeAccountIds);
public sealed record L12TournamentVisibilityPayload(string Visibility, string RegistrationVisibility);
public sealed record L12TournamentCheckInPayload(string? AccountId, bool Ready);
public sealed record L12TournamentRemoveParticipantPayload(string AccountId, bool BanRegistration, string Reason);
public sealed record L12TournamentRegistrationBanPayload(string AccountId, bool Banned, string Reason);
public sealed record L12TournamentOrganizerTransferRequestPayload(string AccountId, string Reason);
public sealed record L12TournamentOrganizerTransferDecisionPayload(string RequestId, bool Accept);
public sealed record L12TournamentPausePayload(bool Paused, string Reason);
public sealed record L12TournamentTimeExtensionPayload(int Minutes, string Reason);
public sealed record L12TournamentRulingPayload(string Kind, string? TargetAccountId, string Decision, string Reason);
public sealed record L12TournamentMatchReferencePayload(string RecordedMatchId);
public sealed record L12TournamentRematchPayload(string Reason);
public sealed record L12TournamentPhasePayload(string Phase, string Reason);
public sealed record L12TournamentPostponePayload(DateTimeOffset NewStartAt, string Reason);
public sealed record L12TournamentCancelPayload(string Reason);
public sealed record L12TournamentMatchPausePayload(bool Paused, string Reason);
public sealed record L12TournamentAuthorityConclusionPayload(string Decision, string Reason);
// 赛前调整：只带要改的两项，null 表示保持原值。
public sealed record L12TournamentSchedulePayload(int? MaxPlayers, int? SwissRounds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SupplementMinutes = null);
public sealed record L12TournamentJudgeCaseCreatePayload(string MatchId, string Category, string Urgency,
    string Message);
public sealed record L12TournamentJudgeCaseAssignPayload(string CaseId, string AssigneeAccountId, string Reason);
public sealed record L12TournamentJudgeCaseResolvePayload(string CaseId, string Status, string Resolution,
    string StaffNote);
public sealed record L12TournamentJudgeCaseAppealPayload(string CaseId, string Reason);

public sealed record L12LegacyTournamentParticipantInput(
    string Name,
    string? DeckName = null,
    string? DeckCode = null,
    bool CheckedIn = false,
    bool Dropped = false);

public sealed record L12LegacyTournamentMatchInput(
    string? Id,
    int Table,
    string PlayerA,
    string PlayerB,
    string? RoomCode,
    bool ReadyA,
    bool ReadyB,
    string? Status,
    string? Result,
    string? Ruling,
    int TimeExtension,
    DateTimeOffset? StartedAt,
    DateTimeOffset? Deadline);

public sealed record L12LegacyTournamentRoundInput(
    int Number,
    string? Status,
    bool Paused,
    DateTimeOffset? StartedAt,
    IReadOnlyList<L12LegacyTournamentMatchInput>? Matches);

public sealed record L12LegacyTournamentInput(
    string Id,
    string? Code,
    string Name,
    string? Organizer,
    IReadOnlyList<string>? Referees,
    string? Status,
    string? Format,
    string? Visibility,
    int MaxPlayers,
    DateTimeOffset? StartAt,
    string? Ruleset,
    string? Description,
    string? DeckVisibility,
    string? DisasterMode,
    string? BanList,
    int RoundMinutes,
    int CheckInMinutes,
    IReadOnlyList<L12LegacyTournamentParticipantInput>? Participants,
    IReadOnlyList<L12LegacyTournamentRoundInput>? Rounds,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? CompletedAt);

public sealed record L12TournamentLegacyImportPayload(
    IReadOnlyList<L12LegacyTournamentInput> Tournaments,
    string? PreviewHash = null);

public sealed record L12TournamentLegacyImportView(
    string PreviewHash,
    bool Applied,
    IReadOnlyList<L12TournamentView> Tournaments);

public sealed class L12TournamentScopeException : InvalidOperationException
{
    public L12TournamentScopeException(string message) : base(message) { }
}

public sealed class L12TournamentVersionConflictException : InvalidOperationException
{
    public L12TournamentVersionConflictException(string message) : base(message) { }
}

public sealed class L12TournamentPairingException : InvalidOperationException
{
    public bool NoMatching { get; }
    public L12TournamentPairingException(string message, bool noMatching = false) : base(message)
        => NoMatching = noMatching;
}

public sealed record L12TournamentRoomPlayer(
    string AccountId,
    string Username,
    L12PresetDeckDefinition Deck,
    string DeckHash);

public sealed record L12TournamentRoomAssignment(
    string TournamentId,
    string TournamentCode,
    string MatchId,
    string RoomCode,
    L12TournamentRoomPlayer PlayerA,
    L12TournamentRoomPlayer PlayerB,
    L12OperationsPolicySnapshot OperationsPolicy,
    string DisasterMode,
    string RulesHash,
    L12RankedTimeControlConfig TimeControl,
    DateTimeOffset? Deadline,
    bool CanPlay,
    bool CanSpectate,
    bool Paused,
    string? PauseReason,
    bool CanRefereeView);

public sealed partial class L12PlatformStore
{
    private sealed class TournamentRulesSnapshotRow
    {
        public string Ruleset { get; set; } = "现行规则";
        public string DisasterMode { get; set; } = "season";
        public string BanList { get; set; } = string.Empty;
        public List<string> DisasterCardIds { get; set; } = [];
        public List<L12CardRestrictionConfig> CardRestrictions { get; set; } = [];
        public string DeckVisibility { get; set; } = "after";
        public string? RuleContentVersionId { get; set; }
        public string RuleContentHash { get; set; } = string.Empty;
        public string Hash { get; set; } = string.Empty;
        public DateTimeOffset CapturedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class TournamentDeckSnapshotRow
    {
        internal TournamentDeckSnapshotRow CopyForDeckExport() => (TournamentDeckSnapshotRow)MemberwiseClone();

        public string? SourceDeckId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Hash { get; set; } = string.Empty;
        public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? LockedAt { get; set; }
        public string PayloadHash { get; set; } = string.Empty;
        public string? PublicationId { get; set; }
        public int? PublicationVersion { get; set; }
        public string MasterId { get; set; } = string.Empty;
        public List<string> CardIds { get; set; } = [];
        public List<string> MoraleIds { get; set; } = [];
        public List<string> SpecialIds { get; set; } = [];
        public Dictionary<string, string> AlternateArtSelections { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class TournamentParticipantRow
    {
        internal TournamentParticipantRow CopyForDeckExport()
        {
            var copy = (TournamentParticipantRow)MemberwiseClone();
            copy.Deck = Deck.CopyForDeckExport();
            return copy;
        }

        public string AccountId { get; set; } = string.Empty;
        public bool CheckedIn { get; set; }
        public bool Dropped { get; set; }
        public string? AutomaticDropMatchId { get; set; }
        public bool Eliminated { get; set; }
        public bool Removed { get; set; }
        public string? RemovalReason { get; set; }
        public DateTimeOffset? RemovedAt { get; set; }
        public DateTimeOffset? TournamentCheckedInAt { get; set; }
        public int Seed { get; set; }
        public TournamentDeckSnapshotRow Deck { get; set; } = new();
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool MissedCheckIn { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool AwardPublished { get; set; }
        public bool Waitlisted { get; set; }
        public int? WaitlistPosition { get; set; }
        public DateTimeOffset? PromotedAt { get; set; }
    }

    private sealed class TournamentRegistrationBanRow
    {
        public string AccountId { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string ActorId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? LiftedAt { get; set; }
    }

    private sealed class TournamentOrganizerTransferRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string FromAccountId { get; set; } = string.Empty;
        public string ToAccountId { get; set; } = string.Empty;
        public string Status { get; set; } = "pending";
        public string Reason { get; set; } = string.Empty;
        public DateTimeOffset RequestedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset ExpiresAt { get; set; } = DateTimeOffset.UtcNow.AddHours(24);
        public DateTimeOffset? ResolvedAt { get; set; }
    }

    private sealed class TournamentStandingRow
    {
        public int RoundNumber { get; set; }
        public int Rank { get; set; }
        public string AccountId { get; set; } = string.Empty;
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int Draws { get; set; }
        public int Byes { get; set; }
        public int OpponentScore { get; set; }
        public int OpponentsOpponentScore { get; set; }
        public int Seed { get; set; }
    }

    private sealed class TournamentMatchEventRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Kind { get; set; } = string.Empty;
        public string? Result { get; set; }
        public string? RecordedMatchId { get; set; }
        public string ActorId { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class TournamentRulingRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string MatchId { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string? TargetAccountId { get; set; }
        public string Decision { get; set; } = string.Empty;
        public int Minutes { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string ActorId { get; set; } = string.Empty;
        public string ActorName { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class TournamentMatchRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public int Table { get; set; }
        public string PlayerAAccountId { get; set; } = string.Empty;
        public string? PlayerBAccountId { get; set; }
        public string RoomCode { get; set; } = string.Empty;
        public bool ReadyA { get; set; }
        public bool ReadyB { get; set; }
        public string Status { get; set; } = "waiting";
        public string? Result { get; set; }
        public int TimeExtensionMinutes { get; set; }
        public DateTimeOffset? StartedAt { get; set; }
        public DateTimeOffset? Deadline { get; set; }
        public DateTimeOffset? GraceDeadline { get; set; }
        public string? RecordedMatchId { get; set; }
        public List<string> SourceMatchIds { get; set; } = [];
        public string RulesHash { get; set; } = string.Empty;
        public string? PlayerADeckHash { get; set; }
        public string? PlayerBDeckHash { get; set; }
        public int ReplayNumber { get; set; }
        public List<TournamentRulingRow> Rulings { get; set; } = [];
        public List<TournamentMatchEventRow> Events { get; set; } = [];
        public bool Paused { get; set; }
        public string? PauseReason { get; set; }
        public DateTimeOffset? PausedAt { get; set; }
        public int TotalPausedSeconds { get; set; }
    }

    private sealed class TournamentPostponementRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public DateTimeOffset? PreviousStartAt { get; set; }
        public DateTimeOffset NewStartAt { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string ActorId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class TournamentJudgeCaseRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public int RoundNumber { get; set; }
        public string MatchId { get; set; } = string.Empty;
        public string Category { get; set; } = "rules";
        public string Urgency { get; set; } = "normal";
        public string Status { get; set; } = "pending";
        public string RequesterAccountId { get; set; } = string.Empty;
        public string PlayerMessage { get; set; } = string.Empty;
        public string? AssigneeAccountId { get; set; }
        public string? StaffNote { get; set; }
        public string? Resolution { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? AppealedAt { get; set; }
        public string? AppealReason { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? BlocksProgress { get; set; }
        // Appeal audit: independent review survives reassignment, restart and audit rotation.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? OriginalRuler { get; set; }
    }

    private sealed class TournamentRoomCommandRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Kind { get; set; } = string.Empty;
        public string MatchId { get; set; } = string.Empty;
        public bool? Paused { get; set; }
        public string? Decision { get; set; }
        public string Reason { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? CompletedAt { get; set; }
        public int Attempts { get; set; }
        public string? LastError { get; set; }
    }

    private sealed class TournamentRoundRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public int Number { get; set; }
        public string Status { get; set; } = "checkin";
        public bool Paused { get; set; }
        public DateTimeOffset? StartedAt { get; set; }
        public DateTimeOffset? PausedAt { get; set; }
        public int TotalPausedSeconds { get; set; }
        public string Stage { get; set; } = "swiss";
        public DateTimeOffset? StandingsCapturedAt { get; set; }
        public List<TournamentStandingRow> Standings { get; set; } = [];
        public string? PairingFailure { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? PairingWinGap { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PairingReason { get; set; }
        public List<TournamentMatchRow> Matches { get; set; } = [];
    }

    private sealed class TournamentRow
    {
        internal TournamentRow CopyForDeckExport()
        {
            var copy = (TournamentRow)MemberwiseClone();
            copy.Participants = Participants.ConvertAll(static row => row.CopyForDeckExport());
            return copy;
        }

        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string OrganizerAccountId { get; set; } = string.Empty;
        public List<string> RefereeAccountIds { get; set; } = [];
        public string Status { get; set; } = "registration";
        public string Format { get; set; } = "swiss";
        public string Visibility { get; set; } = "public";
        public int MaxPlayers { get; set; } = 16;
        public DateTimeOffset? StartAt { get; set; }
        public DateTimeOffset? RegistrationOpensAt { get; set; }
        public DateTimeOffset? RegistrationClosesAt { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Announcement { get; set; } = string.Empty;
        public TournamentRulesSnapshotRow Rules { get; set; } = new();
        public int RoundMinutes { get; set; } = 50;
        public int CheckInMinutes { get; set; } = 5;
        public int ReputationRuleVersion { get; set; }
        public List<TournamentCheckInPlanRow> CheckInPlans { get; set; } = [];
        public TournamentCheckInStartRow? CheckInStart { get; set; }
        public L12RankedTimeControlConfig? TimeControl { get; set; }
        public bool UsesLegacyRoundClock { get; set; }
        public int SwissRounds { get; set; } = 1;
        // Absent for legacy events. These fields are private to the stored row.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? SwissTieVersion { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? SwissRankingVersion { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool BetweenRoundDrop { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SwissTieSeed { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? SwissPairingVersion { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? SupplementMinutes { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SupplementWindow? Supplement { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SwissClosureRow? SwissClosure { get; set; }
        public int? CutSize { get; set; }
        public string RegistrationVisibility { get; set; } = "public";
        public int LateGraceMinutes { get; set; } = 5;
        public string OperationMode { get; set; } = "managed";
        public int IntermissionMinutes { get; set; } = 3;
        public string AutomationStatus { get; set; } = "disabled";
        public DateTimeOffset? NextAutomaticActionAt { get; set; }
        public string? AutomationAttentionReason { get; set; }
        public List<TournamentStandingRow> FinalSwissStandings { get; set; } = [];
        public List<TournamentParticipantRow> Participants { get; set; } = [];
        public List<TournamentRegistrationBanRow> RegistrationBans { get; set; } = [];
        public List<TournamentOrganizerTransferRow> OrganizerTransfers { get; set; } = [];
        public List<TournamentRoundRow> Rounds { get; set; } = [];
        public long Version { get; set; } = 1;
        public string? LegacySourceId { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? CompletedAt { get; set; }
        public string Phase { get; set; } = "registration-open";
        public bool RegistrationOpen { get; set; } = true;
        public DateTimeOffset? CanceledAt { get; set; }
        public string? CancellationReason { get; set; }
        public List<TournamentPostponementRow> Postponements { get; set; } = [];
        public List<TournamentJudgeCaseRow> JudgeCases { get; set; } = [];
        public List<TournamentRoomCommandRow> RoomCommands { get; set; } = [];
    }

    public L12TournamentListView Tournaments(L12AccountView viewer, string? status = null, string? search = null,
        bool mine = false, string? finishId = null)
    {
        lock (_gate)
        {
            EnsurePermission(viewer, L12Permission.TournamentsRead);
            var query = _data.Tournaments.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(status)) query = query.Where(row => row.Status == status.Trim());
            if (mine) query = query.Where(row => IsConfiguredStaff(row, viewer.Id)
                || row.Participants.Any(item => item.AccountId == viewer.Id));
            if (!string.IsNullOrWhiteSpace(search))
            {
                var value = search.Trim();
                query = query.Where(row => row.Name.Contains(value, StringComparison.OrdinalIgnoreCase)
                    || row.Code.Contains(value, StringComparison.OrdinalIgnoreCase));
            }
            var globalStaff = CanGloballyAccessTournaments(viewer);
            query = query.Where(row => globalStaff || row.Visibility == "public" || IsConfiguredStaff(row, viewer.Id)
                || row.Participants.Any(item => item.AccountId == viewer.Id));
            var rows = query.OrderByDescending(row => row.UpdatedAt).ToArray();
            PreflightOnlineDeckProjection(rows.SelectMany(row => VisibleTournamentDeckPayloads(row, viewer)));
            return new L12TournamentListView(Version, rows.Select(row => ToView(row, viewer,
                includeAnnouncement: false, includeFinish: row.Id == finishId)).ToArray());
        }
    }

    public L12TournamentView? Tournament(L12AccountView viewer, string idOrCode)
    {
        lock (_gate)
        {
            EnsurePermission(viewer, L12Permission.TournamentsRead);
            var row = _data.Tournaments.FirstOrDefault(item => item.Id == idOrCode
                || string.Equals(item.Code, idOrCode, StringComparison.OrdinalIgnoreCase));
            if (row is null) return null;
            if (row.Visibility != "public"
                && !CanGloballyAccessTournaments(viewer)
                && !IsConfiguredStaff(row, viewer.Id)
                && !row.Participants.Any(item => item.AccountId == viewer.Id)) return null;
            return ToView(row, viewer, includeFinish: true);
        }
    }

    public L12TournamentView? TournamentByCode(L12AccountView viewer, string code)
    {
        lock (_gate)
        {
            EnsurePermission(viewer, L12Permission.TournamentsRead);
            var normalized = code.Trim();
            if (string.IsNullOrWhiteSpace(normalized)) return null;
            var row = _data.Tournaments.FirstOrDefault(item =>
                string.Equals(item.Code, normalized, StringComparison.OrdinalIgnoreCase));
            // code 可见赛事不进入公开列表；持有稳定分享码本身即是读取详情与报名入口。
            return row is null ? null : ToView(row, viewer, includeFinish: true);
        }
    }

    public L12TournamentView SetTournamentVisibility(L12AccountView actor, string tournamentId,
        L12TournamentVisibilityPayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            // 公开链接撤回是投影权限变更，不推进赛事生命周期；已结束赛事也必须能够撤回。
            RequireActiveTournamentAccount(actor);
            if (row.OrganizerAccountId != actor.Id
                && !L12Authorization.HasPermission(actor, L12Permission.TournamentsManage))
                throw new L12TournamentScopeException("仅赛事主办者或全局赛事管理员可执行该操作");
            var visibility = Allowed(payload.Visibility, "可见性", "public", "code");
            var registrationVisibility = Allowed(payload.RegistrationVisibility, "报名名单可见性",
                "public", "staff");
            if (row.Visibility == visibility && row.RegistrationVisibility == registrationVisibility)
                return ToView(row, actor);
            return Mutate(actor, row, "visibility-set", tournamentId, context, apply, working =>
            {
                working.Visibility = visibility;
                working.RegistrationVisibility = registrationVisibility;
            });
        }
    }

    // 赛前调整人数上限与瑞士轮数（用户 2026-11-26 反馈：报名人数不达预期时要能改轮数）。
    // 只在"还没有任何一轮"的赛前阶段开放：轮数参与「何时停止生成新轮」与自动化收尾
    // （TournamentAutomation / Tournaments 的 1326、2127），开赛后再改会让已公布赛程与积分前后不一致。
    public L12TournamentView SetTournamentSchedule(L12AccountView actor, string tournamentId,
        L12TournamentSchedulePayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireActiveTournamentAccount(actor);
            if (row.OrganizerAccountId != actor.Id
                && !L12Authorization.HasPermission(actor, L12Permission.TournamentsManage))
                throw new L12TournamentScopeException("仅赛事主办者或全局赛事管理员可调整赛程");
            if (row.Status != "registration" || row.Rounds.Count != 0)
                throw new L12TournamentVersionConflictException("赛事已开始，人数与轮数不可再调整");
            var registered = row.Participants.Count(item => !item.Removed && !item.Dropped && !item.Waitlisted);
            var maxPlayers = payload.MaxPlayers ?? row.MaxPlayers;
            if (maxPlayers is < 2 or > 256) throw new ArgumentException("赛事人数必须为 2–256");
            if (maxPlayers < registered)
                throw new ArgumentException($"人数上限不能小于已报名人数（{registered}）");
            var swissRounds = payload.SwissRounds ?? row.SwissRounds;
            if (row.Format == "single")
            {
                if (payload.SwissRounds is not null) throw new ArgumentException("单败淘汰赛制没有瑞士轮数");
            }
            else if (swissRounds is < 1 or > 20) throw new ArgumentException("瑞士轮数必须为 1–20");
            if (row.CutSize is { } cut && cut > maxPlayers)
                throw new ArgumentException("cut 人数不能超过人数上限");
            var duration = ValidateSupplementMinutes(row, payload.SupplementMinutes ?? row.SupplementMinutes);
            if (row.Supplement is not null && (maxPlayers != row.MaxPlayers || duration != row.SupplementMinutes))
                throw new L12TournamentVersionConflictException("签到结束后不可再改名额或补录时长");
            if (row.MaxPlayers == maxPlayers && row.SwissRounds == swissRounds && duration == row.SupplementMinutes)
                return ToView(row, actor);
            return Mutate(actor, row, "schedule-set", tournamentId, context, apply, working =>
            {
                working.MaxPlayers = maxPlayers;
                working.SupplementMinutes = duration;
                if (working.Format != "single") working.SwissRounds = swissRounds;
            });
        }
    }

    // 开赛前按实际报到人数给出的瑞士轮建议值：⌈log2(n)⌉（8 人 3 轮、16 人 4 轮、32 人 5 轮），下限 1。
    public static int SuggestedSwissRounds(int participants)
    {
        if (participants < 2) return 1;
        var rounds = 1;
        var capacity = 2;
        while (capacity < participants && rounds < 20) { capacity *= 2; rounds++; }
        return rounds;
    }

    public L12TournamentView CreateTournament(L12AccountView actor, L12TournamentCreatePayload payload,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentsCreate);
            var operationMode = Allowed(payload.OperationMode, "运行方式", "managed", "automated");
            if (operationMode == "automated")
                EnsurePermission(actor, L12Permission.TournamentsManage);
            var row = NewTournament(actor, payload with { OperationMode = operationMode });
            row.SupplementMinutes = ValidateSupplementMinutes(row, payload.SupplementMinutes);
            InitializeTournamentReputationPolicy(row, actor.Id, context.CorrelationId);
            if (!apply) return ToView(row, actor);
            // NewTournament is shared with legacy import. Only new persisted events opt in.
            if (row.Format is "swiss" or "swiss-cut")
            {
                row.SwissRankingVersion = 1;
                row.BetweenRoundDrop = true;
                row.SwissTieVersion = L12SwissTieBreaker.Version;
                row.SwissPairingVersion = 1;
            }
            _data.Tournaments.Add(row);
            AddAdminAudit(actor, "tournament", "create", row.Id, null, row.Code, row.Name, context);
            SaveFrom(SaveEntry.Tournament);
            return ToView(row, actor);
        }
    }

    public L12TournamentLegacyImportView ImportLegacyTournaments(L12AccountView actor,
        L12TournamentLegacyImportPayload payload, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentImportLegacy);
            if (payload.Tournaments.Count is < 1 or > 20)
                throw new ArgumentException("一次只能导入 1–20 个旧赛事");
            var previewHash = LegacyPreviewHash(payload.Tournaments);
            if (apply && !FixedEquals(payload.PreviewHash, previewHash))
                throw new L12TournamentVersionConflictException("旧赛事导入必须先预览并确认同一预览摘要");
            var sourceIds = new HashSet<string>(StringComparer.Ordinal);
            var prepared = new List<TournamentRow>();
            foreach (var item in payload.Tournaments)
            {
                var sourceId = RequireText(item.Id, "旧赛事 ID", 128);
                if (!sourceIds.Add(sourceId)) throw new ArgumentException("导入批次包含重复旧赛事 ID");
                var existing = _data.Tournaments.FirstOrDefault(row => row.LegacySourceId == sourceId
                    && row.OrganizerAccountId == actor.Id);
                if (existing is not null)
                {
                    prepared.Add(CloneTournament(existing));
                    continue;
                }
                prepared.Add(ConvertLegacyTournament(actor, item));
            }
            // Prepared previews may contain bodies which do not belong to live
            // state. Validate the entire response without interning them there.
            PreflightOnlineDeckProjection(prepared.SelectMany(row => VisibleTournamentDeckPayloads(row, actor)));
            if (!apply) return new L12TournamentLegacyImportView(previewHash, false,
                prepared.Select(row => ToView(row, actor)).ToArray());
            var added = prepared.Where(row => !_data.Tournaments.Any(existing => existing.Id == row.Id
                || existing.LegacySourceId == row.LegacySourceId && existing.OrganizerAccountId == actor.Id)).ToArray();
            _data.Tournaments.AddRange(added);
            foreach (var row in added)
                AddAdminAudit(actor, "tournament", "import-legacy", row.Id, row.LegacySourceId, row.Code,
                    "localStorage legacy import", context);
            if (added.Length > 0) SaveFrom(SaveEntry.Tournament);
            return new L12TournamentLegacyImportView(previewHash, true, prepared.Select(row => ToView(_data.Tournaments.FirstOrDefault(existing =>
                existing.LegacySourceId == row.LegacySourceId && existing.OrganizerAccountId == actor.Id) ?? row,
                actor)).ToArray());
        }
    }

    public L12TournamentView RegisterTournament(L12AccountView actor, string tournamentId,
        L12TournamentRegistrationPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentsRegister);
            var row = RequireTournament(tournamentId, expectedVersion);
            if (row.Status != "registration" || !row.RegistrationOpen)
                throw new L12TournamentVersionConflictException("赛事已停止报名");
            var registrationNow = DateTimeOffset.UtcNow;
            if (!IsRegistrationWindowOpen(row.RegistrationOpensAt, row.RegistrationClosesAt, registrationNow))
                throw new L12TournamentVersionConflictException("当前不在报名时间内");
            if (row.RegistrationBans.Any(item => item.AccountId == actor.Id && item.LiftedAt is null))
                throw new L12TournamentScopeException("你已被禁止再次报名本场赛事");
            if (row.Participants.Any(item => item.AccountId == actor.Id && !item.Removed))
                throw new L12TournamentVersionConflictException("账号已经报名该赛事");
            if (row.ReputationRuleVersion == TournamentReputationRuleVersion
                && ProjectTournamentReputation(AccountById(actor.Id)?.TournamentReputation, registrationNow).Score < 60)
                throw new L12TournamentScopeException("你的赛事信誉暂不满足新报名条件；恢复至60后可报名");
            if (row.Supplement is not null ||
                row.Participants.Count(item => !item.Dropped && !item.Removed && !item.Waitlisted) >= row.MaxPlayers)
                throw new L12TournamentVersionConflictException("赛事名额已满或报名已结束");
            return Mutate(actor, row, "register", actor.Id, context, apply, working =>
            {
                var existing = working.Participants.FirstOrDefault(item => item.AccountId == actor.Id);
                if (existing is not null)
                {
                    existing.Removed = false;
                    existing.RemovalReason = null;
                    existing.RemovedAt = null;
                    existing.Dropped = false;
                    existing.AutomaticDropMatchId = null;
                    existing.CheckedIn = false;
                    existing.TournamentCheckedInAt = null;
                    existing.Deck = new TournamentDeckSnapshotRow();
                    existing.Waitlisted = false;
                    existing.WaitlistPosition = null;
                    existing.PromotedAt = null;
                    return;
                }
                working.Participants.Add(new TournamentParticipantRow
                {
                    AccountId = actor.Id, Seed = working.Participants.Count + 1,
                });
            });
        }
    }

    public L12TournamentView UpdateTournamentRegistration(L12AccountView actor, string tournamentId,
        L12TournamentRegistrationPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentsRegister);
            var row = RequireTournament(tournamentId, expectedVersion);
            if (row.Status != "registration") throw new L12TournamentVersionConflictException("赛事开始后不能修改报名");
            var participant = row.Participants.FirstOrDefault(item => item.AccountId == actor.Id)
                ?? throw new KeyNotFoundException("尚未报名该赛事");
            if (participant.Removed) throw new L12TournamentScopeException("已被移出赛事，不能修改报名");
            if (row.Supplement is not null || participant.Waitlisted || participant.Dropped)
                throw new L12TournamentScopeException("已退出的报名不能通过修改入口恢复名额");
            if (participant.TournamentCheckedInAt is not null)
                throw new L12TournamentVersionConflictException("赛前签到已锁牌，不能通过报名入口换牌");
            return Mutate(actor, row, "registration-update", actor.Id, context, apply, working =>
            {
                var target = working.Participants.First(item => item.AccountId == participant.AccountId);
                target.Dropped = false;
                target.AutomaticDropMatchId = null;
            });
        }
    }

    private static bool CanShareAward(TournamentRow row, TournamentParticipantRow person, L12TournamentFinishView? finish)
        => row is { Status: "completed", Visibility: "public", RegistrationVisibility: "public" }
            && row.Rules.DeckVisibility is "after" or "always"
            && finish is { Stage: "final" or "swiss", FinalRank: >= 1 and <= 3, Exit: null }
            && !person.Removed && !person.Dropped && !person.Waitlisted
            && person.Deck.LockedAt is not null && !string.IsNullOrWhiteSpace(person.Deck.Hash)
            && !string.IsNullOrWhiteSpace(person.Deck.MasterId);

    public L12TournamentView SetAwardConsent(L12AccountView actor, string id, bool publish,
        long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentsRegister);
            var row = RequireTournament(id, expectedVersion);
            var person = row.Participants.SingleOrDefault(p => p.AccountId == actor.Id);
            if (person is null || (publish
                ? !CanShareAward(row, person, TournamentFinishes(row, actor.Id).GetValueOrDefault(actor.Id))
                : !person.AwardPublished))
                throw new L12TournamentScopeException("仅限本人管理符合公开条件的获奖牌库");
            return Mutate(actor, row, publish ? "award-publish" : "award-withdraw", actor.Id, context, apply,
                copy => copy.Participants.Single(p => p.AccountId == actor.Id).AwardPublished = publish);
        }
    }

    public L12TournamentView PreCheckInTournament(L12AccountView actor, string tournamentId,
        L12TournamentPreCheckInPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentsRegister);
            var row = RequireTournament(tournamentId, expectedVersion);
            if (row.Status != "registration") throw new L12TournamentVersionConflictException("赛事已停止赛前签到");
            var participant = row.Participants.FirstOrDefault(item => item.AccountId == actor.Id)
                ?? throw new KeyNotFoundException("尚未报名该赛事");
            if (row.Supplement is not null)
                throw new L12TournamentVersionConflictException("赛前签到已结束");
            if (participant.Removed || participant.Dropped || participant.Waitlisted)
                throw new L12TournamentScopeException("当前报名资格不可签到");

            if (participant.TournamentCheckedInAt is not null)
            {
                var requestedDeckId = OptionalText(payload.DeckId, 128);
                var sameDeck = !string.IsNullOrWhiteSpace(requestedDeckId)
                    ? string.Equals(participant.Deck.SourceDeckId, requestedDeckId, StringComparison.Ordinal)
                    : string.Equals(participant.Deck.Name, payload.DeckName?.Trim(), StringComparison.Ordinal)
                      && (string.IsNullOrWhiteSpace(payload.DeckCode)
                          || string.Equals(participant.Deck.Code, payload.DeckCode.Trim(), StringComparison.Ordinal));
                if (sameDeck)
                    return ToView(row, actor);
                throw new L12TournamentVersionConflictException("牌库已在赛前签到时锁定");
            }
            var deck = ResolveTournamentDeckSnapshot(actor.Id, row.Rules, payload);
            return Mutate(actor, row, "pre-check-in", actor.Id, context, apply, working =>
            {
                var target = working.Participants.First(item => item.AccountId == actor.Id);
                var now = DateTimeOffset.UtcNow;
                deck.LockedAt = now;
                target.Deck = deck;
                target.TournamentCheckedInAt = now;
            });
        }
    }

    public L12TournamentView DropTournament(L12AccountView actor, string tournamentId, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentsRegister);
            var row = RequireTournament(tournamentId, expectedVersion);
            if (!row.Participants.Any(item => item.AccountId == actor.Id))
                throw new KeyNotFoundException("尚未报名该赛事");
            if (row.Participants.First(item => item.AccountId == actor.Id) is { Dropped: true, AutomaticDropMatchId: null })
                return ToView(row, actor);
            return Mutate(actor, row, "drop", actor.Id, context, apply, working =>
            {
                var participant = working.Participants.First(item => item.AccountId == actor.Id);
                if (participant.AutomaticDropMatchId is not null || participant.Removed ||
                    working.Status != "registration" && !MayWithdraw(working, participant, DateTimeOffset.UtcNow))
                    throw new L12TournamentVersionConflictException("当前不能退出，请核对本桌赛果、申诉及下一轮配对状态");
                participant.Dropped = true;
                participant.AutomaticDropMatchId = null;
                participant.CheckedIn = false;
            });
        }
    }

    public L12TournamentView SetTournamentStaff(L12AccountView actor, string tournamentId,
        L12TournamentStaffPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizer(actor, row);
            var referees = NormalizeReferees(row.OrganizerAccountId, payload.RefereeAccountIds);
            return Mutate(actor, row, "staff-set", tournamentId, context, apply,
                working => working.RefereeAccountIds = [.. referees]);
        }
    }

    public L12TournamentView RemoveTournamentParticipant(L12AccountView actor, string tournamentId,
        L12TournamentRemoveParticipantPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            var accountId = RequireText(payload.AccountId, "选手账号", 128);
            var reason = RequireText(payload.Reason, "移除理由", 500);
            var participant = row.Participants.FirstOrDefault(item => item.AccountId == accountId)
                ?? throw new KeyNotFoundException("参赛者不存在");
            if (participant.Removed && (!payload.BanRegistration
                    || row.RegistrationBans.Any(item => item.AccountId == accountId && item.LiftedAt is null)))
                return ToView(row, actor);
            // Removal can implicitly award a result. Preflight the exact same
            // unfinished opposing tables before changing any participant.
            foreach (var round in row.Rounds.Where(item => item.Status != "completed"))
                foreach (var match in round.Matches.Where(item => item.Status != "completed"
                             && item.PlayerBAccountId is not null
                             && (item.PlayerAAccountId == accountId || item.PlayerBAccountId == accountId)))
                    RequireIndependentMatchStaff(actor.Id, match);
            return Mutate(actor, row, payload.BanRegistration ? "participant-remove-ban" : "participant-remove",
                accountId, context, apply, working =>
            {
                var target = working.Participants.First(item => item.AccountId == accountId);
                target.Removed = true;
                target.RemovalReason = reason;
                target.RemovedAt = DateTimeOffset.UtcNow;
                target.Dropped = true;
                target.AutomaticDropMatchId = null;
                target.CheckedIn = false;
                target.TournamentCheckedInAt = null;
                target.Deck = new TournamentDeckSnapshotRow();
                if (payload.BanRegistration && !working.RegistrationBans.Any(item =>
                        item.AccountId == accountId && item.LiftedAt is null))
                    working.RegistrationBans.Add(new TournamentRegistrationBanRow
                        { AccountId = accountId, Reason = reason, ActorId = actor.Id });
                foreach (var round in working.Rounds.Where(item => item.Status != "completed"))
                {
                    foreach (var match in round.Matches.Where(item => item.Status != "completed"
                                 && (item.PlayerAAccountId == accountId || item.PlayerBAccountId == accountId)))
                    {
                        var opponent = match.PlayerAAccountId == accountId ? match.PlayerBAccountId : match.PlayerAAccountId;
                        if (opponent is null) continue;
                        match.Result = match.PlayerAAccountId == accountId ? "player-b" : "player-a";
                        match.Status = "completed";
                        match.Events.Add(NewMatchEvent("participant-removed", match.Result, null, actor.Id, reason));
                        match.Rulings.Add(NewRuling(actor, match.Id, "result", accountId, match.Result, 0, reason));
                    }
                    FinalizeRoundIfComplete(working, round);
                }
            });
        }
    }

    public L12TournamentView SetTournamentRegistrationBan(L12AccountView actor, string tournamentId,
        L12TournamentRegistrationBanPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            var accountId = RequireText(payload.AccountId, "账号", 128);
            var reason = RequireText(payload.Reason, payload.Banned ? "禁止报名理由" : "解除理由", 500);
            var current = row.RegistrationBans.LastOrDefault(item => item.AccountId == accountId && item.LiftedAt is null);
            if (payload.Banned && current is not null || !payload.Banned && current is null) return ToView(row, actor);
            return Mutate(actor, row, payload.Banned ? "registration-ban" : "registration-unban", accountId,
                context, apply, working =>
            {
                var active = working.RegistrationBans.LastOrDefault(item => item.AccountId == accountId
                    && item.LiftedAt is null);
                if (payload.Banned)
                    working.RegistrationBans.Add(new TournamentRegistrationBanRow
                        { AccountId = accountId, Reason = reason, ActorId = actor.Id });
                else if (active is not null) active.LiftedAt = DateTimeOffset.UtcNow;
            });
        }
    }

    public L12TournamentView RequestTournamentOrganizerTransfer(L12AccountView actor, string tournamentId,
        L12TournamentOrganizerTransferRequestPayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizer(actor, row);
            var accountId = RequireText(payload.AccountId, "接任账号", 128);
            var reason = RequireText(payload.Reason, "交接说明", 500);
            if (accountId == actor.Id) throw new ArgumentException("接任者不能是当前主办者");
            var successor = AccountById(accountId) ?? throw new ArgumentException("接任账号不存在");
            if (successor.Disabled) throw new ArgumentException("接任账号已停用");
            if (row.RegistrationBans.Any(item => item.AccountId == accountId && item.LiftedAt is null))
                throw new L12TournamentScopeException("被本场限制报名的账号不能接任主办者");
            if (!row.RefereeAccountIds.Contains(accountId, StringComparer.Ordinal)
                && FindFriendRow(actor.Id, accountId)?.Status != "accepted")
                throw new L12TournamentScopeException("接任者必须是本场裁判或当前主办者好友");
            return Mutate(actor, row, "organizer-transfer-request", accountId, context, apply, working =>
            {
                var now = DateTimeOffset.UtcNow;
                foreach (var pending in working.OrganizerTransfers.Where(item => item.Status == "pending"))
                {
                    pending.Status = "superseded";
                    pending.ResolvedAt = now;
                }
                working.OrganizerTransfers.Add(new TournamentOrganizerTransferRow
                {
                    FromAccountId = actor.Id,
                    ToAccountId = accountId,
                    Reason = reason,
                    RequestedAt = now,
                    ExpiresAt = now.AddHours(24),
                });
            });
        }
    }

    public L12TournamentView DecideTournamentOrganizerTransfer(L12AccountView actor, string tournamentId,
        L12TournamentOrganizerTransferDecisionPayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireActiveTournament(row);
            RequireActiveTournamentAccount(actor);
            var request = row.OrganizerTransfers.FirstOrDefault(item => item.Id == payload.RequestId)
                ?? throw new KeyNotFoundException("主办交接请求不存在");
            if (request.Status != "pending") throw new L12TournamentVersionConflictException("交接请求已处理");
            if (request.ToAccountId != actor.Id) throw new L12TournamentScopeException("仅指定接任者可处理交接");
            if (request.FromAccountId != row.OrganizerAccountId)
                throw new L12TournamentVersionConflictException("赛事主办者已变化，请重新发起交接");
            if (request.ExpiresAt <= DateTimeOffset.UtcNow)
                throw new L12TournamentVersionConflictException("主办交接请求已过期");
            if (row.RegistrationBans.Any(item => item.AccountId == actor.Id && item.LiftedAt is null))
                throw new L12TournamentScopeException("被本场限制报名的账号不能接任主办者");
            if (payload.Accept && !row.RefereeAccountIds.Contains(actor.Id, StringComparer.Ordinal)
                && FindFriendRow(row.OrganizerAccountId, actor.Id)?.Status != "accepted")
                throw new L12TournamentScopeException("接任时仍须是本场裁判或当前主办者好友");
            if (payload.Accept && row.OperationMode == "automated"
                && !L12Authorization.HasPermission(actor, L12Permission.TournamentsManage))
                throw new L12TournamentScopeException("自动运行赛事只能交接给赛事管理员");
            return Mutate(actor, row, payload.Accept ? "organizer-transfer-accept" : "organizer-transfer-decline",
                request.Id, context, apply, working =>
            {
                var target = working.OrganizerTransfers.First(item => item.Id == request.Id);
                target.Status = payload.Accept ? "accepted" : "declined";
                target.ResolvedAt = DateTimeOffset.UtcNow;
                if (!payload.Accept) return;
                working.OrganizerAccountId = actor.Id;
                working.RefereeAccountIds.RemoveAll(id => id == actor.Id);
            });
        }
    }

    public L12TournamentView StartTournament(L12AccountView actor, string tournamentId, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            if (row.Status != "registration") throw new L12TournamentVersionConflictException("赛事已开始或结束");
            var check = BuildTournamentStartCheck(row);
            if (!check.CanStart) throw new ArgumentException(string.Join("；", check.Blockers));
            return Mutate(actor, row, "start", tournamentId, context, apply,
                working => StartTournamentCore(working, DateTimeOffset.UtcNow, actor.Id, context.CorrelationId));
        }
    }

    public L12TournamentView CreateNextRound(L12AccountView actor, string tournamentId, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentsManage);
            if (row.Status != "running") throw new L12TournamentVersionConflictException("赛事未进行中");
            var previous = row.Rounds.LastOrDefault()
                ?? throw new L12TournamentVersionConflictException("赛事尚无轮次");
            if (previous.Status != "completed") throw new L12TournamentVersionConflictException("上一轮尚未完成");
            return Mutate(actor, row, "round-create", tournamentId, context, apply,
                working => CreateNextRoundCore(working, DateTimeOffset.UtcNow));
        }
    }

    internal static bool IsTournamentGraceOpen(DateTimeOffset? deadline, DateTimeOffset now)
        => deadline is { } until && now < until;

    public L12TournamentView CheckInTournament(L12AccountView actor, string tournamentId, int roundNumber,
        L12TournamentCheckInPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            var accountId = string.IsNullOrWhiteSpace(payload.AccountId) ? actor.Id : payload.AccountId.Trim();
            if (accountId != actor.Id) RequireStaff(actor, row, L12Permission.TournamentsManage);
            var round = RequireRound(row, roundNumber);
            if (row.Status != "running" || round.Status is not ("checkin" or "running"))
                throw new L12TournamentVersionConflictException("当前轮次不接受签到");
            var currentMatch = round.Matches.FirstOrDefault(m => m.PlayerAAccountId == accountId
                || m.PlayerBAccountId == accountId) ?? throw new KeyNotFoundException("账号不在当前轮次配对中");
            if (!row.Participants.Any(p => p.AccountId == accountId && !p.Dropped && !p.Removed
                    && !p.Waitlisted && !p.Eliminated))
                throw new L12TournamentScopeException("当前报名状态不能签到");
            if (round.Paused || currentMatch.Paused || currentMatch.PlayerBAccountId is null
                || currentMatch.Status != "waiting")
                throw new L12TournamentVersionConflictException("当前桌次不接受签到");
            var now = DateTimeOffset.UtcNow;
            if (round.Status == "running" && !IsTournamentGraceOpen(currentMatch.GraceDeadline, now))
                throw new L12TournamentVersionConflictException("迟到宽限期已结束");
            if ((currentMatch.PlayerAAccountId == accountId ? currentMatch.ReadyA : currentMatch.ReadyB) == payload.Ready)
                return ToView(row, actor);
            return Mutate(actor, row, "check-in", accountId, context, apply, working =>
            {
                var workingRound = RequireRound(working, roundNumber);
                var match = workingRound.Matches.First(item => item.PlayerAAccountId == accountId
                    || item.PlayerBAccountId == accountId);
                if (match.PlayerAAccountId == accountId) match.ReadyA = payload.Ready;
                else match.ReadyB = payload.Ready;
                var participant = working.Participants.First(item => item.AccountId == accountId);
                participant.CheckedIn = payload.Ready;
                if (workingRound.Status == "running" && match.Status == "waiting"
                    && match.ReadyA && match.ReadyB)
                {
                    match.Status = "running";
                    match.GraceDeadline = null;
                    match.StartedAt = now;
                    if (working.OperationMode == "automated")
                        working.NextAutomaticActionAt = workingRound.Matches.Where(m => m.Status == "waiting")
                            .Select(m => m.GraceDeadline).Min();
                    match.Deadline = working.UsesLegacyRoundClock
                        ? now.AddMinutes(working.RoundMinutes + match.TimeExtensionMinutes) : null;
                    match.Events.Add(NewMatchEvent("late-table-start", null, null, actor.Id,
                        "双方在宽限期内到齐，本桌启动"));
                }
            });
        }
    }

    public L12TournamentView StartTournamentRound(L12AccountView actor, string tournamentId, int roundNumber,
        long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentsManage);
            var round = RequireRound(row, roundNumber);
            if (round.Status != "checkin") throw new L12TournamentVersionConflictException("轮次不在签到阶段");
            return Mutate(actor, row, "round-start", round.Id, context, apply,
                working => StartTournamentRoundCore(working, roundNumber, DateTimeOffset.UtcNow, actor.Id));
        }
    }

    public L12TournamentView PauseTournamentRound(L12AccountView actor, string tournamentId, int roundNumber,
        L12TournamentPausePayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentsManage);
            var round = RequireRound(row, roundNumber);
            if (round.Status != "running") throw new L12TournamentVersionConflictException("轮次不在进行中");
            if (round.Paused == payload.Paused) throw new L12TournamentVersionConflictException("轮次暂停状态未变化");
            var reason = RequireText(payload.Reason, "暂停/恢复理由", 500);
            return Mutate(actor, row, payload.Paused ? "round-pause" : "round-resume", round.Id, context, apply,
                working =>
                {
                    var target = RequireRound(working, roundNumber);
                    var now = DateTimeOffset.UtcNow;
                    if (payload.Paused)
                    {
                        target.Paused = true;
                        target.PausedAt = now;
                    }
                    else
                    {
                        var seconds = target.PausedAt is null ? 0 : Math.Max(0, (int)(now - target.PausedAt.Value).TotalSeconds);
                        target.Paused = false;
                        target.PausedAt = null;
                        target.TotalPausedSeconds += seconds;
                        foreach (var match in target.Matches.Where(item => item.Deadline is not null && item.Status == "running"))
                            match.Deadline = match.Deadline!.Value.AddSeconds(seconds);
                        foreach (var match in target.Matches.Where(item => item.GraceDeadline is not null && item.Status == "waiting"))
                            match.GraceDeadline = match.GraceDeadline!.Value.AddSeconds(seconds);
                        if (working.OperationMode == "automated")
                            working.NextAutomaticActionAt = target.Matches
                                .Where(item => item.Status == "waiting" && item.GraceDeadline is not null)
                                .Select(item => item.GraceDeadline).Min();
                    }
                    target.Matches.FirstOrDefault()?.Rulings.Add(NewRuling(actor, target.Matches.First().Id,
                        payload.Paused ? "pause" : "resume", null, payload.Paused ? "paused" : "resumed", 0, reason));
                });
        }
    }

    public L12TournamentView ExtendTournamentMatch(L12AccountView actor, string tournamentId, string matchId,
        L12TournamentTimeExtensionPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentsManage);
            var (_, match) = RequireMatch(row, matchId);
            if (match.Status == "completed") throw new L12TournamentVersionConflictException("对局已完成");
            if (payload.Minutes is < 1 or > 60) throw new ArgumentException("单次补时必须为 1–60 分钟");
            var reason = RequireText(payload.Reason, "补时理由", 500);
            return Mutate(actor, row, "time-extension", matchId, context, apply, working =>
            {
                var (_, target) = RequireMatch(working, matchId);
                target.TimeExtensionMinutes += payload.Minutes;
                if (target.Deadline is not null) target.Deadline = target.Deadline.Value.AddMinutes(payload.Minutes);
                target.Rulings.Add(NewRuling(actor, matchId, "time-extension", null, "extended", payload.Minutes, reason));
                if (target.Status == "running")
                    working.RoomCommands.Add(new TournamentRoomCommandRow
                    {
                        Kind = "extend", MatchId = matchId, Reason = reason,
                    });
            });
        }
    }

    public L12TournamentView ApplyTournamentRuling(L12AccountView actor, string tournamentId, string matchId,
        L12TournamentRulingPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentRulingsWrite);
            var (matchRound, match) = RequireMatch(row, matchId);
            RequireIndependentMatchStaff(actor.Id, match);
            if (row.Status != "running" || row.Rounds[^1] != matchRound)
                throw new L12TournamentVersionConflictException("不能改写已归档或已有后续轮次的对局");
            var kind = payload.Kind.Trim().ToLowerInvariant();
            if (kind is not ("result" or "penalty" or "no-show"))
                throw new ArgumentException("裁决类型必须为 result、penalty 或 no-show");
            var reason = RequireText(payload.Reason, "裁决理由", 1000);
            ValidateRuling(matchRound, match, kind, payload.TargetAccountId, payload.Decision);
            return Mutate(actor, row, "ruling", matchId, context, apply, working =>
            {
                var (round, target) = RequireMatch(working, matchId);
                var decision = payload.Decision.Trim().ToLowerInvariant();
                target.Rulings.Add(NewRuling(actor, matchId, kind, payload.TargetAccountId, decision, 0, reason));
                if (kind is "result" or "no-show")
                {
                    target.Result = decision;
                    target.Status = "completed";
                    target.Events.Add(NewMatchEvent(kind, decision, null, actor.Id, reason));
                    RestoreAutomaticDropForRulingWinner(working, target);
                    FinalizeRoundIfComplete(working, round);
                    ResumeAutomationAfterManualResult(working, round, DateTimeOffset.UtcNow);
                }
            });
        }
    }

    // A table that has a live room is normally settled by playing it. The rehearsal gate adds
    // one way to end that game from the server side, but it deliberately writes no result here:
    // it queues a room command, the engine concludes the game, and the existing authoritative
    // write-back (RecordTournamentGameResult) remains the only writer of match.Result. That is
    // what keeps this from becoming a second result path beside staff rulings.
    public L12TournamentView ConcludeTournamentMatchByAuthority(L12AccountView actor, string tournamentId,
        string matchId, L12TournamentAuthorityConclusionPayload payload, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        if (!TournamentAuthorityConclusionEnabled())
            throw new L12TournamentScopeException(
                "按权威结算仅在演练环境开放（L12_TOURNAMENT_REHEARSAL_ACCOUNTS=1）");
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentRulingsWrite);
            var (_, match) = RequireMatch(row, matchId);
            RequireIndependentMatchStaff(actor.Id, match);
            var decision = payload.Decision.Trim().ToLowerInvariant();
            if (decision is not ("player-a" or "player-b"))
                throw new ArgumentException("按权威结算的胜方必须为 player-a 或 player-b");
            var reason = RequireText(payload.Reason, "权威结算理由", 1000);
            if (match.Status is not ("running" or "waiting"))
                throw new L12TournamentVersionConflictException("只有进行中或等待到齐的桌次可以按权威结算");
            return Mutate(actor, row, "authority-conclusion", matchId, context, apply, working =>
            {
                var target = RequireMatch(working, matchId).Match;
                target.Events.Add(NewMatchEvent("authority-conclusion-requested", decision, null, actor.Id, reason));
                working.RoomCommands.Add(new TournamentRoomCommandRow
                {
                    Kind = "conclude", MatchId = matchId, Decision = decision, Reason = reason,
                });
            });
        }
    }

    public L12TournamentView LinkTournamentMatch(L12AccountView actor, string tournamentId, string matchId,
        L12TournamentMatchReferencePayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentRulingsWrite);
            var (_, match) = RequireMatch(row, matchId);
            var reference = RequireText(payload.RecordedMatchId, "对局记录 ID", 128);
            if (!string.IsNullOrWhiteSpace(match.RecordedMatchId) && match.RecordedMatchId != reference)
                throw new L12TournamentVersionConflictException("该桌已绑定其他对局记录");
            return Mutate(actor, row, "match-reference", matchId, context, apply, working =>
                RequireMatch(working, matchId).Match.RecordedMatchId = reference);
        }
    }

    public L12TournamentView CompleteTournament(L12AccountView actor, string tournamentId, long expectedVersion,
        L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            if (row.Status != "running") throw new L12TournamentVersionConflictException("赛事未进行中");
            if (row.Rounds.Count == 0 || row.Rounds.Any(round => round.Status != "completed"))
                throw new L12TournamentVersionConflictException("仍有未完成轮次");
            if (row.Format is "swiss" or "league"
                && row.Rounds.Count(round => round.Stage == "swiss") < row.SwissRounds)
                throw new L12TournamentVersionConflictException("计划的瑞士轮尚未全部完成");
            if (row.Format == "swiss-cut" && !row.Rounds.Any(round => round.Stage == "elimination"))
                throw new L12TournamentVersionConflictException("尚未进入 cut 淘汰阶段");
            if (row.Format is "single" or "swiss-cut")
            {
                var elimination = row.Rounds.LastOrDefault(round => round.Stage == "elimination");
                if (elimination is null || elimination.Matches.Count != 1
                    || WinnerAccountId(elimination.Matches[0]) is null)
                    throw new L12TournamentVersionConflictException("淘汰树尚未产生最终冠军");
            }
            return Mutate(actor, row, "complete", tournamentId, context, apply,
                working => CompleteTournamentCore(working, DateTimeOffset.UtcNow));
        }
    }

    public L12TournamentView RequestTournamentRematch(L12AccountView actor, string tournamentId, string matchId,
        L12TournamentRematchPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(tournamentId, expectedVersion);
            RequireStaff(actor, row, L12Permission.TournamentRulingsWrite);
            var (round, match) = RequireMatch(row, matchId);
            RequireIndependentMatchStaff(actor.Id, match);
            if (row.Status != "running") throw new L12TournamentVersionConflictException("赛事未进行中");
            if (match.Status != "completed" || match.PlayerBAccountId is null)
                throw new L12TournamentVersionConflictException("只能对已完成的非轮空桌次发起重赛");
            if (row.Rounds.Any(item => item.Number > round.Number))
                throw new L12TournamentVersionConflictException("后续轮次已创建，不能回溯重赛");
            foreach (var accountId in new[] { match.PlayerAAccountId, match.PlayerBAccountId })
            {
                var participant = row.Participants.First(item => item.AccountId == accountId);
                if (participant.Removed || participant.Dropped && participant.AutomaticDropMatchId != match.Id)
                    throw new L12TournamentVersionConflictException("参赛者已另行退赛或被移出，不能生成无法进入房间的重赛");
            }
            var reason = RequireText(payload.Reason, "重赛理由", 1000);
            return Mutate(actor, row, "rematch", matchId, context, apply, working =>
            {
                var (targetRound, target) = RequireMatch(working, matchId);
                target.Events.Add(NewMatchEvent("rematch", target.Result, target.RecordedMatchId,
                    actor.Id, reason));
                target.ReplayNumber++;
                target.RoomCode = RandomCode(8);
                target.Status = "waiting";
                target.Result = null;
                target.RecordedMatchId = null;
                target.ReadyA = target.ReadyB = false;
                target.StartedAt = null;
                target.Deadline = null;
                target.GraceDeadline = null;
                targetRound.Status = "checkin";
                targetRound.Standings = [];
                targetRound.StandingsCapturedAt = null;
                if (targetRound.Stage == "swiss") working.FinalSwissStandings = [];
                foreach (var accountId in new[] { target.PlayerAAccountId, target.PlayerBAccountId })
                {
                    var participant = working.Participants.First(item => item.AccountId == accountId);
                    if (participant.AutomaticDropMatchId == target.Id)
                    {
                        participant.Dropped = false;
                        participant.AutomaticDropMatchId = null;
                    }
                    participant.CheckedIn = false;
                    participant.Eliminated = false;
                }
                if (working.OperationMode == "automated")
                {
                    working.AutomationStatus = "preparing-round";
                    working.AutomationAttentionReason = null;
                    working.NextAutomaticActionAt = DateTimeOffset.UtcNow.AddMinutes(working.IntermissionMinutes);
                }
            });
        }
    }

    private static void RestoreAutomaticDropForRulingWinner(TournamentRow tournament,
        TournamentMatchRow match)
    {
        var winnerId = WinnerAccountId(match);
        if (winnerId is null) return;
        var winner = tournament.Participants.First(item => item.AccountId == winnerId);
        if (winner.AutomaticDropMatchId != match.Id) return;
        winner.Dropped = false;
        winner.AutomaticDropMatchId = null;
    }

    public L12TournamentRoomAssignment TournamentRoomAssignment(string accountId, string tournamentId,
        string matchId, bool spectate)
    {
        if (Monitor.IsEntered(_gate))
            return ResolveStagedTournamentRoomAssignment(accountId, tournamentId, matchId, spectate);
        return ReadCommittedTournamentRoomAssignment(accountId, tournamentId, matchId, spectate);
    }

    internal L12TournamentRoomAssignment TournamentRoomAssignmentByRoom(string roomCode)
    {
        if (Monitor.IsEntered(_gate)) return ResolveStagedTournamentRoomAssignmentByRoom(roomCode);
        return ReadCommittedTournamentRoomAssignmentByRoom(roomCode);
    }

    internal L12TournamentRoomAccess TournamentRoomAccess(string accountId, string tournamentId,
        string matchId, bool spectate)
    {
        if (Monitor.IsEntered(_gate))
        {
            var assignment = ResolveStagedTournamentRoomAssignment(accountId, tournamentId, matchId, spectate);
            var viewer = AccountById(accountId) ?? throw new L12TournamentScopeException("账号不存在");
            var tournament = _data.Tournaments.First(item => item.Id == assignment.TournamentId);
            return new L12TournamentRoomAccess(assignment.TournamentId, assignment.TournamentCode,
                assignment.MatchId, assignment.RoomCode, assignment.CanPlay, assignment.CanSpectate,
                assignment.CanRefereeView, assignment.CanSpectate && !assignment.CanPlay
                    && CanDirectTournament(viewer.Role == "admin", tournament.OrganizerAccountId == accountId,
                        viewer.DirectorGranted, tournament.Visibility == "public"));
        }
        return ReadCommittedTournamentRoomAccess(accountId, tournamentId, matchId, spectate);
    }

    private L12TournamentRoomAssignment ResolveStagedTournamentRoomAssignment(string accountId,
        string tournamentId, string matchId, bool spectate)
    {
        var account = AccountById(accountId) ?? throw new L12TournamentScopeException("账号不存在");
        if (account.Disabled || account.Deleted) throw new L12TournamentScopeException("账号已禁用或删除");
        var tournament = _data.Tournaments.FirstOrDefault(item => item.Id == tournamentId
                || string.Equals(item.Code, tournamentId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("赛事不存在");
        var (round, match) = RequireMatch(tournament, matchId);
        if (tournament.Status != "running" || round.Status != "running" || match.Status != "running")
            throw new L12TournamentVersionConflictException("本桌赛事房间尚未启动或已结束");
        var canPlay = match.PlayerAAccountId == accountId || match.PlayerBAccountId == accountId;
        var canRefereeView = IsStaff(tournament, accountId)
            || CanGloballyAccessTournaments(ToView(account));
        var canSpectate = canRefereeView || tournament.Visibility == "public";
        if (spectate ? !canSpectate : !canPlay)
            throw new L12TournamentScopeException(spectate
                ? "该桌当前不可观战"
                : "仅本桌配对玩家可进入专属房间");
        if (canPlay)
        {
            var participant = tournament.Participants.First(item => item.AccountId == accountId);
            if (participant.Removed || participant.Dropped)
                throw new L12TournamentScopeException("参赛资格已失效，不能进入或恢复本桌");
        }
        var (playerA, playerB) = RequireTournamentRoomPlayers(tournament, match.PlayerAAccountId,
            match.PlayerADeckHash, match.PlayerBAccountId!, match.PlayerBDeckHash);
        var policy = StagedTournamentRoomPolicy(tournament);
        var roomTimeControl = TournamentRoomTimeControl(tournament, match);
        return new L12TournamentRoomAssignment(tournament.Id, tournament.Code, match.Id, match.RoomCode,
            playerA, playerB, policy, tournament.Rules.DisasterMode, tournament.Rules.Hash,
            roomTimeControl, match.Deadline, canPlay, canSpectate, match.Paused, match.PauseReason,
            canRefereeView);
    }

    private L12TournamentRoomAssignment ResolveStagedTournamentRoomAssignmentByRoom(string roomCode)
    {
        foreach (var tournament in _data.Tournaments)
        foreach (var round in tournament.Rounds)
        {
            var match = round.Matches.FirstOrDefault(item => string.Equals(item.RoomCode, roomCode,
                StringComparison.OrdinalIgnoreCase));
            if (match is null) continue;
            var (playerA, playerB) = RequireTournamentRoomPlayers(tournament, match.PlayerAAccountId,
                match.PlayerADeckHash, match.PlayerBAccountId!, match.PlayerBDeckHash);
            return new L12TournamentRoomAssignment(tournament.Id, tournament.Code, match.Id,
                match.RoomCode, playerA, playerB, StagedTournamentRoomPolicy(tournament),
                tournament.Rules.DisasterMode, tournament.Rules.Hash,
                TournamentRoomTimeControl(tournament, match), match.Deadline, false, false,
                match.Paused, match.PauseReason, false);
        }
        throw new KeyNotFoundException("赛事房间绑定不存在");
    }

    private L12OperationsPolicySnapshot StagedTournamentRoomPolicy(TournamentRow tournament)
        => ToPolicySnapshot(RequireOperationsConfig()) with
        {
            Version = tournament.Version,
            VersionId = $"tournament:{tournament.Id}:{tournament.Rules.Hash}",
            DisasterCardIds = tournament.Rules.DisasterCardIds.ToArray(),
            CardRestrictions = tournament.Rules.CardRestrictions.ToArray(),
            DefaultPresetDeckIds = [],
            DefaultRoomConfig = new L12DefaultRoomConfig("tournament", "disabled", "request",
                tournament.Rules.DisasterMode),
            MatchModes = [new L12MatchModeConfig("tournament", "赛事对局", true)],
            Maintenance = new L12MaintenanceConfig(false, string.Empty, null, null),
        };

    private static L12RankedTimeControlConfig TournamentRoomTimeControl(TournamentRow tournament,
        TournamentMatchRow match)
    {
        var timeControl = NormalizeRankedTimeControl(tournament.TimeControl);
        return !tournament.UsesLegacyRoundClock && match.TimeExtensionMinutes > 0
            ? timeControl with
            {
                TotalTimeSeconds = Math.Min(7200,
                    timeControl.TotalTimeSeconds + match.TimeExtensionMinutes * 60),
            }
            : timeControl;
    }

    public L12TournamentView RecordTournamentGameResult(string tournamentId, string matchId,
        string recordedMatchId, int winnerIndex)
    {
        using var deployment = EnterDeploymentMutation();
        lock (_gate)
        {
            var tournament = _data.Tournaments.FirstOrDefault(item => item.Id == tournamentId)
                ?? throw new KeyNotFoundException("赛事不存在");
            var (round, match) = RequireMatch(tournament, matchId);
            var reference = RequireText(recordedMatchId, "对局记录 ID", 128);
            var result = winnerIndex switch
            {
                0 => "player-a",
                1 => "player-b",
                _ => throw new ArgumentException("权威对局胜者索引无效"),
            };
            if (_data.Tournaments.SelectMany(item => item.Rounds).SelectMany(item => item.Matches)
                .Any(item => item.Id != match.Id && item.RecordedMatchId == reference))
                throw new L12TournamentVersionConflictException("该对局记录已绑定其他赛事桌次");
            var staffResolution = match.Status == "completed"
                && match.Rulings.Any(item => item.Kind is "result" or "no-show");
            if (match.Status == "completed" && match.RecordedMatchId == reference
                && (match.Result == result || staffResolution))
                return ToView(tournament, ToView(AccountById(tournament.OrganizerAccountId)!));
            if (match.Status == "completed" && string.IsNullOrWhiteSpace(match.RecordedMatchId)
                && staffResolution)
            {
                // 工作人员裁决可能早于已在运行的房间结束。保留裁决赛果，
                // 但绑定真实对局记录，使房间恢复不会永久停留在待回写状态。
                match.RecordedMatchId = reference;
                match.Events.Add(NewMatchEvent("game-result-after-ruling", result, reference, "game-engine",
                    "对局在工作人员裁决后结束；保留裁决赛果并绑定对局记录"));
                if (tournament.SwissRankingVersion == 1 && tournament.Status == "running" &&
                    tournament.Rounds.LastOrDefault() == round && round.Stage == "swiss" &&
                    round.Status == "completed" && round.Standings.Count == 0)
                {
                    FinalizeRoundIfComplete(tournament, round);
                    if (round.Standings.Count > 0) ResumeAutomationAfterClosedCases(tournament, DateTimeOffset.UtcNow);
                }
                tournament.Version++;
                tournament.UpdatedAt = DateTimeOffset.UtcNow;
                SaveFrom(SaveEntry.Tournament);
                return ToView(tournament, ToView(AccountById(tournament.OrganizerAccountId)!));
            }
            if (match.Status != "running")
                throw new L12TournamentVersionConflictException("本桌不在可回写赛果的进行状态");
            if (!string.IsNullOrWhiteSpace(match.RecordedMatchId) && match.RecordedMatchId != reference)
                throw new L12TournamentVersionConflictException("本桌已绑定其他对局记录，不能覆盖权威记录");
            match.RecordedMatchId = reference;
            match.Result = result;
            match.Status = "completed";
            match.Events.Add(NewMatchEvent("game-result", result, reference, "game-engine",
                "由赛事专属房间权威回写赛果"));
            FinalizeRoundIfComplete(tournament, round);
            tournament.Version++;
            tournament.UpdatedAt = DateTimeOffset.UtcNow;
            SaveFrom(SaveEntry.Tournament);
            return ToView(tournament, ToView(AccountById(tournament.OrganizerAccountId)!));
        }
    }

    private (TournamentParticipantRow Participant, AccountRow Account, NormalizedDeckPayload Payload)
        PrepareTournamentRoomPlayer(TournamentRow tournament, string accountId,
        string? expectedDeckHash, ref long expansionTotal)
    {
        var participant = tournament.Participants.FirstOrDefault(item => item.AccountId == accountId)
            ?? throw new L12TournamentVersionConflictException("赛事房间玩家不在报名快照中");
        if (participant.Dropped || participant.Eliminated)
            throw new L12TournamentVersionConflictException("该玩家已退赛或被淘汰");
        if (string.IsNullOrWhiteSpace(participant.Deck.MasterId))
            throw new L12TournamentVersionConflictException("该报名使用旧版牌库快照，需在开赛前重新选择账号牌库");
        if (!string.Equals(participant.Deck.Hash, expectedDeckHash, StringComparison.Ordinal))
            throw new L12TournamentVersionConflictException("桌次绑定的牌库快照与报名快照不一致");
        var account = AccountById(accountId) ?? throw new L12TournamentVersionConflictException("参赛账号不存在");
        var payload = ReadTournamentDeckPayload(participant.Deck);
        CheckOnlineDeckExpansionBudget(payload, null, ref expansionTotal);
        if (CountRecoveryCards(ReadRecoveryCardCounts(payload.MainJson)) == 0
            || CountRecoveryCards(ReadRecoveryCardCounts(payload.MoraleJson)) == 0)
            throw new L12TournamentVersionConflictException("该报名使用旧版牌库快照，需在开赛前重新选择账号牌库");
        return (participant, account, payload);
    }

    private (L12TournamentRoomPlayer PlayerA, L12TournamentRoomPlayer PlayerB) RequireTournamentRoomPlayers(
        TournamentRow tournament, string accountA, string? expectedHashA, string accountB, string? expectedHashB)
    {
        var total = 0L;
        var first = PrepareTournamentRoomPlayer(tournament, accountA, expectedHashA, ref total);
        var second = PrepareTournamentRoomPlayer(tournament, accountB, expectedHashB, ref total);
        return (MaterializeTournamentRoomPlayer(first), MaterializeTournamentRoomPlayer(second));
    }

    private L12TournamentRoomPlayer MaterializeTournamentRoomPlayer(
        (TournamentParticipantRow Participant, AccountRow Account, NormalizedDeckPayload Payload) prepared)
    {
        var participant = prepared.Participant;
        var account = prepared.Account;
        var payload = ExpandRuntimeDeckPayload(prepared.Payload);
        return new L12TournamentRoomPlayer(participant.AccountId, PublicUsername(account), new L12PresetDeckDefinition
        {
            Name = participant.Deck.Name,
            MasterId = participant.Deck.MasterId,
            CardIds = [.. payload.MainCards],
            MoraleIds = [.. payload.MoraleCards],
            SpecialIds = [.. payload.SpecialCards],
            AlternateArtSelections = new Dictionary<string, string>(participant.Deck.AlternateArtSelections, StringComparer.OrdinalIgnoreCase),
            PublicationId = participant.Deck.PublicationId,
            PublicationVersion = participant.Deck.PublicationVersion,
        }, participant.Deck.Hash);
    }

    internal long? AdminCommandResourceVersion(string type, string scope)
    {
        lock (_gate)
        {
            if (type.StartsWith("account.", StringComparison.Ordinal))
            {
                const string prefix = "account:";
                if (!scope.StartsWith(prefix, StringComparison.Ordinal)) return null;
                var accountId = scope[prefix.Length..].Split('/', 2)[0];
                return _data.Accounts.FirstOrDefault(row => row.Id == accountId)?.PermissionVersion;
            }
            if (type.StartsWith("operations.config.", StringComparison.Ordinal))
                return _data.OperationsConfig?.Version ?? 1;
            if (type.StartsWith("release.", StringComparison.Ordinal))
            {
                var environment = ReleaseEnvironmentFromScope(scope);
                return environment is null ? Version : ReleaseEnvironmentVersion(environment);
            }
            if (type.StartsWith("rule-item.", StringComparison.Ordinal)
                || type == "content.draft.save"
                && (scope.StartsWith("content:rules.center", StringComparison.Ordinal)
                    || scope.StartsWith("content:rules.rulings", StringComparison.Ordinal)))
            {
                const string prefix = "content:";
                if (!scope.StartsWith(prefix, StringComparison.Ordinal)) return null;
                var key = scope[prefix.Length..].Split('/', 2)[0];
                return _data.ContentEntries.FirstOrDefault(row =>
                    string.Equals(row.Key, key, StringComparison.OrdinalIgnoreCase))?.Version ?? 0;
            }
            if (!type.StartsWith("tournament.", StringComparison.Ordinal)) return Version;
            var tournamentId = TournamentIdFromScope(scope);
            if (tournamentId is null) return Version;
            return _data.Tournaments.FirstOrDefault(row => row.Id == tournamentId)?.Version;
        }
    }

    // Called only for a successful registration -> running transition, inside the
    // save transaction. Planning, previews, hydration and later rounds never draw.
    private static void FreezeSwissTieSeed(TournamentRow row)
    {
        if (row.SwissTieVersion == L12SwissTieBreaker.Version && row.SwissTieSeed is null)
            row.SwissTieSeed = Convert.ToHexString(RandomNumberGenerator.GetBytes(L12SwissTieBreaker.SeedBytes));
    }

    private L12TournamentView Mutate(L12AccountView actor, TournamentRow row, string action, string target,
        L12AdminAuditContext context, bool apply, Action<TournamentRow> mutation)
    {
        if (apply && _adminTransactionDepth == 0)
            return ExecuteAdminTransaction(() => Mutate(actor, row, action, target, context, true, mutation));
        using var deployment = apply ? EnterDeploymentMutation(action is
            "start" or "round-create" or "round-start" or "rematch" or "check-in" or "swiss-close" or "supplement-join" or "supplement-open") : null;
        // 先在副本上完成全部校验与编排。配对等操作抛错时，
        // 不得在内存中留下半完成状态，即使 Save 尚未执行也一样。
        var working = CloneTournament(row);
        CaptureDueTournamentCheckInStart(working, DateTimeOffset.UtcNow);
        mutation(working);
        working.Version++;
        working.UpdatedAt = DateTimeOffset.UtcNow;
        if (!apply) return ToView(working, actor);
        var index = _data.Tournaments.FindIndex(item => item.Id == row.Id);
        if (index < 0) throw new KeyNotFoundException("赛事不存在");
        if (action == "start") FreezeSwissTieSeed(working);
        ApplyTournamentReputationTransition(actor, row, working, action, target, context, working.UpdatedAt);
        _data.Tournaments[index] = working;
        AddAdminAudit(actor, "tournament", action, target, (working.Version - 1).ToString(),
            working.Version.ToString(), context.Reason, context);
        SaveFrom(SaveEntry.Tournament);
        return ToView(working, actor) with { KeyNotice = CreateKeyNotice(row, working, action) };
    }

    private static L12TournamentKeyNotice? CreateKeyNotice(TournamentRow before, TournamentRow after, string action)
    {
        var kind = action switch
        {
            "announcement" when !string.IsNullOrWhiteSpace(after.Announcement)
                && !string.Equals(before.Announcement, after.Announcement, StringComparison.Ordinal) => "announcement",
            "postpone" when before.StartAt != after.StartAt => "postpone",
            "cancel" when before.Status != "canceled" && after.Status == "canceled" => "cancel",
            "start" when before.Status != "running" && after.Status == "running" => "pairings",
            "round-create" or "swiss-close" when after.Rounds.Count > before.Rounds.Count => "pairings",
            _ => null,
        };
        if (kind is null) return null;
        var recipients = after.Participants.Where(item => !item.Dropped && !item.Removed)
            .Select(item => item.AccountId).Concat(after.RefereeAccountIds).Append(after.OrganizerAccountId)
            .Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return new L12TournamentKeyNotice($"{after.Id}:{after.Version}:{kind}", kind, after.Code, after.Name, recipients);
    }

    private TournamentRow NewTournament(L12AccountView actor, L12TournamentCreatePayload payload)
    {
        var name = RequireText(payload.Name, "赛事名称", 100);
        var format = Allowed(payload.Format, "赛制", "single", "swiss", "swiss-cut", "league");
        var visibility = Allowed(payload.Visibility, "可见性", "public", "code");
        var registrationVisibility = Allowed(payload.RegistrationVisibility, "报名名单可见性", "public", "staff");
        var operationMode = Allowed(payload.OperationMode, "运行方式", "managed", "automated");
        if (payload.RegistrationOpensAt is { } opensAt && payload.RegistrationClosesAt is { } closesAt && opensAt >= closesAt)
            throw new ArgumentException("报名开放时间必须早于截止时间");
        if (payload.MaxPlayers is < 2 or > 256) throw new ArgumentException("赛事人数必须为 2–256");
        if (payload.CheckInMinutes is < 1 or > 60) throw new ArgumentException("签到时限必须为 1–60 分钟");
        if (payload.LateGraceMinutes is < 0 or > 60) throw new ArgumentException("迟到宽限期必须为 0–60 分钟");
        if (payload.IntermissionMinutes is < 0 or > 60) throw new ArgumentException("轮间准备时间必须为 0–60 分钟");
        if (operationMode == "automated" && payload.StartAt is null)
            throw new ArgumentException("自动运行赛事必须设置计划开赛时间");
        if (format is "swiss" or "swiss-cut" && payload.SwissRounds is < 1 or > 20)
            throw new ArgumentException("瑞士轮数必须为 1–20");
        if (format == "swiss-cut" && (payload.CutSize is null || payload.CutSize is < 2
                || payload.CutSize > payload.MaxPlayers))
            throw new ArgumentException("瑞士 cut 人数必须为 2 至赛事人数上限");
        if (format != "swiss-cut" && payload.CutSize is not null)
            throw new ArgumentException("仅瑞士 cut 赛制可设置 cut 人数");
        var policy = ToPolicySnapshot(RequireOperationsConfig());
        var timeControl = NormalizeRankedTimeControl(payload.TimeControl ?? RankedTimeControl());
        var rules = RulesSnapshot(payload.Ruleset, payload.DisasterMode, payload.BanList,
            payload.DeckVisibility, payload.DisasterCardIds ?? policy.DisasterCardIds,
            payload.CardRestrictions ?? policy.CardRestrictions);
        var ruleContent = GetContentEntry("rules.center");
        rules.RuleContentVersionId = ruleContent.PublishedVersionId;
        rules.RuleContentHash = Hash(GetContent("rules.center"));
        var now = DateTimeOffset.UtcNow;
        return new TournamentRow
        {
            Code = UniqueTournamentCode(),
            Name = name,
            OrganizerAccountId = actor.Id,
            RefereeAccountIds = [.. NormalizeReferees(actor.Id, payload.RefereeAccountIds ?? [])],
            Format = format,
            Visibility = visibility,
            MaxPlayers = payload.MaxPlayers,
            StartAt = payload.StartAt,
            RegistrationOpensAt = payload.RegistrationOpensAt?.ToUniversalTime(),
            RegistrationClosesAt = payload.RegistrationClosesAt?.ToUniversalTime(),
            Description = OptionalText(payload.Description, 2000),
            Rules = rules,
            RoundMinutes = payload.RoundMinutes,
            CheckInMinutes = payload.CheckInMinutes,
            TimeControl = timeControl,
            UsesLegacyRoundClock = false,
            SwissRounds = format is "single" ? 0 : payload.SwissRounds,
            CutSize = format == "swiss-cut" ? payload.CutSize : null,
            RegistrationVisibility = registrationVisibility,
            LateGraceMinutes = payload.LateGraceMinutes,
            OperationMode = operationMode,
            IntermissionMinutes = payload.IntermissionMinutes,
            AutomationStatus = operationMode == "automated" ? "scheduled" : "disabled",
            NextAutomaticActionAt = operationMode == "automated"
                ? payload.StartAt!.Value.AddMinutes(-payload.CheckInMinutes) : null,
            Participants = [],
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private TournamentRow ConvertLegacyTournament(L12AccountView actor, L12LegacyTournamentInput input)
    {
        var create = new L12TournamentCreatePayload(input.Name, input.Format ?? "swiss",
            input.Visibility ?? "public", input.MaxPlayers is >= 2 and <= 256 ? input.MaxPlayers : 16,
            input.StartAt, input.Ruleset ?? "现行规则", input.Description ?? string.Empty,
            input.DeckVisibility ?? "after", input.DisasterMode ?? "season", input.BanList ?? string.Empty,
            input.RoundMinutes is >= 5 and <= 240 ? input.RoundMinutes : 50,
            input.CheckInMinutes is >= 1 and <= 60 ? input.CheckInMinutes : 5,
            ResolveLegacyReferees(input.Referees));
        var row = NewTournament(actor, create);
        row.LegacySourceId = input.Id.Trim();
        row.Code = ValidLegacyCode(input.Code) && !_data.Tournaments.Any(item => item.Code == input.Code)
            ? input.Code!.ToUpperInvariant() : UniqueTournamentCode();
        row.Status = AllowedOrDefault(input.Status, "registration", "registration", "running", "completed");
        row.UsesLegacyRoundClock = row.Status != "registration";
        row.CreatedAt = input.CreatedAt ?? DateTimeOffset.UtcNow;
        row.UpdatedAt = input.UpdatedAt ?? row.CreatedAt;
        row.CompletedAt = row.Status == "completed" ? input.CompletedAt ?? row.UpdatedAt : null;
        row.Participants.Clear();
        foreach (var person in input.Participants ?? [])
        {
            var account = _data.Accounts.FirstOrDefault(item => string.Equals(item.Username, person.Name,
                StringComparison.OrdinalIgnoreCase));
            if (account is null || row.Participants.Any(item => item.AccountId == account.Id)) continue;
            row.Participants.Add(new TournamentParticipantRow
            {
                AccountId = account.Id,
                CheckedIn = person.CheckedIn,
                Dropped = person.Dropped,
                Deck = DeckSnapshot(person.DeckName ?? string.Empty, person.DeckCode ?? string.Empty),
            });
        }
        if (row.Participants.Count > row.MaxPlayers) row.Participants = row.Participants.Take(row.MaxPlayers).ToList();
        row.Rounds = ConvertLegacyRounds(actor, row, input.Rounds ?? []);
        if (row.Status != "registration")
            foreach (var participant in row.Participants)
            {
                participant.Deck.LockedAt ??= row.UpdatedAt;
                if (!string.IsNullOrWhiteSpace(participant.Deck.Hash))
                    participant.TournamentCheckedInAt ??= participant.Deck.LockedAt;
            }
        return row;
    }

    private List<TournamentRoundRow> ConvertLegacyRounds(L12AccountView actor, TournamentRow tournament,
        IReadOnlyList<L12LegacyTournamentRoundInput> rounds)
    {
        if (rounds.Count > 100) throw new ArgumentException("旧赛事轮次超过100轮上限");
        var result = new List<TournamentRoundRow>();
        foreach (var source in rounds.OrderBy(item => item.Number))
        {
            if (source.Number < 1 || result.Any(item => item.Number == source.Number)) continue;
            var round = new TournamentRoundRow
            {
                Number = source.Number,
                Status = AllowedOrDefault(source.Status, "checkin", "pending", "checkin", "running", "completed"),
                Paused = source.Paused,
                StartedAt = source.StartedAt,
            };
            foreach (var legacyMatch in source.Matches ?? [])
            {
                var a = AccountIdByUsername(legacyMatch.PlayerA);
                var b = legacyMatch.PlayerB == "轮空" ? null : AccountIdByUsername(legacyMatch.PlayerB);
                if (a is null || b is null && legacyMatch.PlayerB != "轮空") continue;
                var match = new TournamentMatchRow
                {
                    Id = string.IsNullOrWhiteSpace(legacyMatch.Id) ? Guid.NewGuid().ToString("N") : legacyMatch.Id.Trim(),
                    Table = Math.Max(1, legacyMatch.Table),
                    PlayerAAccountId = a,
                    PlayerBAccountId = b,
                    RoomCode = ValidRoomCode(legacyMatch.RoomCode) ? legacyMatch.RoomCode!.ToUpperInvariant() : RandomCode(8),
                    ReadyA = legacyMatch.ReadyA,
                    ReadyB = b is null || legacyMatch.ReadyB,
                    Status = AllowedOrDefault(legacyMatch.Status, b is null ? "completed" : "waiting",
                        "waiting", "running", "completed"),
                    Result = OptionalText(legacyMatch.Result, 500),
                    TimeExtensionMinutes = Math.Clamp(legacyMatch.TimeExtension, 0, 1440),
                    StartedAt = legacyMatch.StartedAt,
                    Deadline = legacyMatch.Deadline,
                };
                if (!string.IsNullOrWhiteSpace(legacyMatch.Ruling))
                    match.Rulings.Add(NewRuling(actor, match.Id, "legacy-note", null, "imported", 0,
                        OptionalText(legacyMatch.Ruling, 1000)));
                round.Matches.Add(match);
            }
            result.Add(round);
        }
        return result;
    }

    private TournamentRoundRow CreateInitialEliminationRound(TournamentRow tournament,
        IReadOnlyList<TournamentParticipantRow> seededParticipants, int number)
    {
        if (seededParticipants.Count < 2) throw new L12TournamentPairingException("淘汰赛至少需要两名选手");
        var bracketSize = 1;
        while (bracketSize < seededParticipants.Count) bracketSize *= 2;
        var seedSlots = EliminationSeedSlots(bracketSize);
        var bySeed = seededParticipants.Select((participant, index) => (participant, seed: index + 1))
            .ToDictionary(item => item.seed, item => item.participant);
        var round = new TournamentRoundRow { Number = number, Stage = "elimination" };
        for (var slot = 0; slot < seedSlots.Count; slot += 2)
        {
            bySeed.TryGetValue(seedSlots[slot], out var first);
            bySeed.TryGetValue(seedSlots[slot + 1], out var second);
            if (first is null && second is null) continue;
            if (first is null) (first, second) = (second, first);
            var match = NewTournamentMatch(tournament, first!, second, round.Matches.Count + 1, []);
            if (second is null)
                match.Events.Add(NewMatchEvent("bracket-bye", "bye", null, "system", "淘汰树空缺席位，该种子直接晋级"));
            round.Matches.Add(match);
        }
        if (round.Matches.All(match => match.Status == "completed")) round.Status = "completed";
        return round;
    }

    private TournamentRoundRow CreateNextEliminationRound(TournamentRow tournament,
        TournamentRoundRow previous, int number)
    {
        if (previous.Matches.Count <= 1)
            throw new L12TournamentPairingException("淘汰赛已产生最终冠军，不能再创建轮次");
        var winners = previous.Matches.OrderBy(match => match.Table).Select(match =>
        {
            var accountId = WinnerAccountId(match)
                ?? throw new L12TournamentPairingException("上轮淘汰赛存在无法晋级的赛果");
            var participant = tournament.Participants.First(item => item.AccountId == accountId);
            return (Participant: participant.Dropped ? null : participant, MatchId: match.Id);
        }).ToArray();
        var round = new TournamentRoundRow { Number = number, Stage = "elimination" };
        for (var index = 0; index < winners.Length; index += 2)
        {
            if (index + 1 >= winners.Length)
                throw new L12TournamentPairingException("淘汰树上轮晋级数量无效");
            var first = winners[index].Participant;
            var second = winners[index + 1].Participant;
            if (first is null && second is null) continue;
            if (first is null) (first, second) = (second, first);
            var match = NewTournamentMatch(tournament, first!, second, round.Matches.Count + 1,
                [winners[index].MatchId, winners[index + 1].MatchId]);
            if (second is null)
                match.Events.Add(NewMatchEvent("bracket-drop-bye", "bye", null, "system",
                    "对侧上轮胜者已退赛，本分支轮空晋级"));
            round.Matches.Add(match);
        }
        if (round.Matches.Count == 0)
            throw new L12TournamentPairingException("上轮胜者均已退赛，未创建淘汰轮");
        if (round.Matches.All(match => match.Status == "completed")) round.Status = "completed";
        return round;
    }

    private static IReadOnlyList<int> EliminationSeedSlots(int size)
    {
        var slots = new List<int> { 1, 2 };
        for (var bracket = 4; bracket <= size; bracket *= 2)
        {
            var next = new List<int>(bracket);
            foreach (var seed in slots)
            {
                next.Add(seed);
                next.Add(bracket + 1 - seed);
            }
            slots = next;
        }
        return slots;
    }

    private static TournamentMatchRow NewTournamentMatch(TournamentRow tournament,
        TournamentParticipantRow first, TournamentParticipantRow? second, int table,
        IReadOnlyList<string> sourceMatchIds)
        => new()
        {
            Table = table,
            PlayerAAccountId = first.AccountId,
            PlayerBAccountId = second?.AccountId,
            RoomCode = RandomCode(8),
            ReadyB = second is null,
            Status = second is null ? "completed" : "waiting",
            Result = second is null ? "bye" : null,
            SourceMatchIds = [.. sourceMatchIds],
            RulesHash = tournament.Rules.Hash,
            PlayerADeckHash = first.Deck.Hash,
            PlayerBDeckHash = second?.Deck.Hash,
        };

    private static List<TournamentStandingRow> ComputeStandings(TournamentRow tournament, int roundNumber)
    {
        var accounts = tournament.Participants.ToDictionary(item => item.AccountId, StringComparer.Ordinal);
        var wins = accounts.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var losses = accounts.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var draws = accounts.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var byes = accounts.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var opponents = accounts.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        var matches = tournament.Rounds.Where(round => round.Stage == "swiss" && round.Number <= roundNumber)
            .SelectMany(round => round.Matches).Where(match => match.Status == "completed").ToArray();
        foreach (var match in matches)
        {
            if (!wins.ContainsKey(match.PlayerAAccountId)) continue;
            if (match.PlayerBAccountId is null)
            {
                if (match.Result == "bye") { wins[match.PlayerAAccountId]++; byes[match.PlayerAAccountId]++; }
                continue;
            }
            if (!wins.ContainsKey(match.PlayerBAccountId)) continue;
            opponents[match.PlayerAAccountId].Add(match.PlayerBAccountId);
            opponents[match.PlayerBAccountId].Add(match.PlayerAAccountId);
            switch (match.Result)
            {
                case "player-a": case "no-show-b":
                    wins[match.PlayerAAccountId]++; losses[match.PlayerBAccountId]++;
                    break;
                case "player-b": case "no-show-a":
                    wins[match.PlayerBAccountId]++; losses[match.PlayerAAccountId]++;
                    break;
                case "draw":
                    draws[match.PlayerAAccountId]++; draws[match.PlayerBAccountId]++;
                    break;
            }
        }
        var opponentScores = accounts.Keys.ToDictionary(id => id,
            id => opponents[id].Sum(opponent => wins[opponent]), StringComparer.Ordinal);
        var opponentOpponentScores = accounts.Keys.ToDictionary(id => id,
            id => opponents[id].Sum(opponent => opponentScores[opponent]), StringComparer.Ordinal);
        var result = accounts.Values.Select(participant => new TournamentStandingRow
        {
            RoundNumber = roundNumber,
            AccountId = participant.AccountId,
            Wins = wins[participant.AccountId],
            Losses = losses[participant.AccountId],
            Draws = draws[participant.AccountId],
            Byes = byes[participant.AccountId],
            OpponentScore = opponentScores[participant.AccountId],
            OpponentsOpponentScore = opponentOpponentScores[participant.AccountId],
            Seed = participant.Seed,
        }).ToList();
        if (tournament.SwissRankingVersion is not null)
            return OfficialSwissOrder(tournament, roundNumber, result);
        result.Sort((first, second) => CompareStanding(tournament, matches, first, second));
        for (var index = 0; index < result.Count; index++) result[index].Rank = index + 1;
        return result;
    }

    private static int CompareStanding(TournamentRow tournament, IReadOnlyList<TournamentMatchRow> matches,
        TournamentStandingRow first, TournamentStandingRow second)
    {
        var value = second.Wins.CompareTo(first.Wins);
        if (value != 0) return value;
        value = second.OpponentScore.CompareTo(first.OpponentScore);
        if (value != 0) return value;
        value = second.OpponentsOpponentScore.CompareTo(first.OpponentsOpponentScore);
        if (value != 0) return value;
        var direct = matches.LastOrDefault(match => match.PlayerBAccountId is not null
            && (match.PlayerAAccountId == first.AccountId && match.PlayerBAccountId == second.AccountId
                || match.PlayerAAccountId == second.AccountId && match.PlayerBAccountId == first.AccountId));
        var winner = direct is null ? null : WinnerAccountId(direct);
        if (winner == first.AccountId) return -1;
        if (winner == second.AccountId) return 1;
        value = first.Seed.CompareTo(second.Seed);
        return value != 0 ? value : string.CompareOrdinal(first.AccountId, second.AccountId);
    }

    private static void FinalizeRoundIfComplete(TournamentRow tournament, TournamentRoundRow round)
    {
        if (!round.Matches.All(match => match.Status == "completed")) return;
        round.Status = "completed";
        round.Paused = false;
        round.PausedAt = null;
        if (round.Stage == "swiss")
        {
            round.Standings = ComputeStandings(tournament, round.Number);
            if (tournament.SwissRankingVersion is not null && round.Standings.Count == 0)
            {
                round.StandingsCapturedAt = null;
                tournament.FinalSwissStandings = [];
                return;
            }
            round.StandingsCapturedAt ??= DateTimeOffset.UtcNow;
            if (tournament.Format is "swiss" or "swiss-cut" && round.Number >= tournament.SwissRounds)
                tournament.FinalSwissStandings = round.Standings.Select(CloneStanding).ToList();
            return;
        }
        foreach (var match in round.Matches)
        {
            var winner = WinnerAccountId(match);
            foreach (var accountId in new[] { match.PlayerAAccountId, match.PlayerBAccountId }
                         .Where(id => id is not null && id != winner))
            {
                var participant = tournament.Participants.FirstOrDefault(item => item.AccountId == accountId);
                if (participant is not null) participant.Eliminated = true;
            }
        }
    }

    private static TournamentStandingRow CloneStanding(TournamentStandingRow row)
        => new()
        {
            RoundNumber = row.RoundNumber, Rank = row.Rank, AccountId = row.AccountId, Wins = row.Wins,
            Losses = row.Losses, Draws = row.Draws, Byes = row.Byes, OpponentScore = row.OpponentScore,
            OpponentsOpponentScore = row.OpponentsOpponentScore, Seed = row.Seed,
        };

    private static string? WinnerAccountId(TournamentMatchRow match)
        => match.Result switch
        {
            "bye" or "player-a" or "no-show-b" => match.PlayerAAccountId,
            "player-b" or "no-show-a" => match.PlayerBAccountId,
            _ => null,
        };


    private NormalizedDeckPayload ReadTournamentDeckPayload(TournamentDeckSnapshotRow deck)
        => ReadExportDeckPayload(_data, deck.MasterId, deck.PayloadHash,
            deck.CardIds, deck.MoraleIds, deck.SpecialIds);

    private IEnumerable<NormalizedDeckPayload> VisibleTournamentDeckPayloads(TournamentRow row, L12AccountView viewer)
    {
        var configuredStaff = IsConfiguredStaff(row, viewer.Id) || CanGloballyAccessTournaments(viewer);
        var restricted = row.RegistrationVisibility == "staff" && !configuredStaff;
        var allDecks = configuredStaff || row.Rules.DeckVisibility == "always"
            || row.Rules.DeckVisibility == "after" && row.Status == "completed";
        foreach (var item in row.Participants)
        {
            if (restricted && item.AccountId != viewer.Id) continue;
            if (!allDecks && item.AccountId != viewer.Id) continue;
            if (string.IsNullOrWhiteSpace(item.Deck.Hash) || string.IsNullOrWhiteSpace(item.Deck.MasterId)) continue;
            yield return ReadTournamentDeckPayload(item.Deck);
        }
    }

    private static bool IsRegistrationWindowOpen(DateTimeOffset? opensAt, DateTimeOffset? closesAt, DateTimeOffset now)
        => (opensAt is null || now >= opensAt) && (closesAt is null || now < closesAt);

    private static bool IsRegistrationAvailable(TournamentRow row, DateTimeOffset now)
        => row.Status == "registration" && row.RegistrationOpen && row.Supplement is null
            && row.Participants.Count(p => !p.Removed && !p.Dropped && !p.Waitlisted) < row.MaxPlayers
            && IsRegistrationWindowOpen(row.RegistrationOpensAt, row.RegistrationClosesAt, now);
    private L12TournamentView ToView(TournamentRow row, L12AccountView viewer, bool includeAnnouncement = true,
        // Command replies are persisted for idempotency. Only explicit reads request derived results.
        bool includeFinish = false)
    {
        var organizer = _data.Accounts.FirstOrDefault(item => item.Id == row.OrganizerAccountId);
        var staff = row.RefereeAccountIds.Select(AccountById).Where(item => item is not null)
            .Select(item => new L12TournamentStaffView(item!.Id, PublicUsername(item))).ToArray();
        var configuredStaff = IsConfiguredStaff(row, viewer.Id) || CanGloballyAccessTournaments(viewer);
        var participantIdentitiesRestricted = row.RegistrationVisibility == "staff" && !configuredStaff;
        var canViewAllDecks = configuredStaff || row.Rules.DeckVisibility == "always"
            || row.Rules.DeckVisibility == "after" && row.Status == "completed";
        var visibleParticipantRows = participantIdentitiesRestricted
            ? row.Participants.Where(item => item.AccountId == viewer.Id)
            : row.Participants.AsEnumerable();
        visibleParticipantRows = visibleParticipantRows.ToArray();
        var finishes = includeFinish
            ? TournamentFinishes(row, participantIdentitiesRestricted ? viewer.Id : null) : null;
        PreflightOnlineDeckProjection(VisibleTournamentDeckPayloads(row, viewer));
        var participants = visibleParticipantRows.Select(item =>
        {
            var account = AccountById(item.AccountId);
            var canViewDeck = canViewAllDecks || item.AccountId == viewer.Id;
            L12TournamentDeckSnapshotView? deck = null;
            if (canViewDeck && !string.IsNullOrWhiteSpace(item.Deck.Hash))
            {
                var payload = string.IsNullOrWhiteSpace(item.Deck.MasterId) ? null
                    : ExpandRuntimeDeckPayload(ReadTournamentDeckPayload(item.Deck));
                deck = new L12TournamentDeckSnapshotView(item.Deck.Name, item.Deck.Code, item.Deck.Hash,
                    item.Deck.SubmittedAt, item.Deck.LockedAt, item.Deck.MasterId, payload?.MainCards ?? [],
                    payload?.MoraleCards ?? [], payload?.SpecialCards ?? []);
            }
            var banned = row.RegistrationBans.Any(ban => ban.AccountId == item.AccountId && ban.LiftedAt is null);
            var canViewParticipantModeration = configuredStaff || item.AccountId == viewer.Id;
            return new L12TournamentParticipantView(item.AccountId, account is null ? "已删除账号" : PublicUsername(account),
                item.CheckedIn, item.Dropped, item.Eliminated, item.Removed,
                canViewParticipantModeration && banned,
                canViewParticipantModeration ? item.RemovalReason : null,
                item.TournamentCheckedInAt, item.Seed, deck, item.Waitlisted,
                item.WaitlistPosition, item.PromotedAt, finishes?.GetValueOrDefault(item.AccountId),
                item.AccountId == viewer.Id && (item.AwardPublished || CanShareAward(row, item, finishes?.GetValueOrDefault(item.AccountId)))
                    ? item.AwardPublished : null);
        }).ToArray();
        var bracket = row.Rounds.Where(round => round.Stage == "elimination")
            .Select((round, index) => new L12TournamentBracketRoundView(index + 1,
                round.Matches.Where(match => !participantIdentitiesRestricted
                        || match.PlayerAAccountId == viewer.Id || match.PlayerBAccountId == viewer.Id)
                    .OrderBy(match => match.Table).Select(match =>
                {
                    var a = AccountById(match.PlayerAAccountId);
                    var b = match.PlayerBAccountId is null ? null : AccountById(match.PlayerBAccountId);
                    return new L12TournamentBracketMatchView(match.Id, match.Table, match.PlayerAAccountId,
                        a is null ? "已删除账号" : PublicUsername(a), match.PlayerBAccountId,
                        b is null ? "轮空" : PublicUsername(b), match.Result, match.SourceMatchIds.ToArray());
                }).ToArray())).ToArray();
        var counts = new L12TournamentCountsView(
            row.Participants.Count(item => !item.Removed && !item.Dropped && !item.Waitlisted),
            row.Participants.Count(item => !item.Removed && !item.Dropped && !item.Waitlisted
                && item.TournamentCheckedInAt is null),
            row.Participants.Count(item => !item.Removed && !item.Dropped && !item.Waitlisted
                && item.TournamentCheckedInAt is not null),
            row.Participants.Count(item => !item.Removed && !item.Dropped && !item.Waitlisted
                && item.TournamentCheckedInAt is not null),
            row.Participants.Count(item => !item.Removed && !item.Dropped && item.Waitlisted),
            row.Participants.Count(item => item.Dropped && !item.Removed),
            row.Participants.Count(item => item.Removed),
            row.RegistrationBans.Count(item => item.LiftedAt is null));
        var transfers = row.OrganizerTransfers.OrderByDescending(item => item.RequestedAt)
            .Select(ToOrganizerTransferView).ToArray();
        var pendingTransfer = transfers.FirstOrDefault(item => item.Status == "pending"
            && item.ExpiresAt > DateTimeOffset.UtcNow);
        var visiblePendingTransfer = pendingTransfer is not null
            && (configuredStaff || pendingTransfer.FromAccountId == viewer.Id
                || pendingTransfer.ToAccountId == viewer.Id)
            ? pendingTransfer : null;
        var visibleTransferHistory = configuredStaff ? transfers : [];
        return new L12TournamentView(row.Id, row.Code, row.Name, row.OrganizerAccountId,
            organizer is null ? "已删除账号" : PublicUsername(organizer), staff, row.Status, row.Format, row.Visibility, row.MaxPlayers,
            row.StartAt, row.Description, new L12TournamentRulesSnapshotView(row.Rules.Ruleset,
                row.Rules.DisasterMode, row.Rules.BanList, row.Rules.DisasterCardIds.ToArray(),
                row.Rules.CardRestrictions.ToArray(), row.Rules.DeckVisibility,
                row.Rules.RuleContentVersionId, row.Rules.RuleContentHash, row.Rules.Hash,
            row.Rules.CapturedAt), row.RoundMinutes, row.CheckInMinutes,
            NormalizeRankedTimeControl(row.TimeControl), row.UsesLegacyRoundClock, counts,
            visiblePendingTransfer, visibleTransferHistory, participants,
            row.Rounds.OrderBy(round => round.Number).Select(round => ToView(round, row, viewer, configuredStaff,
                    row.Visibility == "public" && row.Status is "completed" or "canceled",
                    participantIdentitiesRestricted))
                .ToArray(), row.Version, row.LegacySourceId is not null, row.CreatedAt, row.UpdatedAt, row.CompletedAt,
            row.SwissRounds, row.CutSize, row.RegistrationVisibility, row.LateGraceMinutes,
            (participantIdentitiesRestricted
                ? row.FinalSwissStandings.Where(item => item.AccountId == viewer.Id)
                : row.FinalSwissStandings).Select(ToStandingView).ToArray(), bracket,
            row.Phase, IsRegistrationAvailable(row, DateTimeOffset.UtcNow), row.CanceledAt, row.CancellationReason,
            row.Postponements.OrderByDescending(item => item.CreatedAt).Select(item =>
            {
                var actor = AccountById(item.ActorId);
                return new L12TournamentPostponementView(item.Id, item.PreviousStartAt, item.NewStartAt,
                    item.Reason, item.ActorId, actor is null ? "已删除账号" : PublicUsername(actor), item.CreatedAt);
            }).ToArray(),
            row.JudgeCases.OrderByDescending(item => item.CreatedAt)
                .Where(item => configuredStaff || JudgeCaseIncludesViewer(row, item, viewer.Id))
                .Select(item => ToJudgeCaseView(row, item, viewer, configuredStaff)).ToArray(),
            row.OperationMode, row.IntermissionMinutes, row.AutomationStatus,
            row.NextAutomaticActionAt, row.AutomationAttentionReason, row.RegistrationOpensAt, row.RegistrationClosesAt, includeAnnouncement ? row.Announcement ?? string.Empty : string.Empty)
        {
            Supplement = includeFinish || !includeAnnouncement ? SupplementView(row, viewer) : null,
            PairingPolicy = includeFinish ? SwissPairingPolicy(row) : null,
            Progress = includeFinish ? Progress(row, viewer.Id) : null,
            ServerTime = includeFinish && row.Status == "running"
                && row.Rounds.LastOrDefault() is { Status: "running" } live
                && live.Matches.Any(m => m.Status == "waiting" && m.GraceDeadline is not null
                    && (m.PlayerAAccountId == viewer.Id || m.PlayerBAccountId == viewer.Id))
                ? DateTimeOffset.UtcNow : null,
        };
    }

    private L12TournamentOrganizerTransferView ToOrganizerTransferView(TournamentOrganizerTransferRow row)
    {
        var from = AccountById(row.FromAccountId);
        var to = AccountById(row.ToAccountId);
        var status = row.Status == "pending" && row.ExpiresAt <= DateTimeOffset.UtcNow ? "expired" : row.Status;
        return new L12TournamentOrganizerTransferView(row.Id, row.FromAccountId,
            from is null ? "已删除账号" : PublicUsername(from), row.ToAccountId,
            to is null ? "已删除账号" : PublicUsername(to), status, row.Reason,
            row.RequestedAt, row.ExpiresAt, row.ResolvedAt);
    }

    private L12TournamentRoundView ToView(TournamentRoundRow row, TournamentRow tournament,
        L12AccountView viewer, bool configuredStaff, bool publicArchive, bool participantIdentitiesRestricted)
        => new(row.Id, row.Number, row.Status, row.Paused, row.StartedAt, row.PausedAt, row.TotalPausedSeconds,
            row.Matches.Where(match => configuredStaff || !participantIdentitiesRestricted && publicArchive
                    || match.PlayerAAccountId == viewer.Id || match.PlayerBAccountId == viewer.Id)
                .OrderBy(match => match.Table).Select(match =>
            {
                var a = AccountById(match.PlayerAAccountId);
                var b = match.PlayerBAccountId is null ? null : AccountById(match.PlayerBAccountId);
                return new L12TournamentMatchView(match.Id, match.Table, match.PlayerAAccountId,
                    a is null ? "已删除账号" : PublicUsername(a), match.PlayerBAccountId,
                    b is null ? "轮空" : PublicUsername(b), match.RoomCode,
                    match.ReadyA, match.ReadyB, match.Status, match.Result, match.TimeExtensionMinutes,
                    match.StartedAt, match.Deadline, match.RecordedMatchId,
                    (configuredStaff || match.PlayerAAccountId == viewer.Id || match.PlayerBAccountId == viewer.Id
                        ? match.Rulings : []).Select(ruling => new L12TournamentRulingView(ruling.Id, ruling.MatchId,
                        ruling.Kind, ruling.TargetAccountId, ruling.Decision, ruling.Minutes, ruling.Reason,
                        ruling.ActorId, ruling.ActorName, ruling.CreatedAt)).ToArray(), match.GraceDeadline,
                    match.SourceMatchIds.ToArray(), match.RulesHash, match.PlayerADeckHash, match.PlayerBDeckHash,
                    match.ReplayNumber, match.Status == "running" && (match.PlayerAAccountId == viewer.Id
                        || match.PlayerBAccountId == viewer.Id), match.Status == "running"
                        && (configuredStaff || tournament.Visibility == "public"),
                    (configuredStaff || match.PlayerAAccountId == viewer.Id || match.PlayerBAccountId == viewer.Id
                        ? match.Events : []).Select(item => new L12TournamentMatchEventView(item.Id, item.Kind, item.Result,
                        item.RecordedMatchId, item.ActorId, item.Detail, item.CreatedAt)).ToArray(),
                    match.Paused, match.PauseReason, match.PausedAt, match.TotalPausedSeconds);
            }).ToArray(), row.Stage, row.StandingsCapturedAt,
            (participantIdentitiesRestricted
                ? row.Standings.Where(item => item.AccountId == viewer.Id)
                : row.Standings).Select(ToStandingView).ToArray(), row.PairingFailure);

    private L12TournamentStandingView ToStandingView(TournamentStandingRow row)
        => new(row.RoundNumber, row.Rank, row.AccountId, AccountById(row.AccountId) is { } account
                ? PublicUsername(account) : "已删除账号",
            row.Wins, row.Losses, row.Draws, row.Byes, row.OpponentScore,
            row.OpponentsOpponentScore, row.Seed);

    private TournamentRow RequireTournament(string id, long expectedVersion)
    {
        var row = _data.Tournaments.FirstOrDefault(item => item.Id == id)
            ?? throw new KeyNotFoundException("赛事不存在");
        if (row.Version != expectedVersion)
            throw new L12TournamentVersionConflictException("赛事版本已变化，未覆盖最新状态；当前编辑已保留，可继续核对后提交");
        return row;
    }

    private static TournamentRoundRow RequireRound(TournamentRow tournament, int number)
        => tournament.Rounds.FirstOrDefault(item => item.Number == number)
           ?? throw new KeyNotFoundException("赛事轮次不存在");

    private static (TournamentRoundRow Round, TournamentMatchRow Match) RequireMatch(TournamentRow tournament,
        string matchId)
    {
        foreach (var round in tournament.Rounds)
        {
            var match = round.Matches.FirstOrDefault(item => item.Id == matchId);
            if (match is not null) return (round, match);
        }
        throw new KeyNotFoundException("赛事桌次不存在");
    }

    private static bool IsTournamentMatchParticipant(string accountId, TournamentMatchRow match)
        => !string.IsNullOrWhiteSpace(accountId)
           && (match.PlayerAAccountId == accountId || match.PlayerBAccountId == accountId);

    private static void RequireIndependentMatchStaff(string accountId, TournamentMatchRow match)
    {
        if (string.IsNullOrWhiteSpace(accountId) || IsTournamentMatchParticipant(accountId, match))
            throw new L12TournamentScopeException("参赛工作人员不能裁定自己的桌次，请由无利益冲突的工作人员处理");
    }

    private void RequireOrganizer(L12AccountView actor, TournamentRow tournament)
    {
        RequireActiveTournament(tournament);
        RequireActiveTournamentAccount(actor);
        if (tournament.OrganizerAccountId != actor.Id)
            throw new L12TournamentScopeException("仅赛事主办者可执行该操作");
    }

    private void RequireOrganizerOrGlobalManager(L12AccountView actor, TournamentRow tournament)
    {
        RequireActiveTournament(tournament);
        RequireActiveTournamentAccount(actor);
        if (tournament.OrganizerAccountId != actor.Id
            && !L12Authorization.HasPermission(actor, L12Permission.TournamentsManage))
            throw new L12TournamentScopeException("仅赛事主办者或全局赛事管理员可执行该操作");
    }

    private void RequireStaff(L12AccountView actor, TournamentRow tournament, L12Permission permission)
    {
        RequireActiveTournament(tournament);
        RequireActiveTournamentAccount(actor);
        if (!IsStaff(tournament, actor.Id) && !L12Authorization.HasPermission(actor, permission))
            throw new L12TournamentScopeException("账号不在该赛事工作人员作用域内");
    }

    private static bool CanGloballyAccessTournaments(L12AccountView actor)
        => L12Authorization.HasPermission(actor, L12Permission.TournamentsManage)
           || L12Authorization.HasPermission(actor, L12Permission.TournamentRulingsWrite);

    private void RequireActiveTournamentAccount(L12AccountView actor)
    {
        var account = AccountById(actor.Id);
        if (account is null || account.Disabled)
            throw new L12TournamentScopeException("赛事工作人员账号不存在或已禁用");
    }

    private static void RequireActiveTournament(TournamentRow tournament)
    {
        if (tournament.Status is "completed" or "canceled")
            throw new L12TournamentScopeException("赛事已结束，主办者与裁判临时权限已经失效");
    }

    private static bool IsStaff(TournamentRow row, string accountId)
        => row.Status is not ("completed" or "canceled")
           && IsConfiguredStaff(row, accountId);

    private static bool IsConfiguredStaff(TournamentRow row, string accountId)
        => row.OrganizerAccountId == accountId
           || row.RefereeAccountIds.Contains(accountId, StringComparer.Ordinal);

    private static void EnsurePermission(L12AccountView actor, L12Permission permission)
    {
        if (!L12Authorization.HasPermission(actor, permission))
            throw new L12TournamentScopeException("账号缺少赛事权限");
    }

    private IReadOnlyList<string> NormalizeReferees(string organizerAccountId, IEnumerable<string> ids)
    {
        var result = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal).ToArray();
        if (result.Length > 32) throw new ArgumentException("裁判人数不能超过32人");
        foreach (var id in result)
        {
            var account = AccountById(id) ?? throw new ArgumentException($"裁判账号不存在：{id}");
            if (account.Disabled) throw new ArgumentException($"裁判账号已禁用：{account.Username}");
            if (id == organizerAccountId)
                throw new ArgumentException("赛事主办者无需重复设置为裁判");
            if (FindFriendRow(organizerAccountId, id)?.Status != "accepted")
                throw new ArgumentException($"裁判必须是赛事主办者的好友：{account.Username}");
        }
        return result;
    }

    private IReadOnlyList<string> ResolveLegacyReferees(IReadOnlyList<string>? usernames)
        => (usernames ?? []).Select(AccountIdByUsername).Where(id => id is not null)
            .Select(id => id!).Distinct(StringComparer.Ordinal).ToArray();

    private AccountRow? AccountById(string id) => _data.Accounts.FirstOrDefault(item => item.Id == id);
    private string? AccountIdByUsername(string? username) => string.IsNullOrWhiteSpace(username) ? null
        : _data.Accounts.FirstOrDefault(item => string.Equals(item.Username, username.Trim(),
            StringComparison.OrdinalIgnoreCase))?.Id;

    private TournamentRulesSnapshotRow RulesSnapshot(string ruleset, string disasterMode, string banList,
        string deckVisibility, IReadOnlyList<string> disasterCardIds,
        IReadOnlyList<L12CardRestrictionConfig> cardRestrictions)
    {
        var normalizedRuleset = RequireText(ruleset, "规则版本", 200);
        var normalizedDisaster = Allowed(disasterMode, "天灾模式", "all", "random", "season", "none");
        var normalizedVisibility = Allowed(deckVisibility, "牌库可见性", "always", "after", "private");
        var normalizedBanList = OptionalText(banList, 2000);
        var normalizedDisasters = normalizedDisaster == "none" ? [] : disasterCardIds
            .Select(id => RequireCardId(id, "赛事天灾卡号")).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (normalizedDisaster != "none" && (normalizedDisasters.Length is < 9 or > 64
            || !string.Equals(normalizedDisasters[^1], L12ActiveDisasterRules.AnnihilationCardId,
                StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("赛事天灾池须为 9–64 张（含湮灭），且湮灭固定在最后一张");
        if (_officialCards.Count > 0 && normalizedDisasters.Any(id => !_officialCards.TryGetValue(id, out var card)
                || card.CardType != "destruction"))
            throw new ArgumentException("赛事天灾池包含非天灾卡牌");
        IReadOnlyList<string>? TournamentExclusions(L12CardRestrictionConfig rule)
        {
            try { return NormalizeMasterExclusions(rule); }
            catch (L12OperationsConfigException error) { throw new ArgumentException(error.Message, error); }
        }
        if (cardRestrictions.Any(item => item is null)) throw new ArgumentException("赛事禁限卡条目不能为空");
        var normalizedRestrictions = cardRestrictions.Select(item => new L12CardRestrictionConfig(
            RequireCardId(item.CardId, "赛事构筑规则卡号"),
            item.MaxCopies is >= 0 and <= 3 ? item.MaxCopies : throw new ArgumentException("赛事构筑上限须为 0–3"),
            string.IsNullOrWhiteSpace(item.Reason) ? null : OptionalText(item.Reason, 500),
            string.IsNullOrWhiteSpace(item.MasterId) ? null : RequireCardId(item.MasterId, "赛事构筑规则主宰"),
            TournamentExclusions(item)))
            .ToArray();
        if (normalizedRestrictions.GroupBy(item => $"{item.MasterId ?? "*"}|{item.CardId}", StringComparer.OrdinalIgnoreCase)
            .Any(group => group.Count() > 1)) throw new ArgumentException("赛事构筑规则包含重复的主宰/卡牌组合");
        if (_officialCards.Count > 0)
        {
            var unknownCard = normalizedRestrictions.FirstOrDefault(item => !_officialCards.ContainsKey(item.CardId));
            if (unknownCard is not null) throw new ArgumentException($"赛事构筑规则卡牌不存在：{unknownCard.CardId}");
            var unknownMaster = normalizedRestrictions.FirstOrDefault(item => item.MasterId is not null
                && (!_officialCards.TryGetValue(item.MasterId, out var master) || master.CardType != "master"));
            if (unknownMaster is not null) throw new ArgumentException($"赛事构筑规则主宰不存在：{unknownMaster.MasterId}");
        }
        var captured = DateTimeOffset.UtcNow;
        var structured = JsonSerializer.Serialize(new { normalizedDisasters, normalizedRestrictions });
        var canonical = $"{normalizedRuleset}\n{normalizedDisaster}\n{normalizedBanList}\n{normalizedVisibility}\n{structured}";
        return new TournamentRulesSnapshotRow
        {
            Ruleset = normalizedRuleset,
            DisasterMode = normalizedDisaster,
            BanList = normalizedBanList,
            DisasterCardIds = [.. normalizedDisasters],
            CardRestrictions = [.. normalizedRestrictions],
            DeckVisibility = normalizedVisibility,
            Hash = Hash(canonical),
            CapturedAt = captured,
        };
    }

    private TournamentDeckSnapshotRow ResolveTournamentDeckSnapshot(string accountId,
        TournamentRulesSnapshotRow rules, L12TournamentPreCheckInPayload payload)
    {
        var requestedDeckId = OptionalText(payload.DeckId, 128);
        var requestedName = OptionalText(payload.DeckName, 200);
        var saved = string.IsNullOrWhiteSpace(requestedDeckId)
            ? _data.Decks.FirstOrDefault(item => item.AccountId == accountId
                && string.Equals(item.Name, requestedName, StringComparison.OrdinalIgnoreCase))
            : _data.Decks.FirstOrDefault(item => item.AccountId == accountId
                && string.Equals(item.Id, requestedDeckId, StringComparison.Ordinal));
        if (saved is null)
        {
            if (!string.IsNullOrWhiteSpace(requestedDeckId))
                throw new KeyNotFoundException("所选牌库不存在或不属于当前登录账号");
            // 兼容旧客户端和已导入数据；新流程始终从账号牌库选择。
            if (string.IsNullOrWhiteSpace(payload.DeckCode))
                throw new ArgumentException("所选牌库不在当前登录账号的服务端牌库中");
            ValidateTournamentDeckCode(rules, payload.DeckCode);
            return DeckSnapshot(requestedName, payload.DeckCode);
        }
        var savedView = ToView(saved);
        ValidateStructuredTournamentDeck(rules, saved.MasterId, savedView.CardIds, savedView.MoraleIds, savedView.SpecialIds);
        var canonical = JsonSerializer.Serialize(new
        {
            saved.Name, saved.MasterId, CardIds = savedView.CardIds, MoraleIds = savedView.MoraleIds, SpecialIds = savedView.SpecialIds, saved.AlternateArtSelections,
        });
        return new TournamentDeckSnapshotRow
        {
            SourceDeckId = saved.Id,
            Name = saved.Name,
            Code = OptionalText(payload.DeckCode, 4096),
            MasterId = saved.MasterId,
            CardIds = [.. savedView.CardIds],
            MoraleIds = [.. savedView.MoraleIds],
            SpecialIds = [.. savedView.SpecialIds],
            AlternateArtSelections = new Dictionary<string, string>(saved.AlternateArtSelections, StringComparer.OrdinalIgnoreCase),
            PublicationId = saved.PublicationId,
            PublicationVersion = saved.PublicationVersion,
            Hash = Hash(canonical),
            SubmittedAt = DateTimeOffset.UtcNow,
        };
    }

    private static void ValidateStructuredTournamentDeck(TournamentRulesSnapshotRow rules, string masterId,
        IEnumerable<string> cardIds, IEnumerable<string> moraleIds, IEnumerable<string> specialIds)
    {
        var all = new[] { masterId }.Concat(cardIds).Concat(moraleIds).Concat(specialIds);
        foreach (var group in all.GroupBy(id => id, StringComparer.OrdinalIgnoreCase))
        {
            var rule = L12CardRestrictionConfig.Resolve(rules.CardRestrictions, group.Key, masterId);
            if (rule is null || group.Count() <= rule.MaxCopies) continue;
            throw new ArgumentException(rule.MaxCopies == 0
                ? $"赛事规则禁止使用 {group.Key}"
                : $"赛事规则限制 {group.Key} 最多投入 {rule.MaxCopies} 张");
        }
    }

    private static TournamentDeckSnapshotRow DeckSnapshot(string? name, string? code)
    {
        var normalizedName = OptionalText(name, 200);
        var normalizedCode = OptionalText(code, 4096);
        if (string.IsNullOrWhiteSpace(normalizedName) && string.IsNullOrWhiteSpace(normalizedCode)) return new();
        var snapshot = new TournamentDeckSnapshotRow
        {
            Name = normalizedName,
            Code = normalizedCode,
            Hash = Hash($"{normalizedName}\n{normalizedCode}"),
            SubmittedAt = DateTimeOffset.UtcNow,
        };
        if (TryDecodeTournamentDeckCode(normalizedCode, out var masterId, out var cards,
                out var morale, out var special))
        {
            snapshot.MasterId = masterId;
            snapshot.CardIds = cards;
            snapshot.MoraleIds = morale;
            snapshot.SpecialIds = special;
        }
        return snapshot;
    }

    private static bool TryDecodeTournamentDeckCode(string? code, out string masterId,
        out List<string> cards, out List<string> morale, out List<string> special)
    {
        masterId = string.Empty;
        cards = [];
        morale = [];
        special = [];
        if (!L12DeckCodeCodec.TryDecode(code, out var decoded) || decoded is null) return false;
        masterId = decoded.MasterId;
        cards = decoded.CardIds.ToList();
        morale = decoded.MoraleIds.ToList();
        special = decoded.SpecialIds.ToList();
        return true;
    }

    private static void ValidateTournamentDeckCode(TournamentRulesSnapshotRow rules, string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return;
        if (!L12DeckCodeCodec.TryDecode(code, out var decoded) || decoded is null)
            throw new ArgumentException("赛事牌库码无法解析");
        var cardIds = new[] { decoded.MasterId }.Concat(decoded.CardIds)
            .Concat(decoded.MoraleIds).Concat(decoded.SpecialIds);
        foreach (var group in cardIds.GroupBy(id => id, StringComparer.OrdinalIgnoreCase))
        {
            var rule = L12CardRestrictionConfig.Resolve(rules.CardRestrictions, group.Key, decoded.MasterId);
            if (rule is null || group.Count() <= rule.MaxCopies) continue;
            throw new ArgumentException(rule.MaxCopies == 0
                ? $"赛事规则禁止使用 {group.Key}"
                : $"赛事规则限制 {group.Key} 最多投入 {rule.MaxCopies} 张");
        }
    }

    private static TournamentRulingRow NewRuling(L12AccountView actor, string matchId, string kind,
        string? targetAccountId, string decision, int minutes, string reason)
        => new()
        {
            MatchId = matchId,
            Kind = kind,
            TargetAccountId = targetAccountId,
            Decision = decision,
            Minutes = minutes,
            Reason = reason,
            ActorId = actor.Id,
            ActorName = actor.Username,
        };

    private static TournamentMatchEventRow NewMatchEvent(string kind, string? result,
        string? recordedMatchId, string actorId, string detail)
        => new()
        {
            Kind = kind,
            Result = result,
            RecordedMatchId = recordedMatchId,
            ActorId = actorId,
            Detail = detail,
        };

    private static void ValidateRuling(TournamentRoundRow round, TournamentMatchRow match, string kind,
        string? targetAccountId, string decision)
    {
        var normalized = decision.Trim().ToLowerInvariant();
        if (kind == "penalty")
        {
            if (targetAccountId != match.PlayerAAccountId && targetAccountId != match.PlayerBAccountId)
                throw new ArgumentException("处罚目标不在该桌次");
            if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 100)
                throw new ArgumentException("处罚决定无效");
            return;
        }
        if (match.Status == "completed") throw new L12TournamentVersionConflictException("对局已经完成");
        if (normalized is not ("player-a" or "player-b" or "draw" or "no-show-a" or "no-show-b"))
            throw new ArgumentException("赛果决定无效");
        if (round.Stage == "elimination" && normalized == "draw")
            throw new ArgumentException("淘汰赛不允许平局赛果");
        if (kind == "no-show" || normalized is "no-show-a" or "no-show-b")
        {
            if (round.Paused || match.Paused)
                throw new L12TournamentVersionConflictException("暂停期间不能按未到场判负");
            if (match.GraceDeadline is null || match.GraceDeadline > DateTimeOffset.UtcNow)
                throw new L12TournamentVersionConflictException("迟到宽限期尚未结束，不能判负");
            if (normalized == "no-show-a" && match.ReadyA || normalized == "no-show-b" && match.ReadyB)
                throw new L12TournamentVersionConflictException("已签到玩家不能按未到场判负");
        }
        if (match.PlayerBAccountId is null && normalized != "player-a")
            throw new ArgumentException("轮空桌次只能判定 A 方获胜");
    }

    private static TournamentRow CloneTournament(TournamentRow row)
        => JsonSerializer.Deserialize<TournamentRow>(JsonSerializer.Serialize(row))!;

    private static void NormalizeTournament(TournamentRow row)
    {
        row.RefereeAccountIds ??= [];
        row.Participants ??= [];
        row.RegistrationBans ??= [];
        row.OrganizerTransfers ??= [];
        row.Rounds ??= [];
        row.FinalSwissStandings ??= [];
        row.Postponements ??= [];
        row.JudgeCases ??= [];
        row.RoomCommands ??= [];
        row.Phase = row.Status switch
        {
            "running" when row.Phase is not ("running" or "result-confirmation") => "running",
            "completed" => "completed",
            "canceled" => "canceled",
            "registration" when row.Phase is not ("registration-open" or "registration-closed" or "pre-check-in")
                => "registration-open",
            _ => row.Phase,
        };
        row.RegistrationOpen = row.Status == "registration" && row.Phase == "registration-open";
        row.RegistrationVisibility = row.RegistrationVisibility is "public" or "staff"
            ? row.RegistrationVisibility : "public";
        row.LateGraceMinutes = Math.Clamp(row.LateGraceMinutes, 0, 60);
        row.OperationMode = row.OperationMode == "automated" ? "automated" : "managed";
        row.IntermissionMinutes = Math.Clamp(row.IntermissionMinutes, 0, 60);
        if (row.OperationMode == "managed")
        {
            row.AutomationStatus = "disabled";
            row.NextAutomaticActionAt = null;
            row.AutomationAttentionReason = null;
        }
        else
        {
            row.AutomationStatus = row.Status is "completed" or "canceled" ? "completed"
                : row.AutomationStatus is "scheduled" or "preparing-round" or "round-running" or "attention-required"
                    ? row.AutomationStatus : "scheduled";
            if (row.Status is "completed" or "canceled") row.NextAutomaticActionAt = null;
        }
        if (row.Format != "single" && row.SwissRounds < 1) row.SwissRounds = 1;
        if (row.Format == "single") row.SwissRounds = 0;
        row.Rules ??= new TournamentRulesSnapshotRow();
        row.Rules.DisasterCardIds ??= [];
        row.Rules.CardRestrictions ??= [];
        if (row.TimeControl is null)
        {
            row.TimeControl = DefaultRankedTimeControl();
            row.UsesLegacyRoundClock = row.Status != "registration" && row.Rounds.Count > 0;
        }
        else row.TimeControl = NormalizeRankedTimeControl(row.TimeControl);
        var nextSeed = 1;
        var nextWaitlistPosition = 1;
        foreach (var participant in row.Participants)
        {
            participant.Deck ??= new TournamentDeckSnapshotRow();
            participant.Deck.CardIds ??= [];
            participant.Deck.MoraleIds ??= [];
            participant.Deck.SpecialIds ??= [];
            participant.Deck.AlternateArtSelections ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (participant.TournamentCheckedInAt is null && row.Status != "registration"
                && participant.Deck.LockedAt is not null && !string.IsNullOrWhiteSpace(participant.Deck.Hash))
                participant.TournamentCheckedInAt = participant.Deck.LockedAt;
            if (participant.Seed < 1) participant.Seed = nextSeed;
            nextSeed = Math.Max(nextSeed + 1, participant.Seed + 1);
            if (participant.Waitlisted && participant.WaitlistPosition is null)
                participant.WaitlistPosition = nextWaitlistPosition++;
            else if (participant.WaitlistPosition is { } position)
                nextWaitlistPosition = Math.Max(nextWaitlistPosition, position + 1);
        }
        foreach (var round in row.Rounds)
        {
            round.Stage = row.Format == "single" ? "elimination"
                : round.Stage is "swiss" or "elimination" ? round.Stage : "swiss";
            round.Standings ??= [];
            round.Matches ??= [];
            foreach (var match in round.Matches)
            {
                match.Rulings ??= [];
                match.Events ??= [];
                match.SourceMatchIds ??= [];
                match.RulesHash = string.IsNullOrWhiteSpace(match.RulesHash) ? row.Rules.Hash : match.RulesHash;
                match.PlayerADeckHash ??= row.Participants.FirstOrDefault(item =>
                    item.AccountId == match.PlayerAAccountId)?.Deck.Hash;
                match.PlayerBDeckHash ??= row.Participants.FirstOrDefault(item =>
                    item.AccountId == match.PlayerBAccountId)?.Deck.Hash;
            }
        }
        foreach (var judgeCase in row.JudgeCases)
            if (judgeCase.UpdatedAt == default) judgeCase.UpdatedAt = judgeCase.CreatedAt;
        foreach (var round in row.Rounds.Where(item => item.Stage == "swiss" && item.Status == "completed"
                     && row.SwissRankingVersion is null && item.Standings.Count == 0).OrderBy(item => item.Number))
        {
            round.Standings = ComputeStandings(row, round.Number);
            round.StandingsCapturedAt ??= row.UpdatedAt;
        }
        if (row.Version < 1) row.Version = 1;
    }

    private string UniqueTournamentCode()
    {
        string code;
        do code = RandomCode(6); while (_data.Tournaments.Any(item => item.Code == code));
        return code;
    }

    private static string RandomCode(int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<byte> bytes = stackalloc byte[length];
        RandomNumberGenerator.Fill(bytes);
        return new string(bytes.ToArray().Select(value => alphabet[value % alphabet.Length]).ToArray());
    }

    private static string? TournamentIdFromScope(string scope)
    {
        const string prefix = "tournament:";
        if (!scope.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var tail = scope[prefix.Length..];
        var slash = tail.IndexOf('/');
        return slash < 0 ? tail : tail[..slash];
    }

    private static string RequireText(string? value, string label, int maxLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length is < 1 || normalized.Length > maxLength)
            throw new ArgumentException($"{label}长度必须为 1–{maxLength}");
        return normalized;
    }

    private static string OptionalText(string? value, int maxLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length > maxLength) throw new ArgumentException($"字段长度不能超过 {maxLength}");
        return normalized;
    }

    private static string Allowed(string? value, string label, params string[] allowed)
    {
        var normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!allowed.Contains(normalized, StringComparer.Ordinal))
            throw new ArgumentException($"{label}无效");
        return normalized;
    }

    private static string AllowedOrDefault(string? value, string fallback, params string[] allowed)
        => string.IsNullOrWhiteSpace(value) ? fallback : allowed.Contains(value.Trim().ToLowerInvariant(),
            StringComparer.Ordinal) ? value.Trim().ToLowerInvariant() : fallback;

    private static bool ValidLegacyCode(string? code)
        => !string.IsNullOrWhiteSpace(code) && code.Length is >= 4 and <= 12
           && code.All(character => char.IsAsciiLetterOrDigit(character));

    private static bool ValidRoomCode(string? code)
        => !string.IsNullOrWhiteSpace(code) && code.Length is >= 4 and <= 16
           && code.All(character => char.IsAsciiLetterOrDigit(character));

    private static string Hash(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static string LegacyPreviewHash(IReadOnlyList<L12LegacyTournamentInput> tournaments)
        => Hash(JsonSerializer.Serialize(tournaments));
}
