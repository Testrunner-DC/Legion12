using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TwelveLegions.Server;

public sealed record L12AudioPreferencesView(bool MusicEnabled = true, double MusicVolume = 0.35,
    bool SfxEnabled = true, double SfxVolume = 0.7, string CardSize = "auto", string Animation = "standard",
    string MobileLayout = "auto", string? FontSize = null, string? Language = null);
// A legacy PUT can omit newer fields. Resolve omissions against the locked row,
// never against DTO constructor defaults or a projection read before taking the lock.
internal sealed record L12AudioPreferencesUpdate(bool? MusicEnabled = null, double? MusicVolume = null,
    bool? SfxEnabled = null, double? SfxVolume = null, string? CardSize = null, string? Animation = null,
    string? MobileLayout = null, string? FontSize = null, string? Language = null);
public sealed record L12AccountView(string Id, string Username, string Role, DateTimeOffset CreatedAt,
    bool PublicHistory, int PermissionVersion = 1, bool Disabled = false,
    DateTimeOffset? DisabledAt = null, string? DisabledReason = null, bool MustChangePassword = false,
    bool MustChangeUsername = false,
    bool Deleted = false, DateTimeOffset? DeletedAt = null, string? EmailMasked = null,
    bool EmailVerified = false, L12AudioPreferencesView? AudioPreferences = null,
    string TournamentEligibilityStatus = "")
{
    public IReadOnlyList<string> Permissions => L12Authorization.PermissionsForRole(Role);
    public bool DirectorGranted { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? OrganizerOfTournament { get; init; }
}
public sealed record L12FriendView(string AccountId, string Username, string Status, string Direction,
    DateTimeOffset CreatedAt);
public sealed record L12SessionView(string Id, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, bool Current,
    string AuthStrength, int PermissionVersion);
public sealed record L12AuthenticatedSession(L12AccountView Account, string SessionId);
public sealed record L12SessionRevocationResult(bool Found, string? SessionId, int RevokedCount,
    bool AlreadyRevoked, IReadOnlyList<string> RevokedSessionIds);
public sealed record L12AccountDeckView(string Name, string MasterId, IReadOnlyList<string> CardIds,
    IReadOnlyList<string> MoraleIds, IReadOnlyList<string> SpecialIds, DateTimeOffset UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, string>? AlternateArtSelections = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, IReadOnlyList<string>>? AlternateArtCopies = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? BenchIds = null, string? PublicationId = null, int? PublicationVersion = null,
    string Id = "", long Revision = 0, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? RepresentativeCardIds = null);
public sealed record L12DeckMutationResult(string Status, L12AccountDeckView? Deck = null,
    long? CurrentRevision = null)
{
    public bool Success => string.Equals(Status, "ok", StringComparison.Ordinal);
}
public sealed record L12PublishedDeckView(string Id, string PublicCode, string OwnerId, string Author, L12AccountDeckView Deck,
    int Views, int Likes, int Copies, bool Liked, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    bool SeasonCompliant = true, string? SeasonComplianceReason = null,
    L12PublicDeckDetailsView? Details = null);
public sealed record L12PublicDeckGuideView(string BuildIdea, string Opening, string KeyCards,
    string CommonSequence, string Substitutions);
public sealed record L12PublicDeckMatchupView(string OpponentMasterId, string Notes, string KeyCards,
    string SuggestedSwaps);
public sealed record L12PublicDeckVersionChangeView(string Section, string CardId, int PreviousQuantity,
    int CurrentQuantity);
public sealed record L12PublicDeckVersionView(int Version, string Name, L12AccountDeckView Deck,
    DateTimeOffset CreatedAt, IReadOnlyList<L12PublicDeckVersionChangeView> Changes);
public sealed record L12PublicDeckVersionStatisticView(int Version, string MasterId, string OpponentMasterId,
    int Games, int Wins, int Losses, int Draws, double WinRate);
public sealed record L12PublicDeckMatchStatisticsView(DateTimeOffset From, DateTimeOffset To, int RecentDays,
    int Games, string SampleStatus, IReadOnlyList<L12PublicDeckVersionStatisticView> Groups);
public sealed record L12PublicDeckDetailsView(L12PublicDeckGuideView Guide,
    IReadOnlyList<L12PublicDeckMatchupView> Matchups, int ContentRevision, DateTimeOffset? ContentUpdatedAt,
    IReadOnlyList<L12PublicDeckVersionView> Versions, L12PublicDeckMatchStatisticsView MatchStatistics,
    string MatchBindingStatus, string MatchBindingMessage);
public sealed record L12PublicDeckContentInput(L12PublicDeckGuideView? Guide,
    IReadOnlyList<L12PublicDeckMatchupView>? Matchups);
public sealed record L12BugDiagnosticView(DateTimeOffset CapturedAt, string? MatchId, string? RoomCode,
    string? Phase, int? Round, int? TurnSerial, int? ActivePlayer, long? Revision, long? CommandSequence,
    IReadOnlyList<string> Stack, IReadOnlyList<string> Prompts, IReadOnlyList<string> RecentEventTypes);
public sealed record L12ClientConnectionDiagnosticView(DateTimeOffset CapturedAt, string CurrentRoute,
    string HttpStatus, int? HttpStatusCode, string ApiStatus, int? ApiStatusCode, string WebSocketReadyState,
    int? CloseCode, string? CloseReason, DateTimeOffset? LastHeartbeatAt, DateTimeOffset? LastPongAt,
    int RetryCount, string? RoomCode, string? MatchId, long? ConnectionGeneration, string RecoveryPhase,
    string AuthenticationState, string MaintenanceState);
public sealed record L12ConnectionClaimDiagnosticView(DateTimeOffset CapturedAt, string Decision,
    long ConnectionGeneration, long? PreviousConnectionGeneration, string? RoomCode, string? MatchId,
    long? RecoveryRevision, string? RejectionReason);
public sealed record L12BugReportView(string Id, string? ReporterId, string ReporterName, string Title, string Description,
    string Page, string? RoomCode, string? MatchId, string Version, string Status, string Priority, string? Assignee,
    string? AdminNotes, IReadOnlyList<L12BugAuditView> History, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    L12BugDiagnosticView? Diagnostic = null, string? ClientVersion = null, string? ServerVersion = null,
    string? EngineVersion = null, L12ClientConnectionDiagnosticView? ClientDiagnostic = null,
    L12ConnectionClaimDiagnosticView? ConnectionDiagnostic = null, string? FixCommit = null,
    string? RegressionTest = null, string? DeployedVersion = null, string? VerifiedBy = null,
    DateTimeOffset? VerifiedAt = null, string? DuplicateOf = null, string? ClosureDisposition = null);
public sealed record L12BugAuditView(string Id, string? ActorId, string ActorName, string Action,
    string? FromValue, string? ToValue, string? Comment, DateTimeOffset CreatedAt);
public sealed class L12BugClosureValidationException(string code, string message) : ArgumentException(message)
{
    public string Code { get; } = code;
}
public sealed record L12AdminAuditView(string Id, string ActorId, string ActorName, string Category, string Action,
    string Target, string? FromValue, string? ToValue, string? Comment, DateTimeOffset CreatedAt,
    string? CorrelationId = null, string Outcome = "succeeded", string? Permission = null, string? Reason = null,
    string? CommandId = null, string? IdempotencyKey = null, bool DryRun = false, long? ExpectedVersion = null,
    string? RequestMethod = null, string? RequestPath = null);
public sealed record L12ContentEntryView(string Key, string DraftValue, string PublishedValue, string Status,
    string? UpdatedBy, DateTimeOffset? UpdatedAt, string? PublishedBy, DateTimeOffset? PublishedAt,
    long Version = 0, string? PublishedVersionId = null, string? RollbackVersionId = null);
public sealed record L12EffectReviewView(string CardId, string? AbilityId, string Status, string Note,
    string Reviewer, DateTimeOffset UpdatedAt, string StructureHash = "");

public sealed partial class L12PlatformStore
{
    private const string PublicDeckCodeAlphabet = "23456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int PublicDeckCodeLength = 12;

    private sealed class TournamentEligibilityRow
    {
        public string Status { get; set; } = "none";
        public string? Reason { get; set; }
        public DateTimeOffset? AppliedAt { get; set; }
        public DateTimeOffset? ReviewedAt { get; set; }
        public string? ReviewedByAccountId { get; set; }
        public string? ReviewNote { get; set; }
    }

    private sealed class AccountRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Salt { get; set; } = string.Empty;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PasswordAlgorithm { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? PasswordIterations { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? PasswordCredentialVersion { get; set; }
        public string Role { get; set; } = "player";
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public bool PublicHistory { get; set; } = true;
        public int PermissionVersion { get; set; } = 1;
        public bool Disabled { get; set; }
        public DateTimeOffset? DisabledAt { get; set; }
        public string? DisabledByAccountId { get; set; }
        public string? DisabledReason { get; set; }
        public AccountRankedRestrictionRow? RankedRestriction { get; set; }
        public TournamentReputationStateRow? TournamentReputation { get; set; }
        public TournamentEligibilityRow? TournamentEligibility { get; set; }
        // Only explicit grants take space. Admin and organizer access is derived.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool DirectorGranted { get; set; }
        public string? Email { get; set; }
        public string? NormalizedEmail { get; set; }
        public DateTimeOffset? EmailVerifiedAt { get; set; }
        public bool MustChangePassword { get; set; }
        public bool MustChangeUsername { get; set; }
        public int SelfServiceUsernameChangeCount { get; set; }
        public bool Deleted { get; set; }
        public bool MusicEnabled { get; set; } = true;
        public double MusicVolume { get; set; } = 0.35;
        public bool SfxEnabled { get; set; } = true;
        public double SfxVolume { get; set; } = 0.7;
        public string CardSize { get; set; } = "auto";
        public string Animation { get; set; } = "standard";
        public string MobileLayout { get; set; } = "auto";
        public string FontSize { get; set; } = "standard";
        public string Language { get; set; } = "zh";
        public string ResponseMode { get; set; } = L12GameEngine.DefaultResponseMode;
        public string? ResponseModeOperationId { get; set; }
        public DateTimeOffset? DeletedAt { get; set; }
        public string? DeletedByAccountId { get; set; }
        public string? DeletedReason { get; set; }
    }

    private sealed class BugRow
    {
        public string Id { get; set; } = $"BUG-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..21];
        public string? ReporterId { get; set; }
        public string ReporterName { get; set; } = "匿名玩家";
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Page { get; set; } = string.Empty;
        public string? RoomCode { get; set; }
        public string? MatchId { get; set; }
        public string Version { get; set; } = "dev";
        public string? ClientVersion { get; set; }
        public string? ServerVersion { get; set; }
        public string? EngineVersion { get; set; }
        public string Status { get; set; } = "new";
        public string Priority { get; set; } = "normal";
        public string? Assignee { get; set; }
        public string? AdminNotes { get; set; }
        public string? FixCommit { get; set; }
        public string? RegressionTest { get; set; }
        public string? DeployedVersion { get; set; }
        public string? VerifiedBy { get; set; }
        public DateTimeOffset? VerifiedAt { get; set; }
        public string? DuplicateOf { get; set; }
        public string? ClosureDisposition { get; set; }
        public L12BugDiagnosticView? Diagnostic { get; set; }
        public L12ClientConnectionDiagnosticView? ClientDiagnostic { get; set; }
        public L12ConnectionClaimDiagnosticView? ConnectionDiagnostic { get; set; }
        public List<BugAuditRow> History { get; set; } = [];
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class BugAuditRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string? ActorId { get; set; }
        public string ActorName { get; set; } = "系统";
        public string Action { get; set; } = string.Empty;
        public string? FromValue { get; set; }
        public string? ToValue { get; set; }
        public string? Comment { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class AdminAuditRow
    {
        internal AdminAuditRow CopyForRevocation() => (AdminAuditRow)MemberwiseClone();

        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string ActorId { get; set; } = string.Empty;
        public string ActorName { get; set; } = "系统";
        public string Category { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;
        public string? FromValue { get; set; }
        public string? ToValue { get; set; }
        public string? Comment { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public string? CorrelationId { get; set; }
        public string Outcome { get; set; } = "succeeded";
        public string? Permission { get; set; }
        public string? Reason { get; set; }
        public string? CommandId { get; set; }
        public string? IdempotencyKey { get; set; }
        public bool DryRun { get; set; }
        public long? ExpectedVersion { get; set; }
        public string? RequestMethod { get; set; }
        public string? RequestPath { get; set; }
    }

    private sealed class ContentRow
    {
        public string Key { get; set; } = string.Empty;
        public string DraftValue { get; set; } = string.Empty;
        public string PublishedValue { get; set; } = string.Empty;
        public string Status { get; set; } = "published";
        public string? UpdatedBy { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }
        public string? PublishedBy { get; set; }
        public DateTimeOffset? PublishedAt { get; set; }
        public long Version { get; set; }
        public string? PublishedVersionId { get; set; }
        public string? RollbackVersionId { get; set; }
        public Dictionary<string, int> RuleItemSequences { get; set; } = new(StringComparer.Ordinal);
    }

    private sealed class EffectReviewRow
    {
        public string CardId { get; set; } = string.Empty;
        public string? AbilityId { get; set; }
        public string Status { get; set; } = "unreviewed";
        public string Note { get; set; } = string.Empty;
        public string Reviewer { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
        public string StructureHash { get; set; } = string.Empty;
    }

    private sealed class EffectPresentationOverrideRow
    {
        public string CardId { get; set; } = string.Empty;
        public string AbilityId { get; set; } = string.Empty;
        public string SceneId { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public string UpdatedBy { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class SessionRow
    {
        internal SessionRow CopyForRevocation() => (SessionRow)MemberwiseClone();

        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string TokenHash { get; set; } = string.Empty;
        public string AccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset ExpiresAt { get; set; }
        public DateTimeOffset? RevokedAt { get; set; }
        public string AuthStrength { get; set; } = "password";
        public int PermissionVersion { get; set; } = 1;
    }

    private sealed class DeckRow
    {
        internal DeckRow CopyForDeckExport() => (DeckRow)MemberwiseClone();

        public string PayloadHash { get; set; } = string.Empty;
        public List<string>? RepresentativeCardIds { get; set; }
        public string BenchJson { get; set; } = "[]";
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public long Revision { get; set; } = 1;
        public string? PublicationId { get; set; }
        public int? PublicationVersion { get; set; }
        public string AccountId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string MasterId { get; set; } = string.Empty;
        public List<string> CardIds { get; set; } = [];
        public List<string> MoraleIds { get; set; } = [];
        public List<string> SpecialIds { get; set; } = [];
        public List<string> BenchIds { get; set; } = [];
        public Dictionary<string, string> AlternateArtSelections { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, List<string>> AlternateArtCopies { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class PublishedDeckRow
    {
        internal PublishedDeckRow CopyForDeckExport() => (PublishedDeckRow)MemberwiseClone();

        public string PayloadHash { get; set; } = string.Empty;
        public List<string>? RepresentativeCardIds { get; set; }
        public int Version { get; set; }
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string PublicCode { get; set; } = string.Empty;
        public string OwnerId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string MasterId { get; set; } = string.Empty;
        public List<string> CardIds { get; set; } = [];
        public List<string> MoraleIds { get; set; } = [];
        public List<string> SpecialIds { get; set; } = [];
        public Dictionary<string, string> AlternateArtSelections { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, List<string>> AlternateArtCopies { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> LikedByAccountIds { get; set; } = [];
        public int Views { get; set; }
        public int Copies { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class FriendRow
    {
        public string RequesterId { get; set; } = string.Empty;
        public string AddresseeId { get; set; } = string.Empty;
        public string Status { get; set; } = "pending";
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class BlockedAccountRow
    {
        public string AccountId { get; set; } = string.Empty;
        public string BlockedAccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class DataFile
    {
        // Synchronous export only. Replace card lists on the detached rows.
        // All other fields (including large command history) remain read-only.
        internal DataFile CopyForDeckExport()
        {
            var copy = (DataFile)MemberwiseClone();
            copy.Decks = Decks.ConvertAll(static row => row.CopyForDeckExport());
            copy.PublishedDecks = PublishedDecks.ConvertAll(static row => row.CopyForDeckExport());
            copy.Tournaments = Tournaments.ConvertAll(static row => row.CopyForDeckExport());
            copy.DeckPayloads = new(StringComparer.Ordinal);
            return copy;
        }

        // Only the owned revocation queue uses this image. Sessions and audit
        // rows contain scalars/strings. Neither collection may alias staged edits.
        internal DataFile CopyForRevocation()
        {
            var copy = (DataFile)MemberwiseClone();
            copy.Sessions = Sessions.ConvertAll(static row => row.CopyForRevocation());
            copy.AdminAudit = AdminAudit.ConvertAll(static row => row.CopyForRevocation());
            return copy;
        }

        public long Version { get; set; }
        public long? BusinessVersion { get; set; }
        public List<AccountRow> Accounts { get; set; } = [];
        public List<SessionRow> Sessions { get; set; } = [];
        public List<DeckRow> Decks { get; set; } = [];
        public Dictionary<string, CompactDeckPayloadFact> DeckPayloads { get; set; } = new(StringComparer.Ordinal);
        public List<PublishedDeckRow> PublishedDecks { get; set; } = [];
        public List<FriendRow> Friends { get; set; } = [];
        public List<BlockedAccountRow> BlockedAccounts { get; set; } = [];
        public List<BugRow> BugReports { get; set; } = [];
        public List<MatchDrawRequestRow> MatchDrawRequests { get; set; } = [];
        public List<PlayerMatchReportRow> PlayerMatchReports { get; set; } = [];
        public Dictionary<string, string> Content { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<ContentRow> ContentEntries { get; set; } = [];
        public List<ArticleRow> Articles { get; set; } = [];
        public List<SiteMediaRow> SiteMedia { get; set; } = [];
        public List<AlternateArtProductRow> AlternateArtProducts { get; set; } = [];
        public List<AlternateArtProductMergeRow> AlternateArtProductMerges { get; set; } = [];
        public List<AlternateArtProductPreferenceRow> AlternateArtProductPreferences { get; set; } = [];
        public List<AlternateArtRow> AlternateArts { get; set; } = [];
        public List<AlternateArtMetadataRow> AlternateArtMetadata { get; set; } = [];
        public List<AlternateArtRarityRow> AlternateArtRarities { get; set; } = [];
        public List<AlternateArtGrantRow> AlternateArtGrants { get; set; } = [];
        public List<AlternateArtAwardRuleRow> AlternateArtAwardRules { get; set; } = [];
        public List<UsernameChangeRequestRow> UsernameChangeRequests { get; set; } = [];
        public List<SiteCategoryRow> SiteCategories { get; set; } = [];
        public List<EffectReviewRow> EffectReviews { get; set; } = [];
        public List<EffectPresentationOverrideRow> EffectPresentationOverrides { get; set; } = [];
        public List<EffectWorkbenchRow> EffectWorkbenchDrafts { get; set; } = [];
        public List<EffectWorkbenchVersionRow> EffectWorkbenchVersions { get; set; } = [];
        public List<AdminAuditRow> AdminAudit { get; set; } = [];
        public List<AdminCommandRow> AdminCommands { get; set; } = [];
        public List<AdminApprovalRow> AdminApprovals { get; set; } = [];
        public List<ContentVersionRow> ContentVersions { get; set; } = [];
        public List<ContentBatchRow> ContentBatches { get; set; } = [];
        public List<TournamentRow> Tournaments { get; set; } = [];
        public List<ReleaseEnvironmentRow> ReleaseEnvironments { get; set; } = [];
        public List<ReleaseRunRow> ReleaseRuns { get; set; } = [];
        public List<LoginThrottleRow> LoginThrottles { get; set; } = [];
        public List<EmailAuthTokenRow> EmailAuthTokens { get; set; } = [];
        public List<AuthActionThrottleRow> AuthActionThrottles { get; set; } = [];
        public SecurityStateRow Security { get; set; } = new();
        public OperationsConfigRow? OperationsConfig { get; set; }
        public List<OperationsConfigVersionRow> OperationsConfigHistory { get; set; } = [];
        public RankedConfigRow? RankedConfig { get; set; }
        public int RankedGradientVersion { get; set; }
        public RankedPendingGradientRow? RankedPendingGradient { get; set; }
        public int SeasonLifecycleMigrationVersion { get; set; }
        public List<SeasonDefinitionRow> SeasonDefinitions { get; set; } = [];
        public List<SeasonArchiveRow> SeasonArchives { get; set; } = [];
        public List<RankedProfileRow> RankedProfiles { get; set; } = [];
        public List<RankedSeasonResetRepairRow> RankedSeasonResetRepairs { get; set; } = [];
        public List<RankedProfileHistoryRow> RankedProfileHistory { get; set; } = [];
        public List<RankedSettlementRow> RankedSettlements { get; set; } = [];
        public List<RankedBroadcastRow> RankedBroadcasts { get; set; } = [];
        public List<RankedBroadcastDeliveryRow> RankedBroadcastDeliveries { get; set; } = [];
        public long RankedBroadcastGeneration { get; set; }
        public DateTimeOffset? RankedBroadcastDeliveryCutover { get; set; }
        public List<RankedMasterRecordRow> RankedMasterRecords { get; set; } = [];
        public List<string> RankedMasterRecordedMatchIds { get; set; } = [];
        public List<RankedIntegrityAuditRow> RankedIntegrityAudits { get; set; } = [];
        public long RankedIntegrityRevision { get; set; }
        public List<RankedHeldRewardRow> RankedHeldRewards { get; set; } = [];
        public List<RankedSettlementProfileFactRow> RankedSettlementProfileFacts { get; set; } = [];
        public List<RankedIntegrityDecisionRow> RankedIntegrityDecisions { get; set; } = [];
        public List<RankedIntegrityCorrectionRow> RankedIntegrityCorrections { get; set; } = [];
        public List<RankedIntegrityNotificationRow> RankedIntegrityNotifications { get; set; } = [];
        public List<RankedIntegrityAppealRow> RankedIntegrityAppeals { get; set; } = [];
    }

    private sealed class AlternateArtRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string ArtCode { get; set; } = string.Empty;
        public string BaseCardId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Kind { get; set; } = "alternate-art";
        public string Effect { get; set; } = string.Empty;
        public L12GalleryCardInformation? CardInformation { get; set; }
        public string MediaAssetId { get; set; } = string.Empty;
        public string ProductId { get; set; } = string.Empty;
        public bool Active { get; set; } = true;
        public string CreatedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class AlternateArtProductRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = string.Empty;
        public bool Active { get; set; } = true;
        public string CreatedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class AlternateArtProductMergeRow
    {
        public string SourceProductId { get; set; } = string.Empty;
        public string TargetProductId { get; set; } = string.Empty;
        public string CreatedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class AlternateArtProductPreferenceRow
    {
        public string ProductId { get; set; } = string.Empty;
        public bool ShowInGalleryFilter { get; set; } = true;
        public int ReleaseOrder { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public bool? ActiveOverride { get; set; }
        public string UpdatedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class AlternateArtMetadataRow
    {
        public string AlternateArtId { get; set; } = string.Empty;
        public List<string> ProductIds { get; set; } = [];
        public List<string> RarityIds { get; set; } = [];
        public string Artist { get; set; } = string.Empty;
        public string Collaboration { get; set; } = string.Empty;
        public string ImageMediaAssetId { get; set; } = string.Empty;
        public string UpdatedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class AlternateArtRarityRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Active { get; set; } = true;
        public string CreatedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class AlternateArtGrantRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string AccountId { get; set; } = string.Empty;
        public string AlternateArtId { get; set; } = string.Empty;
        public string SourceKind { get; set; } = "manual";
        public string SourceReference { get; set; } = string.Empty;
        public string RecipientReason { get; set; } = string.Empty;
        public string GrantedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset GrantedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? NotificationSeenAt { get; set; }
        public DateTimeOffset? RevokedAt { get; set; }
        public string? RevokedByAccountId { get; set; }
    }

    private sealed class AlternateArtAwardRuleRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string AlternateArtId { get; set; } = string.Empty;
        /// <summary>rank-reached / season-final / master-champion-season-final / event</summary>
        public string Kind { get; set; } = string.Empty;
        public string SeasonId { get; set; } = string.Empty;
        public string EventId { get; set; } = string.Empty;
        public string MasterId { get; set; } = string.Empty;
        public int MinimumTierIndex { get; set; }
        public bool Active { get; set; } = true;
        public string CreatedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class UsernameChangeRequestRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string AccountId { get; set; } = string.Empty;
        public string CurrentUsername { get; set; } = string.Empty;
        public string RequestedUsername { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string Status { get; set; } = "pending";
        public string? ReviewedByAccountId { get; set; }
        public string? ReviewNote { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? ReviewedAt { get; set; }
    }

    private readonly object _gate = new();
    // Only one async login committer needs a worker while waiting for _gate.
    // This permit never replaces the shared lock or spans password work.
    private readonly SemaphoreSlim _loginCommit = new(1, 1);
    private readonly string _path;
    private readonly IReadOnlyList<L12PresetDeckDefinition> _officialDecks;
    private readonly IReadOnlyDictionary<string, L12CardDefinition> _officialCards;
    private readonly IReadOnlyDictionary<string, L12OfficialAlternateArtDefinition> _officialAlternateArts;
    private readonly L12SharedGalleryCatalog? _sharedGallery;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _officialCardProducts;
    private DataFile _state = null!;
    private bool _rollbackViewUnavailable;
    // A failed rollback must never publish the partially mutated object. This
    // guard applies to every state-backed read/auth/write, not just persistence.
    private DataFile _data
    {
        get => _rollbackViewUnavailable
            ? throw new L12PlatformStorageUnavailableException("平台已提交状态不可恢复")
            : _state;
        set
        {
            if (_rollbackViewUnavailable)
                throw new L12PlatformStorageUnavailableException("平台已提交状态不可恢复");
            _state = value;
        }
    }

    public event Action<IReadOnlyList<string>>? SessionsRevoked;

    internal Action? BeforeLoginPasswordVerificationForTesting { get; set; }

    public long Version
    {
        get { lock (_gate) return _data.BusinessVersion ?? _data.Version; }
    }

    public L12PlatformStore(string path, IReadOnlyList<L12PresetDeckDefinition>? officialDecks = null,
        IL12MfaCredentialProtector? mfaCredentialProtector = null,
        IReadOnlyDictionary<string, L12CardDefinition>? officialCards = null,
        IL12EmailSender? emailSender = null,
        bool? emailFeatureEnabled = null,
        IReadOnlyList<L12OfficialAlternateArtDefinition>? officialAlternateArts = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? officialCardProducts = null,
        L12SharedGalleryCatalog? sharedGallery = null)
    {
        _path = path;
        _officialDecks = officialDecks ?? [];
        _officialCards = officialCards ?? new Dictionary<string, L12CardDefinition>(StringComparer.OrdinalIgnoreCase);
        _officialAlternateArts = (officialAlternateArts ?? []).ToDictionary(row => row.Id,
            StringComparer.OrdinalIgnoreCase);
        _sharedGallery = sharedGallery;
        _officialCardProducts = officialCardProducts ??
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        _mfaCredentialProtector = mfaCredentialProtector ?? new L12UnavailableMfaCredentialProtector();
        // Legacy constructor parameters remain source-compatible but cannot enable retired email.
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _databasePath = PlatformDatabasePath(path);
        _data = LoadTransactionalState();
        PublishCommittedSessionActivity(PrepareCommittedSessionActivity(_data, _lastCommittedSnapshot));
        EnsureRootAdmin();
        EnsureUsernameModeration();
        EnsureUsernameChangeState();
        EnsureOperationsState();
        EnsureRankedState();
        EnsureSeasonLifecycleState();
        EnsureArticleState();
        EnsureSiteContentState();
        EnsureAlternateArtMetadataState();
    }

    /// <summary>
    /// 重复用户名的统一文案：不为"已存在"保留单独说法，否则等于把账号枚举的答案交给调用方。
    /// </summary>
    internal const string UnavailableUsernameMessage = "用户名不可用，请更换用户名或直接登录";

    public (bool Success, string Message, L12AccountView? Account, string? Token) Register(string username, string password)
        => RegisterCoreAsync(username, password, false).GetAwaiter().GetResult();

    public Task<(bool Success, string Message, L12AccountView? Account, string? Token)> RegisterAsync(
        string username, string password)
        => RegisterCoreAsync(username, password, true);

    private async Task<(bool Success, string Message, L12AccountView? Account, string? Token)> RegisterCoreAsync(
        string username, string password, bool asynchronous)
    {
        RequirePasswordWorkOutsideTransaction();
        username = username.Trim();
        var validation = ValidateCredentials(username, password);
        if (validation is not null) return (false, validation, null, null);
        var duplicate = false;
        lock (_gate)
        {
            duplicate = _data.Accounts.Any(row => string.Equals(row.Username, username, StringComparison.OrdinalIgnoreCase));
        }
        if (duplicate)
        {
            // 曾在这里补 20-40ms 随机延迟想掩盖时序差，2026-11-22 测服实测证明无效：
            // 新注册中位 1277ms、重复 190ms，差距来自整库 Save()，不是 PBKDF2。
            // 真正的收口在存储发布模型（见 docs/l12/STORAGE-PUBLISH-MODEL-EVALUATION.md），
            // 这里不再保留任何掩盖性延迟，避免"看起来已缓解"。
            return (false, UnavailableUsernameMessage, null, null);
        }
        L12PasswordCredentialFields credential;
        using (PasswordWorkBudget.Acquire())
        {
            BeforeRegistrationPasswordWorkForTesting?.Invoke();
            credential = L12PasswordCredential.Create(password);
        }
        lock (_gate)
        {
            // 走到这里已经算过一次口令派生，重复分支的耗时与新建账号一致，无需再补延迟。
            if (_data.Accounts.Any(row => string.Equals(row.Username, username, StringComparison.OrdinalIgnoreCase)))
                return (false, UnavailableUsernameMessage, null, null);
            var row = new AccountRow { Username = username, Role = "player" };
            ApplyPassword(row, credential);
            _data.Accounts.Add(row);
            var firstPreset = _data.Decks.Count;
            SeedOfficialDecks(row.Id);
            var token = IssueToken(row.Id);
            SaveRegistration(row.Id, firstPreset);
            return (true, "注册成功", ToView(row), token);
        }
    }

    public L12AuthenticationResult Login(string username, string password, L12LoginAttemptContext? context = null)
        => LoginCoreAsync(username, password, context, false, CancellationToken.None).GetAwaiter().GetResult();

    public Task<L12AuthenticationResult> LoginAsync(string username, string password,
        L12LoginAttemptContext? context = null, CancellationToken cancellationToken = default)
        => LoginCoreAsync(username, password, context, true, cancellationToken);

    private async Task<L12AuthenticationResult> LoginCoreAsync(string username, string password,
        L12LoginAttemptContext? context, bool asynchronous, CancellationToken cancellationToken)
    {
        RequirePasswordWorkOutsideTransaction();
        context ??= new L12LoginAttemptContext("store-login", "local", "/store/login");
        var normalizedUsername = username.Trim().ToLowerInvariant();
        var throttleKeys = LoginThrottleKeys(normalizedUsername, context.ClientKey);
        PasswordSnapshot? snapshot;
        lock (_gate)
        {
            var retryAfter = LoginRetryAfterSeconds(throttleKeys, DateTimeOffset.UtcNow);
            if (retryAfter > 0)
                return LoginThrottled(normalizedUsername, context, retryAfter);
            var row = _data.Accounts.FirstOrDefault(item =>
                string.Equals(item.Username, normalizedUsername, StringComparison.OrdinalIgnoreCase));
            snapshot = row is null || row.Disabled || row.Deleted ? null : PasswordSnapshot.Capture(row);
        }
        var verified = false;
        if (snapshot is not null)
        {
            bool VerifySnapshot()
            {
                BeforeLoginPasswordVerificationForTesting?.Invoke();
                return snapshot.Verify(password);
            }
            if (asynchronous)
            {
                // Cancellation only withdraws a waiting admission. Once CPU work
                // starts, retain this same lease until it truly completes, then
                // preserve the existing credential CAS and durable login commit.
                using (await PasswordWorkBudget.AcquireAsync(cancellationToken).ConfigureAwait(false))
                    verified = await Task.Run(VerifySnapshot, CancellationToken.None).ConfigureAwait(false);
            }
            else
            {
                using (PasswordWorkBudget.Acquire()) verified = VerifySnapshot();
            }
        }
        // Release CPU admission before waiting for persistence. A disconnect
        // after verification must not drop a failure or bypass either throttle.
        if (asynchronous) await _loginCommit.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            return CommitLogin(normalizedUsername, context, throttleKeys, snapshot, verified);
        }
        finally
        {
            if (asynchronous) _loginCommit.Release();
        }
    }

    private L12AuthenticationResult CommitLogin(string normalizedUsername, L12LoginAttemptContext context,
        string[] throttleKeys, PasswordSnapshot? snapshot, bool verified)
    {
        // Re-read every credential field and both throttle buckets under _gate.
        lock (_gate)
        {
            var now = DateTimeOffset.UtcNow;
            var retryAfter = LoginRetryAfterSeconds(throttleKeys, now);
            if (retryAfter > 0) return LoginThrottled(normalizedUsername, context, retryAfter);
            PruneLoginThrottles(now);
            var row = _data.Accounts.FirstOrDefault(item =>
                string.Equals(item.Username, normalizedUsername, StringComparison.OrdinalIgnoreCase));
            if (!verified || row is null || snapshot?.Matches(row) != true)
            {
                retryAfter = RegisterLoginFailure(throttleKeys, now);
                AddAuthenticationAudit(row is null ? null : ToView(row), normalizedUsername,
                    retryAfter > 0 ? "locked" : row?.Deleted == true ? "account-deleted"
                        : row?.Disabled == true ? "account-disabled" : "invalid-credentials",
                    context, "denied");
                SaveAccountChange(AccountWrite.LoginDenied);
                return retryAfter > 0
                    ? new(false, "登录尝试过多，请稍后重试", null, null,
                        "login_rate_limited", retryAfter)
                    : new(false, "用户名或密码错误", null, null, "authentication_failed", 0);
            }

            ClearLoginFailures(throttleKeys);
            var token = IssueToken(row.Id);
            AddAuthenticationAudit(ToView(row), normalizedUsername, "authenticated", context, "succeeded");
            SaveAccountChange(AccountWrite.Login);
            return new(true, "登录成功", ToView(row), token, "ok", 0);
        }
    }

    public L12AccountView? Authenticate(string? authorization)
        => AuthenticateSession(authorization)?.Account;

    public L12AuthenticatedSession? AuthenticateSession(string? authorization)
    {
        if (string.IsNullOrWhiteSpace(authorization) || !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
        return AuthenticateTokenSession(authorization[7..].Trim());
    }

    public L12AccountView? AuthenticateToken(string? token)
        => AuthenticateTokenSession(token)?.Account;

    public L12AuthenticatedSession? AuthenticateTokenSession(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var hash = HashToken(token.Trim());
        // The owner of a synchronous transaction must still see its staged input.
        // All other readers consume the one atomically published durable bundle.
        if (Monitor.IsEntered(_gate))
        {
            var now = DateTimeOffset.UtcNow;
            var session = _data.Sessions.FirstOrDefault(item => item.TokenHash == hash
                && item.RevokedAt is null && item.ExpiresAt > now);
            var account = session is null ? null : _data.Accounts.FirstOrDefault(row => row.Id == session.AccountId);
            return account is null || account.Disabled || account.Deleted
                ? null : new L12AuthenticatedSession(ToView(account), session!.Id);
        }
        return ReadCommittedAuthentication(hash);
    }

    public bool IsSessionActive(string sessionId)
        => ReadCommittedSessionActivity(sessionId);

    public bool AccountExists(string accountId)
    {
        lock (_gate) return _data.Accounts.Any(row => row.Id == accountId);
    }

    public IReadOnlyCollection<string> StatisticsExcludedAccountIds()
    {
        lock (_gate)
        {
            return _data.Accounts.Where(row => row.Disabled || row.Deleted)
                .Select(row => row.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    public IReadOnlyList<L12SessionView> Sessions(string accountId, string? currentSessionId = null)
    {
        lock (_gate)
        {
            var now = DateTimeOffset.UtcNow;
            return _data.Sessions.Where(row => row.AccountId == accountId
                    && row.RevokedAt is null && row.ExpiresAt > now)
                .OrderByDescending(row => row.CreatedAt)
                .Select(row => ToView(row, row.Id == currentSessionId)).ToArray();
        }
    }

    public L12SessionRevocationResult RevokeOwnSession(L12AuthenticatedSession actor, string sessionId,
        L12AdminAuditContext? context = null, bool dryRun = false)
        => RevokeSessionCore(actor.Account, actor.Account.Id, sessionId, context, dryRun);

    public L12SessionRevocationResult RevokeOwnSessions(L12AuthenticatedSession actor,
        L12AdminAuditContext? context = null, bool dryRun = false)
        => RevokeSessionsCore(actor.Account, actor.Account.Id, context, dryRun);

    public L12SessionRevocationResult RevokeOtherOwnSessions(L12AuthenticatedSession actor,
        L12AdminAuditContext? context = null, bool dryRun = false)
        => RevokeSessionsCore(actor.Account, actor.Account.Id, context, dryRun, actor.SessionId);

    public L12SessionRevocationResult RevokeAccountSession(L12AccountView actor, string accountId, string sessionId,
        L12AdminAuditContext? context = null, bool dryRun = false)
    {
        if (!L12Authorization.HasPermission(actor, L12Permission.AdminSessionsRevoke))
            return new L12SessionRevocationResult(false, sessionId, 0, false, []);
        return RevokeSessionCore(actor, accountId, sessionId, context, dryRun);
    }

    public L12SessionRevocationResult RevokeAccountSessions(L12AccountView actor, string accountId,
        L12AdminAuditContext? context = null, bool dryRun = false)
    {
        if (!L12Authorization.HasPermission(actor, L12Permission.AdminSessionsRevoke))
            return new L12SessionRevocationResult(false, null, 0, false, []);
        return RevokeSessionsCore(actor, accountId, context, dryRun);
    }

    public (bool Success, string Message) ChangePassword(string accountId, string currentPassword, string newPassword,
        string? currentSessionId = null)
    {
        RequirePasswordWorkOutsideTransaction();
        if (newPassword.Length is < 8 or > 128) return (false, "新密码长度需为 8–128 个字符");
        PasswordSnapshot snapshot;
        lock (_gate)
        {
            var row = _data.Accounts.FirstOrDefault(item => item.Id == accountId && !item.Disabled && !item.Deleted);
            if (row is null) return (false, "当前密码不正确");
            snapshot = PasswordSnapshot.Capture(row);
        }
        L12PasswordCredentialFields replacement;
        using (PasswordWorkBudget.Acquire())
        {
            BeforePasswordChangeVerificationForTesting?.Invoke();
            if (!snapshot.Verify(currentPassword)) return (false, "当前密码不正确");
            replacement = L12PasswordCredential.Create(newPassword);
        }
        string[] revokedSessionIds;
        lock (_gate)
        {
            var row = _data.Accounts.FirstOrDefault(item => item.Id == accountId);
            if (row is null || !snapshot.Matches(row)) return (false, "账号信息已更新，请重新登录后重试");
            ApplyPassword(row, replacement);
            row.MustChangePassword = false;
            var now = DateTimeOffset.UtcNow;
            var sessionsToRevoke = _data.Sessions.Where(session => session.AccountId == accountId
                && (string.IsNullOrWhiteSpace(currentSessionId) || session.Id != currentSessionId)
                && session.RevokedAt is null && session.ExpiresAt > now).ToArray();
            foreach (var session in sessionsToRevoke) session.RevokedAt = now;
            revokedSessionIds = sessionsToRevoke.Select(session => session.Id).ToArray();
            SaveAccountChange(AccountWrite.Password);
        }
        NotifySessionsRevoked(revokedSessionIds);
        return (true, revokedSessionIds.Length == 0 ? "密码已修改" : $"密码已修改，已撤销其他 {revokedSessionIds.Length} 个会话");
    }

    public (bool Success, string Message, L12AccountView? Account) ChangeUsername(string accountId,
        string currentPassword, string newUsername, string? currentSessionId = null)
    {
        RequirePasswordWorkOutsideTransaction();
        newUsername = newUsername.Trim();
        var validation = L12UsernamePolicy.Validate(newUsername);
        if (validation is not null) return (false, validation, null);
        PasswordSnapshot snapshot;
        lock (_gate)
        {
            var row = _data.Accounts.FirstOrDefault(item => item.Id == accountId && !item.Disabled && !item.Deleted);
            if (row is null) return (false, "当前密码不正确", null);
            snapshot = PasswordSnapshot.Capture(row);
        }
        using (PasswordWorkBudget.Acquire())
        {
            BeforeUsernameChangePasswordVerificationForTesting?.Invoke();
            if (!snapshot.Verify(currentPassword)) return (false, "当前密码不正确", null);
        }
        string[] revokedSessionIds;
        L12AccountView changedAccount;
        lock (_gate)
        {
            var row = _data.Accounts.FirstOrDefault(item => item.Id == accountId);
            if (row is null || !snapshot.Matches(row)) return (false, "账号信息已更新，请重新登录后重试", null);
            if (!row.MustChangeUsername) return (false, "当前账号无需强制修改用户名", ToView(row));
            if (_data.Accounts.Any(item => item.Id != accountId && !item.Deleted
                    && string.Equals(item.Username, newUsername, StringComparison.OrdinalIgnoreCase)))
                return (false, "用户名不可用，请更换用户名或直接登录", null);
            var previousPublicName = PublicUsername(row);
            row.Username = newUsername;
            row.MustChangeUsername = false;
            // 展示用名字的副本一起跟随（用户 2026-11-26：各处显示的名字都要变）。
            PropagateUsernameChangeLocked(row.Id, newUsername);
            AddAdminAudit(ToView(row), "account", "username-changed", row.Id,
                previousPublicName, newUsername, "玩家完成强制用户名更新");
            var now = DateTimeOffset.UtcNow;
            var sessionsToRevoke = _data.Sessions.Where(session => session.AccountId == accountId
                && (string.IsNullOrWhiteSpace(currentSessionId) || session.Id != currentSessionId)
                && session.RevokedAt is null && session.ExpiresAt > now).ToArray();
            foreach (var session in sessionsToRevoke) session.RevokedAt = now;
            revokedSessionIds = sessionsToRevoke.Select(session => session.Id).ToArray();
            changedAccount = ToView(row);
            Save();
            FlushUsernamePropagationLocked();
        }
        NotifySessionsRevoked(revokedSessionIds);
        return (true, revokedSessionIds.Length == 0 ? "用户名已修改"
            : $"用户名已修改，已撤销其他 {revokedSessionIds.Length} 个会话", changedAccount);
    }

    public IReadOnlyList<L12AccountView> Accounts()
    {
        lock (_gate) return _data.Accounts.OrderBy(row => row.CreatedAt).Select(ToView).ToArray();
    }

    public L12AccountView? Account(string accountId)
    {
        lock (_gate)
        {
            var row = _data.Accounts.FirstOrDefault(item => item.Id == accountId);
            return row is null ? null : ToView(row);
        }
    }

    public L12AudioPreferencesView UpdateAudioPreferences(string accountId, L12AudioPreferencesView value)
        => ApplyAudioPreferences(accountId, new(value.MusicEnabled, value.MusicVolume, value.SfxEnabled,
            value.SfxVolume, value.CardSize, value.Animation, value.MobileLayout, value.FontSize, value.Language));

    private static L12AudioPreferencesView AudioView(AccountRow row) =>
        new(row.MusicEnabled, row.MusicVolume, row.SfxEnabled, row.SfxVolume,
            row.CardSize, row.Animation, row.MobileLayout, NormalizeFontSize(row.FontSize), NormalizeLanguage(row.Language));

    internal L12AudioPreferencesView ApplyAudioPreferences(string accountId, L12AudioPreferencesUpdate value)
    {
        lock (_gate)
        {
            var row = _data.Accounts.First(item => item.Id == accountId && !item.Deleted && !item.Disabled);
            var current = AudioView(row);
            var size = value.CardSize ?? current.CardSize;
            var animation = value.Animation ?? current.Animation;
            var layout = value.MobileLayout ?? current.MobileLayout;
            var next = new L12AudioPreferencesView(
                value.MusicEnabled ?? current.MusicEnabled, Math.Clamp(value.MusicVolume ?? current.MusicVolume, 0, 1),
                value.SfxEnabled ?? current.SfxEnabled, Math.Clamp(value.SfxVolume ?? current.SfxVolume, 0, 1),
                size is "small" or "medium" or "large" ? size : "auto",
                animation is "off" or "fast" ? animation : "standard",
                layout is "on" or "off" ? layout : "auto",
                NormalizeFontSize(value.FontSize ?? current.FontSize),
                value.Language is "zh" or "en" or "ja" ? value.Language : current.Language);
            if (next == current)
            {
                // A second store may have committed since this instance was loaded.
                // Keep the deployment, read-only and revision guards without a write.
                if (_adminTransactionDepth == 0) VerifyUnchangedAudioRevision();
                return current;
            }
            SetAudio(row, next);
            if (TestRunAudioRowWrites && _adminTransactionDepth == 0)
                PersistTransactionalData(true, null, false, SaveEntry.Settings, row);
            else
                SaveAccountChange(AccountWrite.Preferences);
            return next;
        }
    }

    private void VerifyUnchangedAudioRevision()
    {
        using var deployment = EnterDeploymentMutation();
        if (!_storageWritable)
            throw new L12PlatformStorageUnavailableException(_storageIssue ?? "事务存储处于只读回退模式");
        long revision, finalized;
        try
        {
            using var connection = OpenDatabase(_databasePath, readOnly: true);
            using var transaction = connection.BeginTransaction(deferred: true);
            revision = ReadStorageRevision(connection, transaction);
            finalized = ReadLatestSeasonFinalizationRevision(connection, transaction);
        }
        catch (Exception error)
        {
            throw new L12PlatformStorageUnavailableException("无法确认设置版本", error);
        }
        var expected = _data.Version;
        if (revision == expected && finalized <= expected) return;
        RefreshTransactionalStateAfterConflict();
        if (expected < finalized)
            throw new L12SeasonFinalizationStaleWriteException(
                $"平台状态版本 {expected} 早于已完成赛季结算版本 {finalized}，请重试原操作");
        throw new L12PlatformStorageConflictException(expected, revision);
    }

    public string ResponsePreference(string accountId)
    {
        if (Monitor.IsEntered(_gate))
        {
            var row = _data.Accounts.FirstOrDefault(item => item.Id == accountId && !item.Deleted && !item.Disabled);
            return row is not null && L12GameEngine.IsValidResponseMode(row.ResponseMode)
                ? row.ResponseMode : L12GameEngine.DefaultResponseMode;
        }
        return ReadCommittedGameplayReads().ResponseModes.GetValueOrDefault(accountId,
            L12GameEngine.DefaultResponseMode);
    }

    internal string ApplyResponsePreference(string accountId, string mode, string operationId)
    {
        if (!L12GameEngine.IsValidResponseMode(mode) || string.IsNullOrWhiteSpace(operationId))
            throw new ArgumentException("响应设置投递载荷无效");
        lock (_gate)
        {
            var row = _data.Accounts.First(item => item.Id == accountId && !item.Deleted && !item.Disabled);
            if (row.ResponseModeOperationId == operationId)
            {
                if (!string.Equals(row.ResponseMode, mode, StringComparison.Ordinal))
                    throw new InvalidOperationException("响应设置幂等键与既有载荷冲突");
                return row.ResponseMode;
            }
            row.ResponseMode = mode;
            row.ResponseModeOperationId = operationId;
            SaveAccountChange(AccountWrite.Preferences);
            return row.ResponseMode;
        }
    }

    public IReadOnlyList<L12FriendView> FindPlayers(string accountId, string? search)
    {
        var query = (search ?? string.Empty).Trim();
        lock (_gate) return _data.Accounts.Where(row => row.Id != accountId && !row.Disabled && !row.Deleted)
            .Where(row => query.Length == 0 || row.Username.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(row => row.Username).Take(30).Select(row => ToFriendView(accountId, row)).ToArray();
    }

    public IReadOnlyList<L12FriendView> BlockedAccounts(string accountId)
    {
        lock (_gate) return _data.BlockedAccounts.Where(row => row.AccountId == accountId)
            .OrderByDescending(row => row.CreatedAt)
            .Select(row => _data.Accounts.FirstOrDefault(account => account.Id == row.BlockedAccountId))
            .Where(row => row is not null)
            .Select(row => new L12FriendView(row!.Id, PublicUsername(row), "blocked", "none", DateTimeOffset.UtcNow))
            .ToArray();
    }

    public (bool Success, string Message) BlockAccount(string accountId, string blockedAccountId)
    {
        if (accountId == blockedAccountId) return (false, "不能屏蔽自己");
        lock (_gate)
        {
            if (_data.Accounts.All(row => row.Id != blockedAccountId || row.Disabled || row.Deleted))
                return (false, "玩家不存在");
            if (_data.BlockedAccounts.Any(row => row.AccountId == accountId && row.BlockedAccountId == blockedAccountId))
                return (true, "该玩家已被屏蔽");
            var relation = FindFriendRow(accountId, blockedAccountId);
            if (relation is not null) _data.Friends.Remove(relation);
            _data.BlockedAccounts.Add(new BlockedAccountRow { AccountId = accountId, BlockedAccountId = blockedAccountId });
            SaveRelationships(blocksChanged: true);
            return (true, "已屏蔽该玩家");
        }
    }

    public bool UnblockAccount(string accountId, string blockedAccountId)
    {
        lock (_gate)
        {
            var rows = _data.BlockedAccounts.Where(row => row.AccountId == accountId && row.BlockedAccountId == blockedAccountId).ToArray();
            if (rows.Length == 0) return false;
            foreach (var row in rows) _data.BlockedAccounts.Remove(row);
            _data.Friends.RemoveAll(row => row.Status == "suppressed"
                && row.RequesterId == blockedAccountId && row.AddresseeId == accountId);
            SaveRelationships(blocksChanged: true);
            return true;
        }
    }

    public IReadOnlyList<L12FriendView> Friends(string accountId)
    {
        lock (_gate) return _data.Friends.Where(row => row.Status == "accepted"
                && (row.RequesterId == accountId || row.AddresseeId == accountId))
            .Select(row => row.RequesterId == accountId ? row.AddresseeId : row.RequesterId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(id => _data.Accounts.FirstOrDefault(account => account.Id == id))
            .Where(row => row is not null).Select(row => ToFriendView(accountId, row!))
            .OrderBy(row => row.Username).ToArray();
    }

    public IReadOnlyList<L12FriendView> FriendRequests(string accountId)
    {
        lock (_gate) return _data.Friends.Where(row =>
                (row.Status == "pending" && (row.RequesterId == accountId || row.AddresseeId == accountId))
                || (row.Status == "suppressed" && row.RequesterId == accountId))
            .OrderByDescending(row => row.CreatedAt).Select(row =>
            {
                var otherId = row.RequesterId == accountId ? row.AddresseeId : row.RequesterId;
                var other = _data.Accounts.First(account => account.Id == otherId);
                return new L12FriendView(other.Id, PublicUsername(other), "pending",
                    row.AddresseeId == accountId ? "incoming" : "outgoing", row.CreatedAt);
            }).ToArray();
    }

    public (bool Success, string Message) SendFriendRequest(string accountId, string targetAccountId)
    {
        if (accountId == targetAccountId) return (false, "不能添加自己为好友");
        lock (_gate)
        {
            if (_data.Accounts.All(row => row.Id != targetAccountId)) return (false, "玩家不存在");
            if (_data.BlockedAccounts.Any(row => row.AccountId == accountId && row.BlockedAccountId == targetAccountId))
                return (false, "请先取消屏蔽该玩家");
            var suppressed = _data.BlockedAccounts.Any(row => row.AccountId == targetAccountId && row.BlockedAccountId == accountId);
            var existing = FindFriendRow(accountId, targetAccountId);
            if (existing?.Status == "accepted") return (false, "你们已经是好友");
            if (existing?.Status is "pending" or "suppressed") return (false, "好友申请已存在");
            // Sender sees the same pending acknowledgement; a blocked receiver never
            // receives this row. Keeping the shadow row also makes repeat requests
            // indistinguishable and bounded to one per pair.
            _data.Friends.Add(new FriendRow { RequesterId = accountId, AddresseeId = targetAccountId,
                Status = suppressed ? "suppressed" : "pending" });
            SaveRelationships();
            return (true, "好友申请已发送");
        }
    }

    public (bool Success, string Message) ResolveFriendRequest(string accountId, string requesterId, bool accept)
    {
        lock (_gate)
        {
            var row = _data.Friends.FirstOrDefault(item => item.Status == "pending"
                && item.RequesterId == requesterId && item.AddresseeId == accountId);
            if (row is null) return (false, "好友申请不存在或已处理");
            if (_data.BlockedAccounts.Any(item => item.AccountId == accountId && item.BlockedAccountId == requesterId
                || item.AccountId == requesterId && item.BlockedAccountId == accountId))
                return (false, "好友申请不存在或已处理");
            if (accept)
            {
                row.Status = "accepted";
                row.UpdatedAt = DateTimeOffset.UtcNow;
            }
            else _data.Friends.Remove(row);
            SaveRelationships();
            return (true, accept ? "已成为好友" : "已拒绝好友申请");
        }
    }

    public bool RemoveFriend(string accountId, string friendId)
    {
        lock (_gate)
        {
            var row = FindFriendRow(accountId, friendId);
            if (row is null) return false;
            _data.Friends.Remove(row);
            SaveRelationships();
            return true;
        }
    }

    public bool AreFriends(string firstAccountId, string secondAccountId)
    {
        lock (_gate) return FindFriendRow(firstAccountId, secondAccountId)?.Status == "accepted";
    }

    public IReadOnlyList<L12AccountDeckView> Decks(string accountId)
    {
        lock (_gate)
        {
            var data = _data;
            var rows = data.Decks.Where(row => row.AccountId == accountId)
                .OrderByDescending(row => row.UpdatedAt).ToArray();
            PreflightRuntimeDeckProjection(data, rows.Select(row =>
                (CaptureDeckPayload(data, row), (string?)DeckBenchJson(row))));
            return rows.Select(ToView).ToArray();
        }
    }

    public L12AccountDeckView UpsertDeck(string accountId, L12PresetDeckDefinition deck)
    {
        lock (_gate)
        {
            _ = ResolveRepresentatives(null, deck);
            var appearances = PrepareDeckAlternateArtsLocked(accountId, deck);
            var row = _data.Decks.FirstOrDefault(item => item.AccountId == accountId
                && string.Equals(DeckNameKey(item.Name), DeckNameKey(deck.Name), StringComparison.Ordinal));
            var created = row is null;
            var expectedRevision = row?.Revision;
            if (row is null)
            {
                row = new DeckRow { AccountId = accountId, Name = deck.Name };
                _data.Decks.Add(row);
            }
            else row.Revision++;
            ApplyDeck(row, accountId, deck, appearances);
            try
            {
                if (created) SavePrivateDeckCreate(row);
                else SavePrivateDeckUpdate(row, expectedRevision!.Value);
            }
            catch (L12PrivateDeckMutationConflictException error)
            {
                throw new L12PlatformStorageConflictException(error);
            }
            return ToView(row);
        }
    }

    public L12DeckMutationResult CreateDeck(string accountId, L12PresetDeckDefinition deck)
    {
        lock (_gate)
        {
            if (_data.Decks.Any(item => item.AccountId == accountId
                    && string.Equals(DeckNameKey(item.Name), DeckNameKey(deck.Name), StringComparison.Ordinal)))
                return new("name_conflict");
            _ = ResolveRepresentatives(null, deck);
            var appearances = PrepareDeckAlternateArtsLocked(accountId, deck);
            var row = new DeckRow { AccountId = accountId, Name = deck.Name, Revision = 1 };
            ApplyDeck(row, accountId, deck, appearances);
            _data.Decks.Add(row);
            try { SavePrivateDeckCreate(row); }
            catch (L12PlatformStorageConflictException) { return new("storage_conflict"); }
            catch (L12PrivateDeckMutationConflictException error)
            {
                return new(error.Status, CurrentRevision: error.CurrentRevision);
            }
            return new("ok", ToView(row));
        }
    }

    public L12DeckMutationResult UpdateDeck(string accountId, string deckId, long expectedRevision,
        L12PresetDeckDefinition deck)
    {
        lock (_gate)
        {
            var row = _data.Decks.FirstOrDefault(item => item.AccountId == accountId
                && string.Equals(item.Id, deckId, StringComparison.Ordinal));
            if (row is null) return new("not_found");
            if (row.Revision != expectedRevision) return new("revision_conflict", CurrentRevision: row.Revision);
            if (_data.Decks.Any(item => item.AccountId == accountId && item != row
                    && string.Equals(DeckNameKey(item.Name), DeckNameKey(deck.Name), StringComparison.Ordinal)))
                return new("name_conflict");
            _ = ResolveRepresentatives(null, deck);
            var appearances = PrepareDeckAlternateArtsLocked(accountId, deck);
            row.Revision++;
            ApplyDeck(row, accountId, deck, appearances);
            try { SavePrivateDeckUpdate(row, expectedRevision); }
            catch (L12PlatformStorageConflictException) { return new("storage_conflict"); }
            catch (L12PrivateDeckMutationConflictException error)
            {
                return new(error.Status, CurrentRevision: error.CurrentRevision);
            }
            return new("ok", ToView(row));
        }
    }

    public L12DeckMutationResult DeleteDeck(string accountId, string deckId, long expectedRevision)
    {
        lock (_gate)
        {
            var row = _data.Decks.FirstOrDefault(item => item.AccountId == accountId
                && string.Equals(item.Id, deckId, StringComparison.Ordinal));
            if (row is null) return new("not_found");
            if (row.Revision != expectedRevision) return new("revision_conflict", CurrentRevision: row.Revision);
            _data.Decks.Remove(row);
            try { SavePrivateDeckDelete(accountId, deckId, expectedRevision); }
            catch (L12PlatformStorageConflictException) { return new("storage_conflict"); }
            catch (L12PrivateDeckMutationConflictException error)
            {
                return new(error.Status, CurrentRevision: error.CurrentRevision);
            }
            return new("ok");
        }
    }

    public bool DeleteDeck(string accountId, string name)
    {
        lock (_gate)
        {
            var row = _data.Decks.SingleOrDefault(item => item.AccountId == accountId
                && string.Equals(DeckNameKey(item.Name), DeckNameKey(name), StringComparison.Ordinal));
            if (row is not null)
            {
                _data.Decks.Remove(row);
                try { SavePrivateDeckDelete(accountId, row.Id, row.Revision); }
                catch (L12PrivateDeckMutationConflictException error)
                {
                    throw new L12PlatformStorageConflictException(error);
                }
            }
            return row is not null;
        }
    }

    private static List<string>? ResolveRepresentatives(List<string>? previous, L12PresetDeckDefinition deck)
    {
        var allowed = deck.CardIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (deck.RepresentativeCardIds is { } explicitIds
            && (explicitIds.Count > 3 || explicitIds.Any(id => string.IsNullOrWhiteSpace(id) || !allowed.Contains(id.Trim()))
                || explicitIds.Select(id => id.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != explicitIds.Count))
            throw new ArgumentException("代表卡必须是主牌库中不重复的最多三张卡");
        var chosen = deck.RepresentativeCardIds ?? previous;
        if (chosen is null || chosen.Count == 0) return null;
        var retained = chosen.Where(id => allowed.Contains(id.Trim()))
            .Select(id => deck.CardIds.First(card => string.Equals(card, id.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
        return retained.Count == 0 ? null : retained;
    }
    private void ApplyDeck(DeckRow row, string accountId, L12PresetDeckDefinition deck,
        (Dictionary<string, string> Selections, Dictionary<string, List<string>> Copies) appearances)
    {
        row.RepresentativeCardIds = ResolveRepresentatives(row.RepresentativeCardIds, deck);
        row.PayloadHash = string.Empty;
        row.BenchJson = "[]";
        row.Name = deck.Name;
        row.MasterId = deck.MasterId;
        row.CardIds = deck.CardIds.ToList();
        row.MoraleIds = deck.MoraleIds.ToList();
        row.SpecialIds = deck.SpecialIds.ToList();
        row.BenchIds = deck.BenchIds.ToList();
        var binding = ResolvePublicDeckBinding(accountId, deck, deck.PublicationId, deck.PublicationVersion);
        row.PublicationId = binding?.PublicationId;
        row.PublicationVersion = binding?.Version;
        row.AlternateArtSelections = appearances.Selections;
        row.AlternateArtCopies = appearances.Copies;
        row.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public bool SetRole(L12AccountView actor, string accountId, string role, L12AdminAuditContext? context = null)
    {
        role = role.Trim().ToLowerInvariant();
        if (!L12Authorization.IsKnownRole(role)) return false;
        lock (_gate)
        {
            var row = _data.Accounts.FirstOrDefault(item => item.Id == accountId);
            if (IsLastAdminDemotion(row, role))
            {
                AddAdminAudit(actor, "account", "role-denied", row!.Username, row.Role, role,
                    "必须至少保留一个启用的管理员账号", context);
                SaveFrom(SaveEntry.Admin, false);
                return false;
            }
            if (row is null || !CanSetRoleLocked(row, role)) return false;
            var previous = row.Role;
            row.Role = role;
            if (!string.Equals(previous, role, StringComparison.OrdinalIgnoreCase)) row.PermissionVersion++;
            AddAdminAudit(actor, "account", "role", row.Username, previous, role, null, context);
            SaveFrom(SaveEntry.Admin);
            return true;
        }
    }

    public bool CanSetRole(string accountId, string role)
    {
        role = role.Trim().ToLowerInvariant();
        if (!L12Authorization.IsKnownRole(role)) return false;
        lock (_gate)
        {
            var row = _data.Accounts.FirstOrDefault(item => item.Id == accountId);
            return CanSetRoleLocked(row, role);
        }
    }

    private bool CanSetRoleLocked(AccountRow? row, string role)
        => row is not null
           && !row.Deleted
           && !string.Equals(row.Username, "Admin", StringComparison.Ordinal)
           && !IsLastAdminDemotion(row, role);

    private bool IsLastAdminDemotion(AccountRow? row, string role)
        => row is not null
           && string.Equals(row.Role, "admin", StringComparison.OrdinalIgnoreCase)
           && !string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase)
            && _data.Accounts.Count(item => !item.Disabled && !item.Deleted
               && string.Equals(item.Role, "admin", StringComparison.OrdinalIgnoreCase)) <= 1;

    public IReadOnlyList<L12PublishedDeckView> PublishedDecks(string? viewerAccountId)
    {
        if (viewerAccountId is null)
            return GetOrCreatePublicReadCache("published-decks:anonymous", () => PublishedDecksCore(null));
        return PublishedDecksCore(viewerAccountId);
    }

    private IReadOnlyList<L12PublishedDeckView> PublishedDecksCore(string? viewerAccountId)
    {
        lock (_gate)
        {
            var data = _data;
            var rows = data.PublishedDecks.OrderByDescending(row => row.UpdatedAt).ToArray();
            PreflightRuntimeDeckProjection(data, rows.Select(row =>
                (CaptureDeckPayload(data, row), (string?)null)));
            return rows.Select(row => ToView(row, viewerAccountId)).ToArray();
        }
    }

    private PublishedDeckRow? FindPublishedDeck(string? reference)
    {
        var value = reference?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        var byId = _data.PublishedDecks.FirstOrDefault(item => item.Id == value);
        if (byId is not null) return byId;
        var code = value.Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        return code.Length == PublicDeckCodeLength && code.All(PublicDeckCodeAlphabet.Contains)
            ? _data.PublishedDecks.FirstOrDefault(item => string.Equals(item.PublicCode, code,
                StringComparison.OrdinalIgnoreCase))
            : null;
    }

    public L12PublishedDeckView? PublishedDeckByPublicCode(string publicCode, string? viewerAccountId)
    {
        lock (_gate)
        {
            var code = publicCode.Trim().Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
            if (code.Length != PublicDeckCodeLength || !code.All(PublicDeckCodeAlphabet.Contains)) return null;
            var row = _data.PublishedDecks.FirstOrDefault(item => string.Equals(item.PublicCode, code,
                StringComparison.OrdinalIgnoreCase));
            return row is null ? null : ToView(row, viewerAccountId);
        }
    }

    private static string CreateUniquePublicDeckCode(IEnumerable<string> existing)
    {
        var used = existing.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.ToUpperInvariant()).ToHashSet(StringComparer.Ordinal);
        for (var attempt = 0; attempt < 64; attempt++)
        {
            var code = string.Create(PublicDeckCodeLength, 0, static (span, _) =>
            {
                for (var index = 0; index < span.Length; index++)
                    span[index] = PublicDeckCodeAlphabet[RandomNumberGenerator.GetInt32(PublicDeckCodeAlphabet.Length)];
            });
            if (used.Add(code)) return code;
        }
        throw new InvalidOperationException("无法分配不重复的公开牌库短码");
    }

    public L12PublishedDeckView? PublishedDeck(string publicationId, string? viewerAccountId)
    {
        lock (_gate)
        {
            var row = FindPublishedDeck(publicationId);
            return row is null ? null : ToView(row, viewerAccountId);
        }
    }

    public L12PublishedDeckView? PublishDeck(string accountId, L12PresetDeckDefinition deck, string? publicationId)
    {
        lock (_gate)
        {
            var row = string.IsNullOrWhiteSpace(publicationId) ? null : FindPublishedDeck(publicationId);
            if (row is not null && row.OwnerId != accountId) row = null;
            if (!string.IsNullOrWhiteSpace(publicationId) && row is null) return null;
            _ = ResolveRepresentatives(null, deck);
            var appearances = PrepareDeckAlternateArtsLocked(accountId, deck);
            row ??= _data.PublishedDecks.FirstOrDefault(item => item.OwnerId == accountId
                && string.Equals(item.Name, deck.Name, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                row = new PublishedDeckRow
                {
                    OwnerId = accountId,
                    PublicCode = CreateUniquePublicDeckCode(_data.PublishedDecks.Select(item => item.PublicCode)),
                    CreatedAt = DateTimeOffset.UtcNow,
                };
                _data.PublishedDecks.Add(row);
            }
            row.RepresentativeCardIds = ResolveRepresentatives(row.RepresentativeCardIds, deck);
            row.PayloadHash = string.Empty;
            row.Name = deck.Name;
            row.MasterId = deck.MasterId;
            row.CardIds = deck.CardIds.ToList();
            row.MoraleIds = deck.MoraleIds.ToList();
            row.SpecialIds = deck.SpecialIds.ToList();
            row.AlternateArtSelections = appearances.Selections;
            row.AlternateArtCopies = appearances.Copies;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            Save();
            return ToView(row, accountId);
        }
    }

    public bool DeletePublishedDeck(string accountId, string publicationId)
    {
        lock (_gate)
        {
            var target = FindPublishedDeck(publicationId);
            var removed = target is not null && target.OwnerId == accountId && _data.PublishedDecks.Remove(target);
            if (removed)
            {
                Save();
            }
            return removed;
        }
    }

    public L12PublishedDeckView? TogglePublishedDeckLike(string accountId, string publicationId)
    {
        using var deployment = EnterDeploymentMutation();
        lock (_gate)
        {
            var row = FindPublishedDeck(publicationId);
            if (row is null) return null;
            var liked = ToggleStoredPublishedDeckLike(accountId, row.Id);
            if (liked)
            {
                if (!row.LikedByAccountIds.Contains(accountId)) row.LikedByAccountIds.Add(accountId);
            }
            else row.LikedByAccountIds.Remove(accountId);
            return ToView(row, accountId);
        }
    }

    public L12PublishedDeckView? RecordPublishedDeckCopy(string publicationId, string? viewerAccountId)
    {
        using var deployment = EnterDeploymentMutation();
        lock (_gate)
        {
            var row = FindPublishedDeck(publicationId);
            if (row is null) return null;
            row.Copies = IncrementStoredPublishedDeckCounter(row.Id, "copies");
            return ToView(row, viewerAccountId);
        }
    }

    public L12PublishedDeckView? RecordPublishedDeckView(string publicationId, string? viewerAccountId)
    {
        using var deployment = EnterDeploymentMutation();
        lock (_gate)
        {
            var row = FindPublishedDeck(publicationId);
            if (row is null) return null;
            row.Views = IncrementStoredPublishedDeckCounter(row.Id, "views");
            return ToView(row, viewerAccountId);
        }
    }

    public bool SetRole(string accountId, string role)
        => SetRole(new L12AccountView("system", "系统", "admin", DateTimeOffset.UtcNow, false), accountId, role);

    public L12BugReportView AddBug(L12AccountView? account, string title, string description, string page,
        string? roomCode, string? matchId, string version, L12BugDiagnosticView? diagnostic = null,
        L12ClientConnectionDiagnosticView? clientDiagnostic = null,
        L12ConnectionClaimDiagnosticView? connectionDiagnostic = null)
    {
        var clientVersion = L12RuntimeBuildVersion.NormalizeClient(version);
        var build = L12RuntimeBuildVersion.Capture();
        var row = new BugRow
        {
            ReporterId = account?.Id,
            ReporterName = account?.Username ?? "匿名玩家",
            Title = string.IsNullOrWhiteSpace(title) ? "未命名问题" : title.Trim()[..Math.Min(title.Trim().Length, 100)],
            Description = description.Trim()[..Math.Min(description.Trim().Length, 5000)],
            Page = page.Trim()[..Math.Min(page.Trim().Length, 300)],
            RoomCode = roomCode,
            MatchId = matchId,
            Version = clientVersion,
            ClientVersion = clientVersion,
            ServerVersion = build.ServerRelease,
            EngineVersion = build.EngineVersion,
            Diagnostic = diagnostic,
            ClientDiagnostic = NormalizeClientDiagnostic(clientDiagnostic, page, roomCode, matchId),
            ConnectionDiagnostic = connectionDiagnostic,
        };
        row.History.Add(NewBugAudit(account, "created", null, "new", "提交 Bug 反馈"));
        lock (_gate) { _data.BugReports.Insert(0, row); Save(); }
        return ToView(row);
    }

    public IReadOnlyList<L12BugReportView> Bugs(string? status, string? priority = null, string? assignee = null, string? search = null)
    {
        lock (_gate) return _data.BugReports
            .Where(row => MatchesBugQuery(row, status, priority, assignee, search))
            .OrderByDescending(row => row.CreatedAt).Select(ToView).ToArray();
    }

    internal int OpenBugCount()
    {
        lock (_gate) return _data.BugReports.Count(row => !IsTerminalBugStatus(row.Status));
    }

    public L12BugReportView? UpdateBug(L12AccountView actor, string id, string? status, string? priority,
        string? assignee, string? notes, string? comment = null, L12AdminAuditContext? context = null,
        string? fixCommit = null, string? regressionTest = null, string? deployedVersion = null,
        string? duplicateOf = null, string? closureDisposition = null, bool validateOnly = false)
    {
        lock (_gate)
        {
            var row = _data.BugReports.FirstOrDefault(item => item.Id == id);
            if (row is null) return null;
            var nextStatus = IsBugStatus(status) ? status! : row.Status;
            var nextFixCommit = NormalizeBugEvidence(fixCommit, row.FixCommit);
            var nextRegressionTest = NormalizeBugEvidence(regressionTest, row.RegressionTest);
            var nextDeployedVersion = NormalizeBugEvidence(deployedVersion, row.DeployedVersion);
            var nextDuplicateOf = NormalizeBugEvidence(duplicateOf, row.DuplicateOf);
            var nextClosureDisposition = NormalizeBugEvidence(closureDisposition, row.ClosureDisposition);
            var wasTerminal = IsTerminalBugStatus(row.Status);
            var willBeTerminal = IsTerminalBugStatus(nextStatus);
            var enteringClosure = willBeTerminal
                && (!wasTerminal || !string.Equals(row.ClosureDisposition, nextClosureDisposition,
                    StringComparison.Ordinal));

            if (nextClosureDisposition == "data_corrected_verified")
                RequireDataCorrectionInputShape(fixCommit, regressionTest, deployedVersion,
                    duplicateOf, closureDisposition);

            if (!willBeTerminal && closureDisposition is not null
                && !string.IsNullOrWhiteSpace(nextClosureDisposition))
                throw new L12BugClosureValidationException("bug_closure_disposition_without_closure",
                    "只有关闭反馈时才能选择关闭类型。");
            if (willBeTerminal && (!wasTerminal || row.ClosureDisposition is not null
                    || closureDisposition is not null))
                ValidateBugClosure(row, nextStatus, nextClosureDisposition, nextFixCommit, nextRegressionTest,
                    nextDeployedVersion, nextDuplicateOf, comment, enteringClosure);
            if (validateOnly) return ToView(row);

            var changed = false;
            if (IsBugStatus(status) && row.Status != status)
            {
                row.History.Add(NewBugAudit(actor, "status", row.Status, status, null));
                row.Status = status!;
                changed = true;
            }
            if (priority is "low" or "normal" or "high" or "critical"
                && row.Priority != priority)
            {
                row.History.Add(NewBugAudit(actor, "priority", row.Priority, priority, null));
                row.Priority = priority;
                changed = true;
            }
            var nextAssignee = string.IsNullOrWhiteSpace(assignee) ? null : assignee.Trim();
            if (!string.Equals(row.Assignee, nextAssignee, StringComparison.Ordinal))
            {
                row.History.Add(NewBugAudit(actor, "assignee", row.Assignee, nextAssignee, null));
                row.Assignee = nextAssignee;
                changed = true;
            }
            var nextNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            if (!string.Equals(row.AdminNotes, nextNotes, StringComparison.Ordinal))
            {
                row.History.Add(NewBugAudit(actor, "notes", row.AdminNotes, nextNotes, null));
                row.AdminNotes = nextNotes;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(comment))
            {
                var commentAction = enteringClosure && nextClosureDisposition == "data_corrected_verified"
                    ? "data-correction-proof" : "comment";
                row.History.Add(NewBugAudit(actor, commentAction, null, null,
                    comment.Trim()[..Math.Min(comment.Trim().Length, 2000)]));
                changed = true;
            }
            changed |= UpdateBugEvidence(row, actor, "fix-commit", row.FixCommit, fixCommit, value => row.FixCommit = value);
            changed |= UpdateBugEvidence(row, actor, "regression-test", row.RegressionTest, regressionTest, value => row.RegressionTest = value);
            changed |= UpdateBugEvidence(row, actor, "deployed-version", row.DeployedVersion, deployedVersion, value => row.DeployedVersion = value);
            changed |= UpdateBugEvidence(row, actor, "duplicate-of", row.DuplicateOf, duplicateOf, value => row.DuplicateOf = value);
            var appliedDisposition = willBeTerminal ? nextClosureDisposition : null;
            var requestedDisposition = appliedDisposition ?? (row.ClosureDisposition is null ? null : string.Empty);
            changed |= UpdateBugEvidence(row, actor, "closure-disposition", row.ClosureDisposition,
                requestedDisposition, value => row.ClosureDisposition = value);
            if (enteringClosure && IsVerifiedBugDisposition(appliedDisposition))
            {
                var verifiedAt = DateTimeOffset.UtcNow;
                changed |= UpdateBugEvidence(row, actor, "verified-by", row.VerifiedBy, actor.Username,
                    value => row.VerifiedBy = value);
                row.History.Add(NewBugAudit(actor, "verified-at", row.VerifiedAt?.ToString("O"),
                    verifiedAt.ToString("O"), null));
                row.VerifiedAt = verifiedAt;
                changed = true;
            }
            else if (!willBeTerminal || !IsVerifiedBugDisposition(appliedDisposition))
            {
                changed |= UpdateBugEvidence(row, actor, "verified-by", row.VerifiedBy, string.Empty,
                    value => row.VerifiedBy = value);
                if (row.VerifiedAt is not null)
                {
                    row.History.Add(NewBugAudit(actor, "verified-at", row.VerifiedAt.Value.ToString("O"), null, null));
                    row.VerifiedAt = null;
                    changed = true;
                }
            }
            if (!changed) return ToView(row);
            row.UpdatedAt = DateTimeOffset.UtcNow;
            AddAdminAudit(actor, "bug", "update", row.Id, null, row.Status,
                string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(), context);
            SaveFrom(SaveEntry.Admin);
            return ToView(row);
        }
    }

    private void ValidateBugClosure(BugRow row, string targetStatus, string? disposition, string? fixCommit,
        string? regressionTest, string? deployedVersion, string? duplicateOf, string? comment,
        bool enteringClosure)
    {
        if (disposition == "data_corrected_verified")
        {
            ValidateDataCorrectionClosure(row, targetStatus, fixCommit, regressionTest,
                deployedVersion, duplicateOf, comment, enteringClosure);
            return;
        }
        if (disposition is not ("fixed_verified" or "duplicate" or "rejected"))
            throw new L12BugClosureValidationException("bug_closure_disposition_required",
                "请选择关闭类型：修复已复测、重复反馈或不成立或证据不足。");
        if (disposition == "fixed_verified")
        {
            if (string.IsNullOrWhiteSpace(fixCommit) || string.IsNullOrWhiteSpace(regressionTest)
                || string.IsNullOrWhiteSpace(deployedVersion))
                throw new L12BugClosureValidationException("bug_closure_evidence_required",
                    "修复已复测需要填写修复提交、命名回归测试和当前已上线版本。");
            if (!string.IsNullOrWhiteSpace(duplicateOf))
                throw new L12BugClosureValidationException("bug_closure_evidence_conflict",
                    "修复已复测不能同时标记为重复反馈。");
            return;
        }
        if (disposition == "duplicate")
        {
            if (string.IsNullOrWhiteSpace(duplicateOf)
                || string.Equals(duplicateOf, row.Id, StringComparison.OrdinalIgnoreCase)
                || !_data.BugReports.Any(item => string.Equals(item.Id, duplicateOf,
                    StringComparison.OrdinalIgnoreCase)))
                throw new L12BugClosureValidationException("bug_duplicate_target_invalid",
                    "重复反馈必须关联到另一个真实存在的 Bug 编号。");
            return;
        }
        if (!string.IsNullOrWhiteSpace(duplicateOf))
            throw new L12BugClosureValidationException("bug_closure_evidence_conflict",
                "不成立或证据不足不能同时标记为重复反馈。");
        if (enteringClosure && string.IsNullOrWhiteSpace(comment))
            throw new L12BugClosureValidationException("bug_closure_reason_required",
                "请用一句话说明不成立或证据不足的原因。");
    }

    private static bool IsBugStatus(string? status)
        => status is "new" or "decision" or "implementation" or "retest" or "deploy" or "closed"
            or "confirmed" or "in-progress" or "resolved";

    private static bool IsTerminalBugStatus(string? status) => status is "closed" or "resolved";

    private static string? NormalizeBugEvidence(string? requested, string? current)
    {
        if (requested is null) return current;
        var trimmed = requested.Trim();
        return trimmed.Length == 0 ? null : trimmed[..Math.Min(trimmed.Length, 500)];
    }

    private static bool UpdateBugEvidence(BugRow row, L12AccountView actor, string action,
        string? current, string? requested, Action<string?> apply)
    {
        if (requested is null) return false;
        var next = string.IsNullOrWhiteSpace(requested) ? null : requested.Trim()[..Math.Min(requested.Trim().Length, 500)];
        if (string.Equals(current, next, StringComparison.Ordinal)) return false;
        row.History.Add(NewBugAudit(actor, action, current, next, null));
        apply(next);
        return true;
    }

    public string GetContent(string key, string fallback = "")
    {
        lock (_gate)
        {
            var entry = _data.ContentEntries.FirstOrDefault(row => string.Equals(row.Key, key, StringComparison.OrdinalIgnoreCase));
            var stored = entry?.PublishedValue ?? _data.Content.GetValueOrDefault(key, fallback);
            var projected = ProjectEffectiveRuleContent(key, stored, DateTimeOffset.UtcNow);
            return string.Equals(key, "rules.center", StringComparison.OrdinalIgnoreCase)
                ? HydrateRuleCenterMedia(projected) : projected;
        }
    }

    public void SetContent(string key, string value)
    {
        lock (_gate)
        {
            value = NormalizeRuleRulingProducts(key, value);
            _data.Content[key] = value;
            var entry = EnsureContentEntry(key);
            entry.DraftValue = value;
            entry.PublishedValue = value;
            entry.Status = "published";
            SaveFrom(SaveEntry.Admin);
        }
    }

    public L12ContentEntryView GetContentEntry(string key)
    {
        lock (_gate)
        {
            if (!IsContentKeyAllowed(key)) throw new ArgumentException($"内容键不在白名单中：{key}");
            var canonical = ContentKeys().First(item => string.Equals(item, key.Trim(), StringComparison.OrdinalIgnoreCase));
            var row = FindContentEntry(canonical);
            if (row is not null) return ToView(row);
            var published = _data.Content.GetValueOrDefault(canonical, string.Empty);
            return new L12ContentEntryView(canonical, published, published, "published", null, null, null, null);
        }
    }

    public L12ContentEntryView SaveContentDraft(L12AccountView actor, string key, string value,
        L12AdminAuditContext? context = null, long? expectedVersion = null)
    {
        lock (_gate)
        {
            if (!IsContentKeyAllowed(key)) throw new ArgumentException($"内容键不在白名单中：{key}");
            var canonical = ContentKeys().First(item => string.Equals(item, key.Trim(), StringComparison.OrdinalIgnoreCase));
            var existing = FindContentEntry(canonical);
            if (expectedVersion.HasValue && expectedVersion.Value != (existing?.Version ?? 0))
                throw new L12ContentStateConflictException("内容草稿已被其他管理员修改，未覆盖最新内容；当前编辑已保留，可继续编辑后提交");
            value = NormalizeRuleRulingProducts(canonical, value);
            ValidateSiteContentValue(canonical, value, false);
            var row = EnsureContentEntry(canonical);
            var previous = row.DraftValue;
            row.DraftValue = value;
            row.Status = row.DraftValue == row.PublishedValue ? "published" : "draft";
            row.UpdatedBy = actor.Username;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.Version++;
            AddAdminAudit(actor, "content", "save-draft", canonical, previous, value, null, context);
            SaveFrom(SaveEntry.Admin);
            return ToView(row);
        }
    }

    public L12ContentEntryView PublishContent(L12AccountView actor, string key,
        L12AdminAuditContext? context = null)
    {
        var payload = CaptureContentPublish([key]);
        PublishContentBatch(actor, payload, context);
        return GetContentEntry(key);
    }

    public L12EffectReviewView SaveEffectReview(L12AccountView actor, string cardId, string? abilityId,
        string status, string? note, string? structureHash = null, L12AdminAuditContext? context = null)
    {
        if (status is not ("unreviewed" or "human-assisted" or "confirmed" or "rejected"))
            throw new ArgumentException("无效的审查状态", nameof(status));
        lock (_gate)
        {
            var row = _data.EffectReviews.FirstOrDefault(item =>
                string.Equals(item.CardId, cardId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.AbilityId, abilityId, StringComparison.OrdinalIgnoreCase));
            var previous = row?.Status;
            if (row is null)
            {
                row = new EffectReviewRow { CardId = cardId, AbilityId = abilityId };
                _data.EffectReviews.Add(row);
            }
            row.Status = status;
            row.Note = note?.Trim() ?? string.Empty;
            row.Reviewer = actor.Username;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.StructureHash = structureHash?.Trim() ?? string.Empty;
            AddAdminAudit(actor, "effect", "review", abilityId is null ? cardId : $"{cardId}/{abilityId}",
                previous, status, row.Note, context);
            SaveFrom(SaveEntry.Admin);
            return ToView(row);
        }
    }

    public L12AtomicCardEffect ApplyEffectReviews(L12AtomicCardEffect effect)
    {
        lock (_gate)
        {
            var cardReview = _data.EffectReviews.LastOrDefault(row => row.AbilityId is null
                && string.Equals(row.CardId, effect.CardId, StringComparison.OrdinalIgnoreCase));
            var migrated = false;
            var abilities = effect.Abilities.Select(ability =>
            {
                var review = _data.EffectReviews.LastOrDefault(row => string.Equals(row.CardId, effect.CardId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(row.AbilityId, ability.AbilityId, StringComparison.OrdinalIgnoreCase));
                if (review is null && !string.IsNullOrWhiteSpace(ability.LegacyAbilityId))
                {
                    review = _data.EffectReviews.LastOrDefault(row => string.Equals(row.CardId, effect.CardId, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(row.AbilityId, ability.LegacyAbilityId, StringComparison.OrdinalIgnoreCase)
                        && string.IsNullOrWhiteSpace(row.StructureHash));
                    if (review is not null)
                    {
                        review.AbilityId = ability.AbilityId;
                        review.StructureHash = ability.StructureHash;
                        migrated = true;
                    }
                }
                if (review is not null && !string.IsNullOrWhiteSpace(review.StructureHash)
                    && !string.Equals(review.StructureHash, ability.StructureHash, StringComparison.OrdinalIgnoreCase))
                    review = null;
                return review is null ? ability : ability with { ReviewStatus = review.Status, ReviewSource = $"后台人工确认：{review.Reviewer}" };
            }).ToArray();
            if (migrated) SaveFrom(SaveEntry.Admin);
            var status = cardReview?.Status ?? L12EffectReviewAggregation.CardStatus(abilities, effect.ReviewStatus);
            var source = cardReview is null
                ? L12EffectReviewAggregation.CardSource(abilities, effect.ReviewSource)
                : $"后台人工确认：{cardReview.Reviewer}";
            return effect with { Abilities = abilities, ReviewStatus = status, ReviewSource = source };
        }
    }

    public L12AtomicEffectPage ApplyEffectReviews(L12AtomicEffectPage page)
        => page with { Items = page.Items.Select(ApplyEffectReviews).ToArray() };

    public IReadOnlyList<L12AdminAuditView> AdminAudit(string? category = null, int limit = 200,
        string? outcome = null, string? actorId = null, string? commandId = null, string? correlationId = null)
    {
        try { return QueryAdminAudit(category, limit, outcome, actorId, commandId, correlationId); }
        catch (Microsoft.Data.Sqlite.SqliteException error)
        { throw new L12PlatformStorageUnavailableException("完整审计账本当前不可读", error); }
    }

    public void RecordAuthorizationDenied(L12AccountView? actor, L12AdminAuditContext context,
        string permission, string reason)
    {
        lock (_gate)
        {
            AddAdminAudit(actor, "security", "denied", context.RequestPath ?? "admin-api", null, null,
                reason, context with { Permission = permission, Reason = reason, Outcome = "denied" });
            SaveFrom(SaveEntry.Admin, businessChange: false, auditOutcome: true);
        }
    }

    public void RecordAdminRead(L12AccountView actor, L12Permission permission, string category,
        string action, string target, L12AdminAuditContext context, CancellationToken cancellationToken = default)
    {
        if (!L12Authorization.HasPermission(actor, permission))
            throw new UnauthorizedAccessException("当前账号没有读取该管理资源的权限");
        cancellationToken.ThrowIfCancellationRequested();
        if (Monitor.IsEntered(_gate))
        {
            // An owning command keeps its staged audit and existing atomic commit.
            AddAdminAudit(actor, category, action, target, null, null, "read",
                context with
                {
                    Permission = L12Authorization.Key(permission),
                    Outcome = "succeeded",
                    Reason = "read",
                });
            SaveFrom(SaveEntry.Admin, false);
            return;
        }
        AppendCommittedReadAudit(actor, permission, category, action, target, context, cancellationToken);
    }

    public void RecordCommandOutcome(L12AccountView actor, L12AdminAuditContext context,
        string commandType, string scope, string reason)
    {
        lock (_gate)
        {
            AddAdminAudit(actor, "command", commandType, scope, null, null, reason,
                context with { Reason = reason });
            SaveFrom(SaveEntry.Admin, businessChange: false, auditOutcome: true);
        }
    }

    private void EnsureRootAdmin()
    {
        lock (_gate)
        {
            var changed = false;
            foreach (var account in _data.Accounts)
            {
                var migratedRole = string.Equals(account.Role, "admin", StringComparison.OrdinalIgnoreCase)
                    ? "admin"
                    : "player";
                if (string.Equals(account.Role, migratedRole, StringComparison.Ordinal)) continue;
                account.Role = migratedRole;
                account.PermissionVersion++;
                changed = true;
            }
            var configuredPassword = Environment.GetEnvironmentVariable("L12_ADMIN_PASSWORD");
            var row = _data.Accounts.FirstOrDefault(item => string.Equals(item.Username, "Admin", StringComparison.Ordinal));
            if (row is null)
            {
                _data.Accounts.Add(CreateAccount("Admin",
                    string.IsNullOrWhiteSpace(configuredPassword) ? "L12master" : configuredPassword, "admin"));
                SaveFrom(SaveEntry.Maintenance);
            }
            else
            {
                if (!string.Equals(row.Role, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    row.Role = "admin";
                    row.PermissionVersion++;
                    changed = true;
                }
                if (!string.IsNullOrWhiteSpace(configuredPassword) && !Verify(configuredPassword, row))
                {
                    SetPassword(row, configuredPassword);
                    changed = true;
                }
                if (changed) SaveFrom(SaveEntry.Maintenance);
            }
        }
    }

    private void EnsureUsernameModeration()
    {
        lock (_gate)
        {
            var changed = false;
            foreach (var account in _data.Accounts.Where(account => !account.Deleted
                         && !string.Equals(account.Username, "Admin", StringComparison.Ordinal)))
            {
                var mustChange = L12UsernamePolicy.RequiresChange(account.Username);
                if (account.MustChangeUsername == mustChange) continue;
                account.MustChangeUsername = mustChange;
                changed = true;
            }
            if (changed) SaveFrom(SaveEntry.Maintenance);
        }
    }

    private static string? ValidateCredentials(string username, string password)
    {
        var usernameValidation = L12UsernamePolicy.Validate(username);
        if (usernameValidation is not null) return usernameValidation;
        if (password.Length is < 8 or > 128) return "密码长度需为 8–128 个字符";
        return null;
    }

    private static AccountRow CreateAccount(string username, string password, string role)
    {
        var row = new AccountRow { Username = username, Role = role };
        SetPassword(row, password);
        return row;
    }

    private static void SetPassword(AccountRow row, string password)
    {
        var credential = L12PasswordCredential.Create(password);
        ApplyPassword(row, credential);
    }

    private static void ApplyPassword(AccountRow row, L12PasswordCredentialFields credential)
    {
        row.Salt = credential.Salt;
        row.PasswordHash = credential.PasswordHash;
        row.PasswordAlgorithm = credential.Algorithm;
        row.PasswordIterations = credential.Iterations;
        row.PasswordCredentialVersion = credential.Version;
    }

    private static bool Verify(string password, AccountRow row)
    {
        try
        {
            return L12PasswordCredential.Verify(password, row.PasswordHash, row.Salt, row.PasswordAlgorithm,
                row.PasswordIterations, row.PasswordCredentialVersion, L12PasswordCredential.MaximumReadIterations);
        }
        catch { return false; }
    }

    private string IssueToken(string accountId)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var now = DateTimeOffset.UtcNow;
        PruneSessions(now);
        var existing = _data.Sessions.Where(row => row.AccountId == accountId
                && row.RevokedAt is null && row.ExpiresAt > now)
            .OrderByDescending(row => row.CreatedAt).Skip(3).ToHashSet();
        _data.Sessions.RemoveAll(existing.Contains);
        var permissionVersion = _data.Accounts.FirstOrDefault(row => row.Id == accountId)?.PermissionVersion ?? 1;
        _data.Sessions.Add(new SessionRow
        {
            TokenHash = HashToken(token),
            AccountId = accountId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(30),
            PermissionVersion = permissionVersion,
        });
        return token;
    }

    private L12SessionRevocationResult RevokeSessionCore(L12AccountView actor, string accountId, string sessionId,
        L12AdminAuditContext? context, bool dryRun)
    {
        L12SessionRevocationResult result;
        lock (_gate)
        {
            var audit = (context ?? new L12AdminAuditContext("store")) with
            {
                Outcome = dryRun ? "dry-run" : "succeeded",
            };
            var account = _data.Accounts.FirstOrDefault(row => row.Id == accountId);
            var row = _data.Sessions.FirstOrDefault(item => item.Id == sessionId && item.AccountId == accountId);
            if (account is null || row is null)
            {
                AddAdminAudit(actor, "session", "revoke", $"{accountId}/{sessionId}", null, null,
                    "session-not-found", audit with { Outcome = "rejected", Reason = "session-not-found" });
                SaveRevocation(actor.Id == accountId);
                return new L12SessionRevocationResult(false, sessionId, 0, false, []);
            }

            var inactive = row.RevokedAt is not null || row.ExpiresAt <= DateTimeOffset.UtcNow;
            if (inactive)
            {
                AddAdminAudit(actor, "session", "revoke", $"{accountId}/{sessionId}", null, null,
                    "already-revoked", audit with { Reason = "already-revoked" });
                SaveRevocation(actor.Id == accountId);
                return new L12SessionRevocationResult(true, sessionId, 0, true, []);
            }

            if (dryRun)
            {
                AddAdminAudit(actor, "session", "revoke", $"{account.Username}/{sessionId}", "active", "active",
                    "dry-run", audit with { Reason = "dry-run" });
                SaveRevocation(actor.Id == accountId);
                return new L12SessionRevocationResult(true, sessionId, 0, false, []);
            }

            row.RevokedAt = DateTimeOffset.UtcNow;
            AddAdminAudit(actor, "session", "revoke", $"{account.Username}/{sessionId}", "active", "revoked",
                context?.Reason, audit);
            SaveRevocation(actor.Id == accountId);
            result = new L12SessionRevocationResult(true, sessionId, 1, false, [sessionId]);
        }
        NotifySessionsRevoked(result.RevokedSessionIds);
        return result;
    }

    private L12SessionRevocationResult RevokeSessionsCore(L12AccountView actor, string accountId,
        L12AdminAuditContext? context, bool dryRun, string? excludedSessionId = null)
    {
        L12SessionRevocationResult result;
        lock (_gate)
        {
            var audit = (context ?? new L12AdminAuditContext("store")) with
            {
                Outcome = dryRun ? "dry-run" : "succeeded",
            };
            var account = _data.Accounts.FirstOrDefault(row => row.Id == accountId);
            if (account is null)
            {
                AddAdminAudit(actor, "session", "revoke-all", accountId, null, null, "account-not-found",
                    audit with { Outcome = "rejected", Reason = "account-not-found" });
                SaveRevocation(actor.Id == accountId);
                return new L12SessionRevocationResult(false, null, 0, false, []);
            }

            var now = DateTimeOffset.UtcNow;
            var active = _data.Sessions.Where(row => row.AccountId == accountId
                && (excludedSessionId is null || row.Id != excludedSessionId)
                && row.RevokedAt is null && row.ExpiresAt > now).ToArray();
            if (dryRun)
            {
                AddAdminAudit(actor, "session", "revoke-all", account.Username, null, null,
                    $"dry-run:{active.Length}", audit with { Reason = "dry-run" });
                SaveRevocation(actor.Id == accountId);
                return new L12SessionRevocationResult(true, null, 0, active.Length == 0, []);
            }

            foreach (var session in active) session.RevokedAt = now;
            var revokedIds = active.Select(row => row.Id).ToArray();
            var action = excludedSessionId is null ? "revoke-all" : "revoke-others";
            AddAdminAudit(actor, "session", action, account.Username, active.Length.ToString(), "0",
                active.Length == 0 ? "already-revoked" : context?.Reason,
                active.Length == 0 ? audit with { Reason = "already-revoked" } : audit);
            SaveRevocation(actor.Id == accountId);
            result = new L12SessionRevocationResult(true, null, revokedIds.Length, revokedIds.Length == 0, revokedIds);
        }
        NotifySessionsRevoked(result.RevokedSessionIds);
        return result;
    }

    private void NotifySessionsRevoked(IReadOnlyList<string> sessionIds)
    {
        if (sessionIds.Count == 0) return;
        if (!DeferSessionRevocations(sessionIds)) DispatchCommittedSessionRevocations(sessionIds);
    }

    private void PruneSessions(DateTimeOffset now)
    {
        var revokedCutoff = now.AddDays(-30);
        _data.Sessions.RemoveAll(row => row.ExpiresAt <= now
            || row.RevokedAt is { } revokedAt && revokedAt < revokedCutoff);
    }

    private void SeedOfficialDecks(string accountId)
    {
        var configuredIds = _data.OperationsConfig?.DefaultPresetDeckIds ?? [];
        foreach (var deck in _officialDecks.Where(deck => configuredIds.Contains(deck.MasterId,
                     StringComparer.OrdinalIgnoreCase)))
        {
            _data.Decks.Add(new DeckRow
            {
                AccountId = accountId,
                Name = deck.Name,
                MasterId = deck.MasterId,
                CardIds = deck.CardIds.ToList(),
                MoraleIds = deck.MoraleIds.ToList(),
                SpecialIds = deck.SpecialIds.ToList(),
            });
        }
    }

    private static string HashToken(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    // Only the result of the static masking policy depends solely on the
    // immutable name. Weak keys never keep a retired name or account alive.
    // The exception for the administrator must be reevaluated on every call.
    private static readonly ConditionalWeakTable<string, string> MaskedAccountNames = new();

    private static string PublicUsername(AccountRow row)
        => string.Equals(row.Username, "Admin", StringComparison.Ordinal) && row.Role == "admin"
            ? row.Username
            : MaskedAccountNames.GetValue(row.Username, static name => L12UsernamePolicy.PublicName(name));

    private static string NormalizeLanguage(string? value) => value is "en" or "ja" ? value : "zh";

    private static string NormalizeFontSize(string? value)
        => value is "large" or "extra-large" ? value : "standard";

    private static L12AccountView ToView(AccountRow row) => new(row.Id, PublicUsername(row), row.Role, row.CreatedAt,
        row.PublicHistory, row.PermissionVersion, row.Disabled, row.DisabledAt, row.DisabledReason,
        row.MustChangePassword, row.MustChangeUsername, row.Deleted, row.DeletedAt, MaskEmail(row.Email), row.EmailVerifiedAt is not null,
        AudioView(row),
        // 账号列表/详情都要能看出赛事资质状态（用户 2026-11-27：批准之后在
        // 「账号、权限与会话」看不出这个用户到底有没有资质）。
        row.TournamentEligibility?.Status ?? "none") { DirectorGranted = row.DirectorGranted };
    private L12FriendView ToFriendView(string viewerId, AccountRow row)
    {
        var blocked = _data.BlockedAccounts.Any(item => item.AccountId == viewerId && item.BlockedAccountId == row.Id);
        var relation = FindFriendRow(viewerId, row.Id);
        if (relation?.Status == "suppressed" && relation.RequesterId != viewerId) relation = null;
        var direction = relation is null ? "none" : relation.AddresseeId == viewerId ? "incoming" : "outgoing";
        return new L12FriendView(row.Id, PublicUsername(row), blocked ? "blocked" : relation?.Status == "suppressed" ? "pending" : relation?.Status ?? "none", blocked ? "none" : direction,
            relation?.CreatedAt ?? row.CreatedAt);
    }

    private FriendRow? FindFriendRow(string firstAccountId, string secondAccountId)
        => _data.Friends.FirstOrDefault(row => (row.RequesterId == firstAccountId && row.AddresseeId == secondAccountId)
            || (row.RequesterId == secondAccountId && row.AddresseeId == firstAccountId));
    private L12AccountDeckView ToView(DeckRow row)
    {
        var payload = ExpandRuntimeDeckPayload(_data, CaptureDeckPayload(_data, row), DeckBenchJson(row));
        return new(row.Name, row.MasterId, payload.MainCards, payload.MoraleCards, payload.SpecialCards, row.UpdatedAt,
            new Dictionary<string, string>(row.AlternateArtSelections ?? [], StringComparer.OrdinalIgnoreCase),
            (row.AlternateArtCopies ?? []).ToDictionary(item => item.Key,
                item => (IReadOnlyList<string>)item.Value.ToArray(), StringComparer.OrdinalIgnoreCase),
            ExpandCards(DeckBenchJson(row)), row.PublicationId, row.PublicationVersion, row.Id, row.Revision, row.RepresentativeCardIds?.ToArray());
    }
    private L12PublishedDeckView ToView(PublishedDeckRow row, string? viewerAccountId)
    {
        var owner = _data.Accounts.FirstOrDefault(account => account.Id == row.OwnerId);
        var author = owner is null ? "已注销玩家" : PublicUsername(owner);
        var payload = ExpandRuntimeDeckPayload(_data, CaptureDeckPayload(_data, row));
        // Public views never expose the owner's alternate-art choices; only the ledger keeps
        // them (published_decks.*_json) for play. The owner's own deck view carries them.
        var deck = new L12AccountDeckView(row.Name, row.MasterId, payload.MainCards, payload.MoraleCards,
            payload.SpecialCards, row.UpdatedAt,
            PublicationId: viewerAccountId == row.OwnerId ? row.Id : null,
            PublicationVersion: viewerAccountId == row.OwnerId ? row.Version : null, RepresentativeCardIds: row.RepresentativeCardIds?.ToArray());
        return new L12PublishedDeckView(row.Id, row.PublicCode, row.OwnerId, author, deck, row.Views, row.LikedByAccountIds.Count, row.Copies,
            viewerAccountId is not null && row.LikedByAccountIds.Contains(viewerAccountId), row.CreatedAt, row.UpdatedAt);
    }
    private static L12BugReportView ToView(BugRow row) => new(row.Id, row.ReporterId, row.ReporterName, row.Title, row.Description,
        row.Page, row.RoomCode, row.MatchId, row.Version, row.Status, row.Priority, row.Assignee, row.AdminNotes,
        row.History.OrderByDescending(item => item.CreatedAt).Select(ToView).ToArray(), row.CreatedAt, row.UpdatedAt,
        row.Diagnostic, row.ClientVersion ?? row.Version, row.ServerVersion ?? "legacy-unknown",
        row.EngineVersion ?? "legacy-unknown", row.ClientDiagnostic, row.ConnectionDiagnostic, row.FixCommit,
        row.RegressionTest, row.DeployedVersion, row.VerifiedBy, row.VerifiedAt, row.DuplicateOf,
        row.ClosureDisposition);

    private static L12BugReportView ToSummaryView(BugRow row) => new(row.Id, row.ReporterId, row.ReporterName, row.Title, row.Description,
        row.Page, row.RoomCode, row.MatchId, row.Version, row.Status, row.Priority, row.Assignee, row.AdminNotes,
        Array.Empty<L12BugAuditView>(), row.CreatedAt, row.UpdatedAt,
        null, row.ClientVersion ?? row.Version, row.ServerVersion ?? "legacy-unknown",
        row.EngineVersion ?? "legacy-unknown", null, null, row.FixCommit,
        row.RegressionTest, row.DeployedVersion, row.VerifiedBy, row.VerifiedAt, row.DuplicateOf,
        row.ClosureDisposition);

    private static L12ClientConnectionDiagnosticView? NormalizeClientDiagnostic(
        L12ClientConnectionDiagnosticView? value, string page, string? roomCode, string? matchId)
    {
        if (value is null) return null;
        static string Text(string? input, int limit, string fallback = "unknown")
        {
            var normalized = input?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? fallback : normalized[..Math.Min(limit, normalized.Length)];
        }
        static string State(string? input, params string[] allowed)
        {
            var normalized = input?.Trim().ToLowerInvariant();
            return normalized is not null && allowed.Contains(normalized, StringComparer.Ordinal)
                ? normalized : "unknown";
        }
        static string? CloseReason(string? input)
        {
            var normalized = input?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(normalized)) return null;
            return normalized switch
            {
                "authentication rejected" or "authentication-rejected" => "authentication-rejected",
                "connection rejected" or "connection-rejected" => "connection-rejected",
                "password-change-required" => "password-change-required",
                "duplicate-hello" => "duplicate-hello",
                "connection superseded" or "connection-superseded" => "connection-superseded",
                "server stopped" or "server-stopped" => "server-stopped",
                _ => "unknown",
            };
        }
        return new L12ClientConnectionDiagnosticView(value.CapturedAt,
            Text(page, 300, "/"), State(value.HttpStatus, "ok", "maintenance", "unreachable", "unknown"),
            value.HttpStatusCode is >= 100 and <= 599 ? value.HttpStatusCode : null,
            State(value.ApiStatus, "authenticated", "missing-token", "rejected", "unknown-response", "unreachable", "unknown"),
            value.ApiStatusCode is >= 100 and <= 599 ? value.ApiStatusCode : null,
            State(value.WebSocketReadyState, "connecting", "open", "closing", "closed", "absent", "unknown"),
            value.CloseCode is >= 1000 and <= 4999 ? value.CloseCode : null, CloseReason(value.CloseReason),
            value.LastHeartbeatAt, value.LastPongAt, Math.Clamp(value.RetryCount, 0, 1000),
            string.IsNullOrWhiteSpace(roomCode) ? null : Text(roomCode, 32, string.Empty),
            string.IsNullOrWhiteSpace(matchId) ? null : Text(matchId, 100, string.Empty),
            value.ConnectionGeneration is >= 0 ? value.ConnectionGeneration : null,
            State(value.RecoveryPhase, "idle", "opening-websocket", "authenticating", "session-claimed",
                "snapshot-received", "snapshot-mismatch", "snapshot-acknowledged", "authentication-rejected",
                "superseded", "disconnected", "unknown"),
            State(value.AuthenticationState, "authenticated", "missing-token", "rejected", "unknown-response",
                "unreachable", "unknown"),
            State(value.MaintenanceState, "active", "inactive", "unknown"));
    }
    private static L12BugAuditView ToView(BugAuditRow row) => new(row.Id, row.ActorId, row.ActorName, row.Action,
        row.FromValue, row.ToValue, row.Comment, row.CreatedAt);
    private static L12AdminAuditView ToView(AdminAuditRow row) => new(row.Id, row.ActorId, row.ActorName,
        row.Category, row.Action, row.Target, row.FromValue, row.ToValue, row.Comment, row.CreatedAt,
        row.CorrelationId, row.Outcome, row.Permission, row.Reason, row.CommandId, row.IdempotencyKey,
        row.DryRun, row.ExpectedVersion, row.RequestMethod, row.RequestPath);
    private static L12SessionView ToView(SessionRow row, bool current) => new(row.Id, row.CreatedAt,
        row.ExpiresAt, current, row.AuthStrength, row.PermissionVersion);
    private static L12ContentEntryView ToView(ContentRow row) => new(row.Key, row.DraftValue, row.PublishedValue,
        row.Status, row.UpdatedBy, row.UpdatedAt, row.PublishedBy, row.PublishedAt, row.Version,
        row.PublishedVersionId, row.RollbackVersionId);
    private static L12EffectReviewView ToView(EffectReviewRow row) => new(row.CardId, row.AbilityId, row.Status,
        row.Note, row.Reviewer, row.UpdatedAt, row.StructureHash);

    private ContentRow EnsureContentEntry(string key)
    {
        var row = _data.ContentEntries.FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase));
        if (row is not null) return row;
        var published = _data.Content.GetValueOrDefault(key, string.Empty);
        row = new ContentRow { Key = key, DraftValue = published, PublishedValue = published, Status = "published" };
        _data.ContentEntries.Add(row);
        return row;
    }

    private void AddAdminAudit(L12AccountView? actor, string category, string action, string target,
        string? fromValue, string? toValue, string? comment, L12AdminAuditContext? context = null)
    {
        _data.AdminAudit.Add(new AdminAuditRow
        {
            ActorId = actor?.Id ?? string.Empty,
            ActorName = actor?.Username ?? "匿名请求",
            Category = category,
            Action = action,
            Target = target,
            FromValue = fromValue,
            ToValue = toValue,
            Comment = comment,
            CorrelationId = context?.CorrelationId,
            Outcome = context?.Outcome ?? "succeeded",
            Permission = context?.Permission,
            Reason = context?.Reason,
            CommandId = context?.CommandId,
            IdempotencyKey = context?.IdempotencyKey,
            DryRun = context?.DryRun ?? false,
            ExpectedVersion = context?.ExpectedVersion,
            RequestMethod = context?.RequestMethod,
            RequestPath = context?.RequestPath,
        });
        if (_data.AdminAudit.Count > 5000)
            _data.AdminAudit = _data.AdminAudit.OrderByDescending(row => row.CreatedAt).Take(5000).ToList();
    }

    private static BugAuditRow NewBugAudit(L12AccountView? actor, string action, string? fromValue,
        string? toValue, string? comment) => new()
    {
        ActorId = actor?.Id,
        ActorName = actor?.Username ?? "匿名玩家",
        Action = action,
        FromValue = fromValue,
        ToValue = toValue,
        Comment = comment,
    };

    private static bool MatchesBugSearch(BugRow row, string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return true;
        var query = search.Trim();
        return new[] { row.Id, row.ReporterName, row.Title, row.Description, row.Page, row.RoomCode, row.MatchId, row.Assignee }
            .Any(value => value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true);
    }

    private static DataFile Load(string path)
    {
        try
        {
            return DeserializeData(File.ReadAllText(path));
        }
        catch { return new DataFile(); }
    }

    private void Save(bool businessChange = true) => SaveFrom(SaveEntry.Other, businessChange);

    private void SaveFrom(SaveEntry entry, bool businessChange = true, bool auditOutcome = false)
    {
        if (_adminTransactionDepth > 0)
        {
            _adminTransactionSaveRequested = true;
            _adminTransactionBusinessChanged |= businessChange;
            return;
        }
        PersistData(businessChange, entry, auditOutcome);
    }

    private void PersistData(bool businessChange, SaveEntry entry, bool auditOutcome = false)
        => PersistTransactionalData(businessChange, null, privateDeckObjectWrite: false, entry, auditOutcome: auditOutcome);
}
