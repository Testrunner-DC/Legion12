using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TwelveLegions.Server;

public sealed record L12SeasonConfig(
    string Id,
    string Name,
    string Status,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt);

public sealed record L12SeasonDisasterPoolConfig(
    IReadOnlyList<string> CardIds,
    bool AnnihilationLocked = true);

public sealed record L12CardRestrictionConfig(
    string CardId,
    int MaxCopies,
    string? Reason = null,
    string? MasterId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? ExcludedMasterIds = null)
{
    public static L12CardRestrictionConfig? Resolve(IReadOnlyList<L12CardRestrictionConfig> rules,
        string cardId, string masterId)
    {
        L12CardRestrictionConfig? general = null;
        foreach (var rule in rules)
        {
            if (!string.Equals(rule.CardId, cardId, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.IsNullOrWhiteSpace(rule.MasterId)) general = rule;
            else if (string.Equals(rule.MasterId, masterId, StringComparison.OrdinalIgnoreCase)) return rule;
        }
        return general?.ExcludedMasterIds?.Contains(masterId, StringComparer.OrdinalIgnoreCase) == true
            ? null : general;
    }
}

public sealed record L12MatchModeConfig(string Id, string Name, bool Enabled);

public sealed record L12DefaultRoomConfig(
    string MatchModeId,
    string Spectating,
    string HandVisibility,
    string DisasterMode);

public sealed record L12MaintenanceConfig(
    bool Enabled,
    string Message,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int AdvanceBroadcastHours = 2,
    int ExpectedDurationHours = 2);

public sealed record L12ImmediateMaintenanceView(
    bool Enabled,
    int ExpectedDurationHours,
    DateTimeOffset? StartedAt = null);

public sealed record L12AnnouncementConfig(
    string Id,
    string Content,
    bool Enabled,
    int SortOrder = 0,
    DateTimeOffset? StartsAt = null,
    DateTimeOffset? EndsAt = null);

public sealed record L12EffectiveAnnouncementView(
    string Id,
    string Content,
    int SortOrder,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt);

public sealed record L12OperationsConfigPayload(
    L12SeasonConfig Season,
    L12SeasonDisasterPoolConfig DisasterPool,
    IReadOnlyList<L12CardRestrictionConfig> CardRestrictions,
    IReadOnlyList<string> DefaultPresetDeckIds,
    L12DefaultRoomConfig DefaultRoomConfig,
    IReadOnlyList<L12MatchModeConfig> MatchModes,
    IReadOnlyDictionary<string, bool> FeatureFlags,
    L12MaintenanceConfig Maintenance,
    IReadOnlyList<L12AnnouncementConfig>? Announcements = null);

public sealed record L12EffectiveMaintenanceView(
    bool Enabled,
    bool Active,
    bool EntryBlocked,
    string Status,
    string Message,
    string BroadcastMessage,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int AdvanceBroadcastHours,
    int ExpectedDurationHours,
    bool ImmediateActive = false,
    DateTimeOffset? ImmediateStartedAt = null,
    int? ImmediateExpectedDurationHours = null);

public sealed record L12EffectiveOperationsPolicyView(
    long Version,
    L12SeasonConfig Season,
    IReadOnlyList<string> DisasterCardIds,
    IReadOnlyList<L12MatchModeConfig> MatchModes,
    L12DefaultRoomConfig DefaultRoomConfig,
    bool SeasonDisasterModeAvailable,
    IReadOnlyList<L12CardRestrictionConfig> CardRestrictions,
    IReadOnlyList<string> DefaultPresetDeckIds,
    L12EffectiveMaintenanceView Maintenance,
    IReadOnlyList<L12EffectiveAnnouncementView>? Announcements = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<L12CardRestrictionConfig>? RankedCardRestrictions = null);

public sealed record L12OperationsPolicySnapshot(
    long Version,
    string VersionId,
    L12SeasonConfig Season,
    IReadOnlyList<string> DisasterCardIds,
    IReadOnlyList<L12CardRestrictionConfig> CardRestrictions,
    IReadOnlyList<string> DefaultPresetDeckIds,
    L12DefaultRoomConfig DefaultRoomConfig,
    IReadOnlyList<L12MatchModeConfig> MatchModes,
    IReadOnlyDictionary<string, bool> FeatureFlags,
    L12MaintenanceConfig Maintenance,
    IReadOnlyList<L12AnnouncementConfig>? Announcements = null,
    L12ImmediateMaintenanceView? ImmediateMaintenance = null)
{
    public bool IsMatchModeEnabled(string? modeId)
        => MatchModes.Any(mode => mode.Enabled
            && string.Equals(mode.Id, modeId, StringComparison.OrdinalIgnoreCase));

    public bool IsFeatureEnabled(string featureId)
        => !FeatureFlags.TryGetValue(featureId, out var enabled) || enabled;

    public bool IsMaintenanceActive(DateTimeOffset now)
        => Maintenance.Enabled
           && (Maintenance.StartsAt is null || Maintenance.StartsAt <= now)
           && (Maintenance.EndsAt is null || Maintenance.EndsAt > now);

    public bool IsNewGameEntryBlocked(DateTimeOffset now)
        => ImmediateMaintenance?.Enabled == true
           || Maintenance.Enabled
              && (Maintenance.StartsAt is null || now >= Maintenance.StartsAt.Value.AddHours(-1))
              && (Maintenance.EndsAt is null || now < Maintenance.EndsAt);

    public bool IsMaintenanceBroadcastVisible(DateTimeOffset now)
        => Maintenance.Enabled && Maintenance.StartsAt is { } starts
           && now >= starts.AddHours(-Math.Max(1, Maintenance.AdvanceBroadcastHours))
           && (Maintenance.EndsAt is null || now < Maintenance.EndsAt);

    public string MaintenanceBroadcastMessage()
        => Maintenance.StartsAt is not { } starts ? Maintenance.Message
            : $"服务器将于北京时间{starts.ToOffset(TimeSpan.FromHours(8)):HH:mm}开始维护，维护将持续约{ScheduledDurationText(starts)}，敬请注意！";

    private string ScheduledDurationText(DateTimeOffset starts)
    {
        // Historical plans also carry a manual estimate. The actual window takes precedence.
        if (Maintenance.EndsAt is not { } ends || ends <= starts)
            return $"{Math.Max(1, Maintenance.ExpectedDurationHours)}个小时";
        var minutes = (long)Math.Ceiling((ends - starts).TotalMinutes);
        var hours = minutes / 60;
        if (hours == 0) return $"{minutes} 分钟";
        return minutes % 60 == 0 ? $"{hours}个小时" : $"{hours} 小时 {minutes % 60} 分钟";
    }

    public string ImmediateMaintenanceBroadcastMessage()
        => $"当前服务器维护中，预计维护时间为{Math.Clamp(ImmediateMaintenance?.ExpectedDurationHours ?? 1, 1, 168)}小时。";

    public IReadOnlyList<L12EffectiveAnnouncementView> ActiveAnnouncements(DateTimeOffset now)
        => (Announcements ?? [])
            .Where(item => item.Enabled && !string.IsNullOrWhiteSpace(item.Content)
                && (item.StartsAt is null || item.StartsAt <= now)
                && (item.EndsAt is null || item.EndsAt > now))
            .OrderBy(item => item.SortOrder).ThenBy(item => item.Id, StringComparer.OrdinalIgnoreCase)
            .Select(item => new L12EffectiveAnnouncementView(item.Id, item.Content, item.SortOrder,
                item.StartsAt, item.EndsAt)).ToArray();

    public bool IsSeasonDisasterModeAvailable(DateTimeOffset now)
        => string.Equals(Season.Status, "active", StringComparison.OrdinalIgnoreCase)
           && (Season.StartsAt is null || Season.StartsAt <= now)
           && (Season.EndsAt is null || Season.EndsAt > now)
           && DisasterCardIds.Count >= 9
           && string.Equals(DisasterCardIds[^1], L12ActiveDisasterRules.AnnihilationCardId,
               StringComparison.OrdinalIgnoreCase);

    // Keep release dates out of persistent season rules, tournaments and friendly rooms.
    private static readonly DateTimeOffset JanuaryRelease = new(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(8));
    internal bool JanuaryCardsLocked(DateTimeOffset now)
        => now < JanuaryRelease || string.Equals(Season.Id, "T03", StringComparison.OrdinalIgnoreCase);

    internal IReadOnlyList<L12CardRestrictionConfig> RankedRestrictionsAt(DateTimeOffset now)
    {
        if (!JanuaryCardsLocked(now)) return CardRestrictions;
        // A master-specific exception must not override the release date.
        const string reason = "2027年1月1日起的新赛季开放排位";
        return [
            .. CardRestrictions.Where(rule =>
                !string.Equals(rule.CardId, "EX02-0001", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(rule.CardId, "S03-01M1", StringComparison.OrdinalIgnoreCase)),
            new("EX02-0001", 0, $"宝藏猎人，{reason}"),
            new("S03-01M1", 0, $"哪吒，{reason}")
        ];
    }

    internal L12OperationsPolicySnapshot ForRankedMatch(DateTimeOffset now)
        => ForRankedMatch() with { CardRestrictions = RankedRestrictionsAt(now).ToArray() };

    public L12OperationsPolicySnapshot ForRankedMatch()
        => ScopeFor("ranked", "season", useCardRestrictions: true, useSeasonDisasterPool: true);

    public L12OperationsPolicySnapshot ForCasualMatch()
        => ScopeFor("casual", "all", useCardRestrictions: false, useSeasonDisasterPool: false);

    public L12OperationsPolicySnapshot ForFriendlyRoom(bool useCardRestrictions, string disasterMode)
        => ScopeFor("friendly", disasterMode is "all" or "random" or "season" or "none" ? disasterMode : "all",
            useCardRestrictions, useSeasonDisasterPool: disasterMode == "season");

    public L12OperationsPolicySnapshot ForSandbox(string disasterMode)
        => ScopeFor("sandbox", disasterMode is "all" or "random" or "custom" or "none"
                ? disasterMode : throw new ArgumentOutOfRangeException(nameof(disasterMode)),
            useCardRestrictions: false, useSeasonDisasterPool: false);

    private L12OperationsPolicySnapshot ScopeFor(string matchModeId, string disasterMode,
        bool useCardRestrictions, bool useSeasonDisasterPool)
        => this with
        {
            DisasterCardIds = useSeasonDisasterPool ? DisasterCardIds.ToArray() : [],
            CardRestrictions = useCardRestrictions ? CardRestrictions.ToArray() : [],
            DefaultRoomConfig = DefaultRoomConfig with
            {
                MatchModeId = matchModeId,
                DisasterMode = disasterMode,
            },
        };
}

internal static class L12OperationsPolicyDefaults
{
    public static L12OperationsPolicySnapshot FromCatalog(L12Catalog catalog)
        => new(
            0,
            "builtin-default",
            new L12SeasonConfig("S01", "S01", "active", null, null),
            Enumerable.Range(1, 10).Select(number => $"S01-DS{number:00}")
                .Where(catalog.Cards.ContainsKey).ToArray(),
            [],
            catalog.PresetDecks.Select(deck => deck.MasterId)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            new L12DefaultRoomConfig("casual", "public", "request", "all"),
            [new L12MatchModeConfig("casual", "休闲对战", true),
                new L12MatchModeConfig("ranked", "排位对战", true)],
            new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
            {
                ["publicDecks"] = true,
                ["tournaments"] = true,
            },
            new L12MaintenanceConfig(false, string.Empty, null, null, 2, 2));
}

public sealed record L12OperationsConfigView(
    long Version,
    string VersionId,
    L12OperationsConfigPayload Config,
    string UpdatedBy,
    DateTimeOffset UpdatedAt,
    L12ImmediateMaintenanceView? ImmediateMaintenance = null,
    IReadOnlyDictionary<string, long>? SectionRevisions = null,
    IReadOnlyDictionary<string, long>? FieldRevisions = null);

public sealed record L12OperationsConfigVersionView(
    string Id,
    long Version,
    string Action,
    L12OperationsConfigPayload Config,
    string ActorId,
    string ActorName,
    string Reason,
    DateTimeOffset CreatedAt,
    L12ImmediateMaintenanceView? ImmediateMaintenance = null,
    string? Section = null,
    long? SectionRevision = null,
    IReadOnlyList<string>? ChangedFields = null);

public sealed record L12OperationsSectionPayload(
    L12DefaultRoomConfig? DefaultRoomConfig = null,
    IReadOnlyList<L12MatchModeConfig>? MatchModes = null,
    IReadOnlyDictionary<string, bool>? FeatureFlags = null,
    L12MaintenanceConfig? Maintenance = null,
    IReadOnlyList<L12AnnouncementConfig>? Announcements = null);

public sealed record L12OperationsSectionView(
    string Section,
    long Revision,
    long OperationsVersion,
    string VersionId,
    L12OperationsSectionPayload Config,
    IReadOnlyDictionary<string, long> FieldRevisions,
    string UpdatedBy,
    DateTimeOffset UpdatedAt);

public sealed record L12OperationsSectionVersionView(
    string Id,
    string Section,
    long Revision,
    long OperationsVersion,
    string Action,
    L12OperationsSectionPayload Config,
    IReadOnlyList<string> ChangedFields,
    string ActorId,
    string ActorName,
    string Reason,
    DateTimeOffset CreatedAt);

public sealed record L12OperationsSectionPreviewView(
    bool Valid,
    string Section,
    long CurrentRevision,
    long NextRevision,
    L12OperationsSectionPayload Normalized,
    IReadOnlyDictionary<string, long> ExpectedFieldRevisions,
    IReadOnlyList<string> Changes,
    IReadOnlyList<string> Warnings);

public sealed record L12OperationsSectionOperationView(
    bool Applied,
    L12OperationsSectionView Current,
    L12OperationsSectionVersionView? HistoryEntry,
    IReadOnlyList<string> Changes);

public sealed record L12OperationsConfigPreviewView(
    bool Valid,
    long CurrentVersion,
    long NextVersion,
    L12OperationsConfigPayload Normalized,
    IReadOnlyList<string> Changes,
    IReadOnlyList<string> Warnings);

public sealed record L12OperationsConfigOperationView(
    bool Applied,
    L12OperationsConfigView Current,
    L12OperationsConfigVersionView HistoryEntry,
    IReadOnlyList<string> Changes);

public sealed record L12ServerStartOperationView(
    bool Applied,
    bool AlreadyStarted,
    L12OperationsConfigView Current);

public sealed record L12ImmediateMaintenanceOperationView(
    bool Applied,
    bool AlreadyApplied,
    L12OperationsConfigView Current);

public sealed class L12OperationsConfigException : InvalidOperationException
{
    public string Code { get; }

    public L12OperationsConfigException(string code, string message) : base(message) => Code = code;
}

public sealed partial class L12PlatformStore
{
    private const int OperationsHistoryLimit = 200;
    private const string OperationsRoomSection = "room";
    private const string OperationsFeaturesSection = "features";
    private const string OperationsAnnouncementsSection = "announcements";
    private const string OperationsMaintenanceSection = "maintenance";
    private static readonly string[] WritableOperationsSections =
    [
        OperationsRoomSection,
        OperationsFeaturesSection,
        OperationsAnnouncementsSection,
        OperationsMaintenanceSection,
    ];
    private static readonly string[] StaticOperationsFieldKeys =
    [
        "room/defaultRoomConfig/matchModeId",
        "room/defaultRoomConfig/spectating",
        "room/defaultRoomConfig/handVisibility",
        "room/defaultRoomConfig/disasterMode",
        "maintenance/enabled",
        "maintenance/message",
        "maintenance/startsAt",
        "maintenance/endsAt",
        "maintenance/advanceBroadcastHours",
        "maintenance/expectedDurationHours",
    ];
    private static readonly Regex OperationsIdPattern = new("^[a-zA-Z0-9_.-]{1,64}$", RegexOptions.Compiled);

    private sealed class OperationsSeasonRow
    {
        public string Id { get; set; } = "S01";
        public string Name { get; set; } = "S01";
        public string Status { get; set; } = "active";
        public DateTimeOffset? StartsAt { get; set; }
        public DateTimeOffset? EndsAt { get; set; }
    }

    private sealed class OperationsDisasterPoolRow
    {
        public List<string> CardIds { get; set; } = [];
        public bool AnnihilationLocked { get; set; } = true;
    }

    private sealed class OperationsCardRestrictionRow
    {
        public string CardId { get; set; } = string.Empty;
        public int MaxCopies { get; set; }
        public string? Reason { get; set; }
        public string? MasterId { get; set; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<string>? ExcludedMasterIds { get; set; }
    }

    private sealed class OperationsMatchModeRow
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Enabled { get; set; }
    }

    private sealed class OperationsDefaultRoomConfigRow
    {
        public string MatchModeId { get; set; } = "casual";
        public string Spectating { get; set; } = "public";
        public string HandVisibility { get; set; } = "request";
        public string DisasterMode { get; set; } = "all";
    }

    private sealed class OperationsMaintenanceRow
    {
        public bool Enabled { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTimeOffset? StartsAt { get; set; }
        public DateTimeOffset? EndsAt { get; set; }
        public int AdvanceBroadcastHours { get; set; } = 2;
        public int ExpectedDurationHours { get; set; } = 2;
    }

    private sealed class OperationsImmediateMaintenanceRow
    {
        public bool Enabled { get; set; }
        public int ExpectedDurationHours { get; set; } = 2;
        public DateTimeOffset? StartedAt { get; set; }
    }

    private sealed class OperationsAnnouncementRow
    {
        public string Id { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public bool Enabled { get; set; }
        public int SortOrder { get; set; }
        public DateTimeOffset? StartsAt { get; set; }
        public DateTimeOffset? EndsAt { get; set; }
    }

    private sealed class OperationsConfigRow
    {
        public long Version { get; set; } = 1;
        public string VersionId { get; set; } = string.Empty;
        public OperationsSeasonRow Season { get; set; } = new();
        public OperationsDisasterPoolRow DisasterPool { get; set; } = new();
        public List<OperationsCardRestrictionRow> CardRestrictions { get; set; } = [];
        public List<string> DefaultPresetDeckIds { get; set; } = [];
        public OperationsDefaultRoomConfigRow? DefaultRoomConfig { get; set; }
        public List<OperationsMatchModeRow> MatchModes { get; set; } = [];
        public Dictionary<string, bool> FeatureFlags { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public OperationsMaintenanceRow Maintenance { get; set; } = new();
        public OperationsImmediateMaintenanceRow ImmediateMaintenance { get; set; } = new();
        public List<OperationsAnnouncementRow> Announcements { get; set; } = [];
        public Dictionary<string, long> SectionRevisions { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, long> FieldRevisions { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);
        public List<string> LastChangedSections { get; set; } = [];
        public List<string> LastChangedFields { get; set; } = [];
        public string UpdatedBy { get; set; } = "系统";
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class OperationsConfigVersionRow
    {
        public string Id { get; set; } = string.Empty;
        public long Version { get; set; }
        public string Action { get; set; } = "initialize";
        public OperationsConfigRow Config { get; set; } = new();
        public string ActorId { get; set; } = "system";
        public string ActorName { get; set; } = "系统";
        public string Reason { get; set; } = "initial configuration";
        public string? Section { get; set; }
        public long? SectionRevision { get; set; }
        public List<string> ChangedFields { get; set; } = [];
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    public L12OperationsConfigView OperationsConfig(L12AccountView actor)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsRead);
        lock (_gate) return ToView(RequireOperationsConfig());
    }

    public IReadOnlyList<L12OperationsConfigVersionView> OperationsConfigHistory(L12AccountView actor,
        int limit = 50)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsRead);
        lock (_gate) return _data.OperationsConfigHistory
            .OrderByDescending(row => row.Version)
            .ThenByDescending(row => row.CreatedAt)
            .Take(Math.Clamp(limit, 1, OperationsHistoryLimit))
            .Select(ToView).ToArray();
    }

    public L12OperationsSectionView OperationsConfigSection(L12AccountView actor, string section)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsRead);
        var normalizedSection = NormalizeOperationsSection(section);
        lock (_gate) return ToSectionView(RequireOperationsConfig(), normalizedSection);
    }

    internal long OperationsConfigSectionRevision(string section)
    {
        var normalizedSection = NormalizeOperationsSection(section);
        lock (_gate) return SectionRevision(RequireOperationsConfig(), normalizedSection);
    }

    public IReadOnlyList<L12OperationsSectionVersionView> OperationsConfigSectionHistory(
        L12AccountView actor, string section, int limit = 50)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsRead);
        var normalizedSection = NormalizeOperationsSection(section);
        lock (_gate)
        {
            return _data.OperationsConfigHistory
                .Where(row => string.Equals(row.Section, normalizedSection, StringComparison.OrdinalIgnoreCase)
                    || row.ChangedFields.Any(field => FieldBelongsToSection(field, normalizedSection))
                    || row.Action == "initialize")
                .OrderByDescending(row => row.CreatedAt)
                .ThenByDescending(row => row.Version)
                .Take(Math.Clamp(limit, 1, OperationsHistoryLimit))
                .Select(row => ToSectionView(row, normalizedSection)).ToArray();
        }
    }

    public L12OperationsSectionPreviewView PreviewOperationsConfigSection(L12AccountView actor,
        string section, L12OperationsSectionPayload payload, long? expectedRevision,
        IReadOnlyDictionary<string, long>? expectedFieldRevisions, L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        var normalizedSection = NormalizeOperationsSection(section);
        lock (_gate)
        {
            EnsureOperationsSectionFieldSet(normalizedSection, payload, expectedFieldRevisions);
            var current = RequireOperationsConfig();
            var candidate = PrepareOperationsSectionCandidate(current, normalizedSection, payload,
                expectedRevision, expectedFieldRevisions, out var changes, out var validatedFields);
            var currentRevision = SectionRevision(current, normalizedSection);
            AddAdminAudit(actor, "operations", "config-section-preview",
                $"operations:config:{normalizedSection}", currentRevision.ToString(),
                (currentRevision + (changes.Count > 0 ? 1 : 0)).ToString(), string.Join(",", changes),
                context with { DryRun = true, Outcome = "dry-run" });
            SaveFrom(SaveEntry.Admin, false);
            return new L12OperationsSectionPreviewView(true, normalizedSection, currentRevision,
                currentRevision + (changes.Count > 0 ? 1 : 0),
                ToSectionPayload(candidate, normalizedSection), validatedFields, changes,
                OperationsSectionWarnings(normalizedSection, candidate));
        }
    }

    public L12OperationsSectionOperationView ApplyOperationsConfigSection(L12AccountView actor,
        string section, L12OperationsSectionPayload payload, long expectedRevision,
        IReadOnlyDictionary<string, long>? expectedFieldRevisions, string? reason,
        L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        var normalizedReason = RequireOperationsReason(reason);
        var normalizedSection = NormalizeOperationsSection(section);
        lock (_gate)
        {
            EnsureOperationsSectionFieldSet(normalizedSection, payload, expectedFieldRevisions);
            var current = RequireOperationsConfig();
            var candidate = PrepareOperationsSectionCandidate(current, normalizedSection, payload,
                expectedRevision, expectedFieldRevisions, out var changes, out _);
            var currentRevision = SectionRevision(current, normalizedSection);
            if (changes.Count == 0)
            {
                AddAdminAudit(actor, "operations", "config-section-apply",
                    $"operations:config:{normalizedSection}", currentRevision.ToString(),
                    currentRevision.ToString(), normalizedReason,
                    context with { Outcome = "already-applied", Reason = normalizedReason });
                SaveFrom(SaveEntry.Admin, false);
                return new L12OperationsSectionOperationView(false,
                    ToSectionView(current, normalizedSection), null, changes);
            }

            var next = ToRow(candidate, current.Version + 1, actor.Username, current.ImmediateMaintenance);
            _data.OperationsConfig = next;
            var history = NewOperationsHistory(next, $"section:{normalizedSection}:apply", actor,
                normalizedReason, normalizedSection, changes);
            _data.OperationsConfigHistory.Add(history);
            TrimOperationsHistory();
            AddAdminAudit(actor, "operations", "config-section-apply",
                $"operations:config:{normalizedSection}", currentRevision.ToString(),
                SectionRevision(next, normalizedSection).ToString(), normalizedReason,
                context with { Outcome = "succeeded", Reason = normalizedReason });
            SaveFrom(SaveEntry.Admin);
            return new L12OperationsSectionOperationView(true, ToSectionView(next, normalizedSection),
                ToSectionView(history, normalizedSection), changes);
        }
    }

    public L12OperationsSectionOperationView RollbackOperationsConfigSection(L12AccountView actor,
        string section, string versionId, long expectedRevision, string? reason,
        L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        var normalizedReason = RequireOperationsReason(reason);
        var normalizedSection = NormalizeOperationsSection(section);
        var normalizedVersionId = versionId?.Trim() ?? string.Empty;
        lock (_gate)
        {
            var current = RequireOperationsConfig();
            var currentRevision = SectionRevision(current, normalizedSection);
            if (expectedRevision != currentRevision)
                throw new L12OperationsConfigException("operations_section_conflict",
                    "该运营分区已变化，未覆盖最新数据；当前编辑已保留，可继续编辑后提交");
            var target = _data.OperationsConfigHistory.FirstOrDefault(row => row.Id == normalizedVersionId)
                ?? throw new L12OperationsConfigException("operations_section_version_not_found",
                    "运营分区历史版本不存在");
            var targetPayload = ToSectionPayload(ToPayload(target.Config), normalizedSection);
            var rollbackFields = OperationsSectionFields(ToPayload(current), normalizedSection)
                .Concat(OperationsSectionFields(ToPayload(target.Config), normalizedSection))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToDictionary(field => field, field => FieldRevision(current, field),
                    StringComparer.OrdinalIgnoreCase);
            var candidate = PrepareOperationsSectionCandidate(current, normalizedSection, targetPayload,
                currentRevision, rollbackFields, out var changes, out _);
            if (changes.Count == 0)
            {
                AddAdminAudit(actor, "operations", "config-section-rollback",
                    $"operations:config:{normalizedSection}", currentRevision.ToString(),
                    currentRevision.ToString(), $"{normalizedReason}; target={target.Id}",
                    context with { Outcome = "already-applied", Reason = normalizedReason });
                SaveFrom(SaveEntry.Admin, false);
                return new L12OperationsSectionOperationView(false,
                    ToSectionView(current, normalizedSection), null, changes);
            }

            var next = ToRow(candidate, current.Version + 1, actor.Username, current.ImmediateMaintenance);
            _data.OperationsConfig = next;
            var history = NewOperationsHistory(next,
                $"section:{normalizedSection}:rollback:{target.Id}", actor, normalizedReason,
                normalizedSection, changes);
            _data.OperationsConfigHistory.Add(history);
            TrimOperationsHistory();
            AddAdminAudit(actor, "operations", "config-section-rollback",
                $"operations:config:{normalizedSection}", currentRevision.ToString(),
                SectionRevision(next, normalizedSection).ToString(),
                $"{normalizedReason}; target={target.Id}",
                context with { Outcome = "succeeded", Reason = normalizedReason });
            SaveFrom(SaveEntry.Admin);
            return new L12OperationsSectionOperationView(true, ToSectionView(next, normalizedSection),
                ToSectionView(history, normalizedSection), changes);
        }
    }

    public L12OperationsConfigPreviewView PreviewOperationsConfig(L12AccountView actor,
        L12OperationsConfigPayload payload, long? expectedVersion, L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        lock (_gate)
        {
            var current = RequireOperationsConfig();
            EnsureOperationsVersion(current, expectedVersion);
            var normalized = NormalizeOperationsPayload(payload);
            if (!SeasonIdsEqual(current.Season.Id, normalized.Season.Id))
                throw new L12OperationsConfigException("season_activation_required",
                    "切换赛季必须通过下一赛季生效命令执行");
            normalized = normalized with { Season = normalized.Season with { Id = current.Season.Id } };
            var changes = DescribeOperationsChanges(ToPayload(current), normalized);
            var warnings = OperationsWarnings(normalized);
            AddAdminAudit(actor, "operations", "config-preview", "operations:config",
                current.Version.ToString(), (current.Version + 1).ToString(), string.Join(",", changes),
                context with { DryRun = true, Outcome = "dry-run" });
            SaveFrom(SaveEntry.Admin, false);
            return new L12OperationsConfigPreviewView(true, current.Version, current.Version + 1,
                normalized, changes, warnings);
        }
    }

    public L12OperationsConfigOperationView ApplyOperationsConfig(L12AccountView actor,
        L12OperationsConfigPayload payload, long expectedVersion, string? reason,
        L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        var normalizedReason = RequireOperationsReason(reason);
        lock (_gate)
        {
            var current = RequireOperationsConfig();
            EnsureOperationsVersion(current, expectedVersion);
            var normalized = NormalizeOperationsPayload(payload);
            if (!SeasonIdsEqual(current.Season.Id, normalized.Season.Id))
                throw new L12OperationsConfigException("season_activation_required",
                    "切换赛季必须通过下一赛季生效命令执行");
            normalized = normalized with { Season = normalized.Season with { Id = current.Season.Id } };
            var changes = DescribeOperationsChanges(ToPayload(current), normalized);
            var next = ToRow(normalized, current.Version + 1, actor.Username, current.ImmediateMaintenance);
            _data.OperationsConfig = next;
            SyncActiveSeasonDefinitionFromRuntime(actor);
            var history = NewOperationsHistory(next, "apply", actor, normalizedReason);
            _data.OperationsConfigHistory.Add(history);
            TrimOperationsHistory();
            AddAdminAudit(actor, "operations", "config-apply", "operations:config",
                current.Version.ToString(), next.Version.ToString(), normalizedReason,
                context with { Outcome = "succeeded", Reason = normalizedReason });
            SaveFrom(SaveEntry.Admin);
            return new L12OperationsConfigOperationView(true, ToView(next), ToView(history), changes);
        }
    }

    public L12OperationsConfigOperationView RollbackOperationsConfig(L12AccountView actor,
        string versionId, long expectedVersion, string? reason, L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        var normalizedReason = RequireOperationsReason(reason);
        var normalizedVersionId = versionId?.Trim() ?? string.Empty;
        lock (_gate)
        {
            var current = RequireOperationsConfig();
            EnsureOperationsVersion(current, expectedVersion);
            var target = _data.OperationsConfigHistory.FirstOrDefault(row => row.Id == normalizedVersionId)
                ?? throw new L12OperationsConfigException("operations_version_not_found", "运营配置历史版本不存在");
            var targetPayload = ToPayload(target.Config);
            if (!SeasonIdsEqual(current.Season.Id, targetPayload.Season.Id))
                throw new L12OperationsConfigException("season_activation_required",
                    "不能通过运营配置回滚激活或恢复其他赛季");
            targetPayload = targetPayload with
            {
                Season = targetPayload.Season with { Id = current.Season.Id },
            };
            var changes = DescribeOperationsChanges(ToPayload(current), targetPayload);
            var next = ToRow(targetPayload, current.Version + 1, actor.Username, current.ImmediateMaintenance);
            _data.OperationsConfig = next;
            SyncActiveSeasonDefinitionFromRuntime(actor);
            var history = NewOperationsHistory(next, $"rollback:{target.Id}", actor, normalizedReason);
            _data.OperationsConfigHistory.Add(history);
            TrimOperationsHistory();
            AddAdminAudit(actor, "operations", "config-rollback", "operations:config",
                current.Version.ToString(), next.Version.ToString(), $"{normalizedReason}; target={target.Id}",
                context with { Outcome = "succeeded", Reason = normalizedReason });
            SaveFrom(SaveEntry.Admin);
            return new L12OperationsConfigOperationView(true, ToView(next), ToView(history), changes);
        }
    }

    public L12ServerStartOperationView StartServer(L12AccountView actor, long expectedVersion,
        string? reason, L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        var normalizedReason = RequireOperationsReason(reason);
        lock (_gate)
        {
            var current = RequireOperationsConfig();
            if (!current.Maintenance.Enabled)
            {
                AddAdminAudit(actor, "operations", "server-start", "operations:server",
                    current.Version.ToString(), current.Version.ToString(), normalizedReason,
                    context with { Outcome = "already-applied", Reason = normalizedReason });
                SaveFrom(SaveEntry.Admin, false);
                return new L12ServerStartOperationView(false, true, ToView(current));
            }
            EnsureOperationsVersion(current, expectedVersion);

            var payload = ToPayload(current);
            var nextPayload = payload with
            {
                Maintenance = payload.Maintenance with
                {
                    Enabled = false,
                    StartsAt = null,
                    EndsAt = null,
                },
            };
            var next = ToRow(nextPayload, current.Version + 1, actor.Username, current.ImmediateMaintenance);
            _data.OperationsConfig = next;
            var history = NewOperationsHistory(next, "start-server", actor, normalizedReason);
            _data.OperationsConfigHistory.Add(history);
            TrimOperationsHistory();
            AddAdminAudit(actor, "operations", "server-start", "operations:server",
                current.Version.ToString(), next.Version.ToString(), normalizedReason,
                context with { Outcome = "succeeded", Reason = normalizedReason });
            SaveFrom(SaveEntry.Admin);
            return new L12ServerStartOperationView(true, false, ToView(next));
        }
    }

    public L12ImmediateMaintenanceOperationView BeginImmediateMaintenance(L12AccountView actor,
        int expectedDurationHours, long expectedVersion, string? reason, L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        var normalizedReason = RequireOperationsReason(reason);
        if (expectedDurationHours is < 1 or > 168)
            throw new L12OperationsConfigException("maintenance_duration_invalid", "预计维护时间需为1至168小时");
        lock (_gate)
        {
            var current = RequireOperationsConfig();
            if (current.ImmediateMaintenance.Enabled)
            {
                AddAdminAudit(actor, "operations", "immediate-maintenance-start", "operations:server",
                    current.Version.ToString(), current.Version.ToString(), normalizedReason,
                    context with { Outcome = "already-applied", Reason = normalizedReason });
                SaveFrom(SaveEntry.Admin, false);
                return new L12ImmediateMaintenanceOperationView(false, true, ToView(current));
            }
            EnsureOperationsVersion(current, expectedVersion);

            var next = ToRow(ToPayload(current), current.Version + 1, actor.Username,
                new OperationsImmediateMaintenanceRow
                {
                    Enabled = true,
                    ExpectedDurationHours = expectedDurationHours,
                    StartedAt = DateTimeOffset.UtcNow,
                });
            _data.OperationsConfig = next;
            var history = NewOperationsHistory(next, "immediate-maintenance-start", actor, normalizedReason);
            _data.OperationsConfigHistory.Add(history);
            TrimOperationsHistory();
            AddAdminAudit(actor, "operations", "immediate-maintenance-start", "operations:server",
                current.Version.ToString(), next.Version.ToString(), normalizedReason,
                context with { Outcome = "succeeded", Reason = normalizedReason });
            SaveFrom(SaveEntry.Admin);
            return new L12ImmediateMaintenanceOperationView(true, false, ToView(next));
        }
    }

    public L12ImmediateMaintenanceOperationView EndImmediateMaintenance(L12AccountView actor,
        long expectedVersion, string? reason, L12AdminAuditContext context)
    {
        EnsureOperationsPermission(actor, L12Permission.AdminOperationsWrite);
        var normalizedReason = RequireOperationsReason(reason);
        lock (_gate)
        {
            var current = RequireOperationsConfig();
            if (!current.ImmediateMaintenance.Enabled)
            {
                AddAdminAudit(actor, "operations", "immediate-maintenance-end", "operations:server",
                    current.Version.ToString(), current.Version.ToString(), normalizedReason,
                    context with { Outcome = "already-applied", Reason = normalizedReason });
                SaveFrom(SaveEntry.Admin, false);
                return new L12ImmediateMaintenanceOperationView(false, true, ToView(current));
            }
            EnsureOperationsVersion(current, expectedVersion);

            var next = ToRow(ToPayload(current), current.Version + 1, actor.Username,
                new OperationsImmediateMaintenanceRow
                {
                    Enabled = false,
                    ExpectedDurationHours = current.ImmediateMaintenance.ExpectedDurationHours,
                });
            _data.OperationsConfig = next;
            var history = NewOperationsHistory(next, "immediate-maintenance-end", actor, normalizedReason);
            _data.OperationsConfigHistory.Add(history);
            TrimOperationsHistory();
            AddAdminAudit(actor, "operations", "immediate-maintenance-end", "operations:server",
                current.Version.ToString(), next.Version.ToString(), normalizedReason,
                context with { Outcome = "succeeded", Reason = normalizedReason });
            SaveFrom(SaveEntry.Admin);
            return new L12ImmediateMaintenanceOperationView(true, false, ToView(next));
        }
    }

    internal long OperationsConfigVersion()
    {
        lock (_gate) return RequireOperationsConfig().Version;
    }

    public L12OperationsPolicySnapshot CaptureOperationsPolicy()
    {
        // Synchronous command owners retain their staged authority; unrelated readers never wait.
        if (Monitor.IsEntered(_gate)) return ToPolicySnapshot(RequireOperationsConfig());
        return ReadCommittedGameplayReads().Policy
            ?? throw new L12PlatformStorageUnavailableException("平台已提交运营配置不可恢复");
    }

    public L12EffectiveOperationsPolicyView EffectiveOperationsPolicy(DateTimeOffset? observedAt = null)
    {
        var now = observedAt ?? DateTimeOffset.UtcNow;
        var staged = Monitor.IsEntered(_gate);
        var reads = staged ? null : ReadCommittedGameplayReads();
        var policy = staged ? ToPolicySnapshot(RequireOperationsConfig()) : reads!.Policy
            ?? throw new L12PlatformStorageUnavailableException("平台已提交运营配置不可恢复");
        return ProjectEffectiveOperationsPolicy(policy, staged
            ? HistoricalSeasonDisplayNameLocked(policy.Season.Id, policy.Season.Name, fallback: "当前赛季")
            : reads!.SeasonDisplayName, now);
    }

    private static L12EffectiveOperationsPolicyView ProjectEffectiveOperationsPolicy(
        L12OperationsPolicySnapshot policy, string seasonName, DateTimeOffset now)
    {
        var playerSeason = policy.Season with { Name = seasonName };
        var immediateActive = policy.ImmediateMaintenance?.Enabled == true;
        var scheduledActive = policy.IsMaintenanceActive(now);
        var entryBlocked = policy.IsNewGameEntryBlocked(now);
        return new L12EffectiveOperationsPolicyView(
            policy.Version,
            playerSeason,
            policy.DisasterCardIds.ToArray(),
            policy.MatchModes.ToArray(),
            policy.DefaultRoomConfig,
            policy.IsSeasonDisasterModeAvailable(now),
            policy.CardRestrictions.ToArray(),
            policy.DefaultPresetDeckIds.ToArray(),
            new L12EffectiveMaintenanceView(policy.Maintenance.Enabled || immediateActive,
                scheduledActive || immediateActive,
                entryBlocked,
                scheduledActive || immediateActive ? "maintenance" : entryBlocked ? "upcoming" : "open",
                policy.Maintenance.Message,
                immediateActive ? policy.ImmediateMaintenanceBroadcastMessage()
                    : policy.IsMaintenanceBroadcastVisible(now) ? policy.MaintenanceBroadcastMessage() : string.Empty,
                policy.Maintenance.StartsAt, policy.Maintenance.EndsAt,
                policy.Maintenance.AdvanceBroadcastHours, policy.Maintenance.ExpectedDurationHours,
                immediateActive, policy.ImmediateMaintenance?.StartedAt,
                immediateActive ? policy.ImmediateMaintenance?.ExpectedDurationHours : null),
            policy.ActiveAnnouncements(now),
            policy.JanuaryCardsLocked(now) ? policy.RankedRestrictionsAt(now) : null);
    }

    private void EnsureOperationsState()
    {
        lock (_gate)
        {
            var changed = false;
            if (_data.OperationsConfig is null)
            {
                _data.OperationsConfig = ToRow(DefaultOperationsPayload(), 1, "系统");
                changed = true;
            }
            else
            {
                changed |= NormalizeOperationsRow(_data.OperationsConfig);
            }
            _data.OperationsConfigHistory ??= [];
            if (_data.OperationsConfigHistory.Count == 0)
            {
                _data.OperationsConfigHistory.Add(new OperationsConfigVersionRow
                {
                    Id = _data.OperationsConfig.VersionId,
                    Version = _data.OperationsConfig.Version,
                    Action = "initialize",
                    Config = CloneOperationsRow(_data.OperationsConfig),
                    ChangedFields = _data.OperationsConfig.FieldRevisions.Keys
                        .OrderBy(field => field, StringComparer.OrdinalIgnoreCase).ToList(),
                    CreatedAt = _data.OperationsConfig.UpdatedAt,
                });
                changed = true;
            }
            foreach (var history in _data.OperationsConfigHistory)
            {
                if (history.Config is null)
                {
                    history.Config = CloneOperationsRow(_data.OperationsConfig);
                    changed = true;
                }
                changed |= NormalizeOperationsRow(history.Config);
                if (string.IsNullOrWhiteSpace(history.Id))
                {
                    history.Id = history.Config.VersionId;
                    changed = true;
                }
                if (history.Version < 1)
                {
                    history.Version = history.Config.Version;
                    changed = true;
                }
                if (history.ChangedFields is null)
                {
                    history.ChangedFields = [];
                    changed = true;
                }
            }
            L12OperationsConfigPayload? previousHistoryPayload = null;
            foreach (var history in _data.OperationsConfigHistory
                         .OrderBy(row => row.Version).ThenBy(row => row.CreatedAt))
            {
                var historyPayload = ToPayload(history.Config);
                if (history.ChangedFields.Count == 0)
                {
                    history.ChangedFields = (previousHistoryPayload is null
                            ? OperationsSectionFields(historyPayload)
                            : DescribeOperationsFieldChanges(previousHistoryPayload, historyPayload))
                        .OrderBy(field => field, StringComparer.OrdinalIgnoreCase).ToList();
                    if (history.ChangedFields.Count > 0) changed = true;
                }
                if (history.Section is null)
                {
                    var changedSections = history.ChangedFields.Select(SectionForField)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    if (changedSections.Length == 1)
                    {
                        history.Section = changedSections[0];
                        history.SectionRevision = SectionRevision(history.Config, history.Section);
                        changed = true;
                    }
                }
                previousHistoryPayload = historyPayload;
            }
            if (changed) SaveFrom(SaveEntry.Maintenance);
        }
    }

    private L12OperationsConfigPayload DefaultOperationsPayload()
        => new(
            new L12SeasonConfig("S01", "S01", "active", null, null),
            new L12SeasonDisasterPoolConfig(Enumerable.Range(1, 10)
                .Select(number => $"S01-DS{number:00}").ToArray(), true),
            [],
            _officialDecks.Select(deck => deck.MasterId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            new L12DefaultRoomConfig("casual", "public", "request", "all"),
            [new L12MatchModeConfig("casual", "休闲对战", true),
                new L12MatchModeConfig("ranked", "排位对战", true)],
            new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
            {
                ["publicDecks"] = true,
                ["tournaments"] = true,
            },
            new L12MaintenanceConfig(false, string.Empty, null, null));

    private L12OperationsConfigPayload NormalizeOperationsPayload(L12OperationsConfigPayload payload)
    {
        if (payload is null || payload.Season is null || payload.DisasterPool is null
            || payload.DisasterPool.CardIds is null || payload.CardRestrictions is null
            || payload.DefaultPresetDeckIds is null || payload.DefaultRoomConfig is null
            || payload.MatchModes is null || payload.FeatureFlags is null || payload.Maintenance is null)
            throw new L12OperationsConfigException("invalid_operations_config", "运营配置字段不完整");

        var seasonId = RequireSeasonId(payload.Season.Id);
        var seasonName = RequireOperationsText(payload.Season.Name, "赛季名称", 100);
        var seasonStatus = payload.Season.Status?.Trim().ToLowerInvariant();
        if (seasonStatus is not ("upcoming" or "active" or "archived"))
            throw new L12OperationsConfigException("invalid_season_status", "赛季状态必须为 upcoming、active 或 archived");
        EnsureTimeRange(payload.Season.StartsAt, payload.Season.EndsAt, "赛季");

        if (!payload.DisasterPool.AnnihilationLocked)
            throw new L12OperationsConfigException("annihilation_locked", "最终天灾〈湮灭〉必须保持锁定");
        var disasterIds = payload.DisasterPool.CardIds.Select(id => RequireCardId(id, "天灾卡号"))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (disasterIds.Length == 0
            || !string.Equals(disasterIds[^1], L12ActiveDisasterRules.AnnihilationCardId,
                StringComparison.OrdinalIgnoreCase)
            || disasterIds.Count(id => string.Equals(id, L12ActiveDisasterRules.AnnihilationCardId,
                StringComparison.OrdinalIgnoreCase)) != 1)
            throw new L12OperationsConfigException("annihilation_locked", "最终天灾〈湮灭〉必须唯一且固定在天灾池末尾");
        if (disasterIds.Length is < 9 or > 64 || disasterIds.Length != payload.DisasterPool.CardIds.Count)
            throw new L12OperationsConfigException("invalid_disaster_pool", "天灾池必须包含 9–64 张不重复卡牌（含湮灭），以满足禁用、公开与选择流程");
        if (_officialCards.Count > 0)
        {
            var unknownDisaster = disasterIds.FirstOrDefault(id => !_officialCards.TryGetValue(id, out var card)
                || !string.Equals(card.CardType, "destruction", StringComparison.OrdinalIgnoreCase));
            if (unknownDisaster is not null)
                throw new L12OperationsConfigException("invalid_disaster_card",
                    $"赛季天灾池包含未知或非天灾卡牌：{unknownDisaster}");
        }

        var restrictions = payload.CardRestrictions.Select(item =>
        {
            if (item is null)
                throw new L12OperationsConfigException("invalid_card_restriction", "禁限卡条目不能为空");
            if (item.MaxCopies is < 0 or > 3)
                throw new L12OperationsConfigException("invalid_card_restriction", "禁限卡张数必须为 0–3");
            var reason = OptionalOperationsText(item.Reason, 500);
            var masterId = string.IsNullOrWhiteSpace(item.MasterId)
                ? null
                : RequireCardId(item.MasterId, "主宰卡号");
            return new L12CardRestrictionConfig(RequireCardId(item.CardId, "禁限卡卡号"),
                item.MaxCopies, string.IsNullOrEmpty(reason) ? null : reason, masterId, NormalizeMasterExclusions(item));
        }).ToArray();
        if (restrictions.GroupBy(item => $"{item.MasterId ?? "*"}|{item.CardId}", StringComparer.OrdinalIgnoreCase)
                .Any(group => group.Count() > 1))
            throw new L12OperationsConfigException("duplicate_card_restriction", "禁限卡列表包含重复的主宰/卡牌组合");
        if (_officialCards.Count > 0)
        {
            var unknownRestriction = restrictions.FirstOrDefault(item => !_officialCards.ContainsKey(item.CardId));
            if (unknownRestriction is not null)
                throw new L12OperationsConfigException("unknown_restricted_card",
                    $"禁限卡不存在：{unknownRestriction.CardId}");
            var unknownMaster = restrictions.FirstOrDefault(item => item.MasterId is not null
                && (!_officialCards.TryGetValue(item.MasterId, out var master)
                    || master.CardType != "master"));
            if (unknownMaster is not null)
                throw new L12OperationsConfigException("unknown_restriction_master",
                    $"主宰专属构筑规则的主宰不存在：{unknownMaster.MasterId}");
        }

        var defaultDecks = payload.DefaultPresetDeckIds.Select(id => RequireOperationsId(id, "默认预组 ID"))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (defaultDecks.Length != payload.DefaultPresetDeckIds.Count || defaultDecks.Length > 64)
            throw new L12OperationsConfigException("invalid_default_presets", "默认预组不能重复且最多 64 个");
        if (_officialDecks.Count > 0)
        {
            var known = _officialDecks.Select(deck => deck.MasterId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var unknown = defaultDecks.FirstOrDefault(id => !known.Contains(id));
            if (unknown is not null)
                throw new L12OperationsConfigException("unknown_default_preset", $"默认预组不存在：{unknown}");
        }

        var modes = payload.MatchModes.Select(item =>
        {
            if (item is null)
                throw new L12OperationsConfigException("invalid_match_mode", "对战模式条目不能为空");
            return new L12MatchModeConfig(RequireOperationsId(item.Id, "对战模式 ID"),
                RequireOperationsText(item.Name, "对战模式名称", 100), item.Enabled);
        }).ToArray();
        if (modes.Length is < 1 or > 32 || modes.GroupBy(item => item.Id,
                StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new L12OperationsConfigException("invalid_match_modes", "对战模式必须包含 1–32 个不重复条目");
        if (modes.All(item => !item.Enabled))
            throw new L12OperationsConfigException("all_match_modes_disabled", "至少需要启用一种对战模式");

        var defaultMatchModeId = RequireOperationsId(payload.DefaultRoomConfig.MatchModeId, "默认对战模式 ID");
        if (!modes.Any(mode => mode.Enabled
                && string.Equals(mode.Id, defaultMatchModeId, StringComparison.OrdinalIgnoreCase)))
            throw new L12OperationsConfigException("default_match_mode_disabled", "默认对战模式必须存在且已启用");
        var defaultSpectating = NormalizeOperationsChoice(payload.DefaultRoomConfig.Spectating,
            "默认观战策略", "public", "friends", "disabled");
        var defaultHandVisibility = NormalizeOperationsChoice(payload.DefaultRoomConfig.HandVisibility,
            "默认手牌公开策略", "request", "public");
        var defaultDisasterMode = NormalizeOperationsChoice(payload.DefaultRoomConfig.DisasterMode,
            "默认天灾模式", "all", "random", "season", "none");

        if (payload.FeatureFlags.Count > 128)
            throw new L12OperationsConfigException("too_many_feature_flags", "功能开关不能超过 128 个");
        if (payload.FeatureFlags.GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Any(group => group.Count() > 1))
            throw new L12OperationsConfigException("duplicate_feature_flag", "功能开关包含重复键");
        var flags = payload.FeatureFlags.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(item => RequireOperationsId(item.Key, "功能开关键"), item => item.Value,
                StringComparer.OrdinalIgnoreCase);

        var maintenanceMessage = OptionalOperationsText(payload.Maintenance.Message, 1000);
        if (payload.Maintenance.Enabled && string.IsNullOrWhiteSpace(maintenanceMessage))
            throw new L12OperationsConfigException("maintenance_message_required", "启用维护时必须填写维护提示");
        EnsureTimeRange(payload.Maintenance.StartsAt, payload.Maintenance.EndsAt, "维护窗口");
        if (payload.Maintenance.AdvanceBroadcastHours is < 1 or > 168)
            throw new L12OperationsConfigException("maintenance_broadcast_hours_invalid", "提前广播时间需为1至168小时");
        if (payload.Maintenance.ExpectedDurationHours is < 1 or > 168)
            throw new L12OperationsConfigException("maintenance_duration_invalid", "预计维护时长需为1至168小时");

        var announcementSource = payload.Announcements ?? [];
        if (announcementSource.Count > 20)
            throw new L12OperationsConfigException("too_many_announcements", "长期公告最多配置 20 条");
        var announcements = announcementSource.Select((item, index) =>
        {
            if (item is null)
                throw new L12OperationsConfigException("invalid_announcement", "长期公告条目不能为空");
            var id = RequireOperationsId(item.Id, "长期公告 ID");
            var content = OptionalOperationsMultilineText(item.Content, 1000);
            if (item.Enabled && string.IsNullOrWhiteSpace(content))
                throw new L12OperationsConfigException("announcement_content_required", "启用长期公告时必须填写内容");
            EnsureTimeRange(item.StartsAt, item.EndsAt, $"长期公告 {id}");
            return new L12AnnouncementConfig(id, content, item.Enabled,
                item.SortOrder is < 0 or > 999 ? index : item.SortOrder, item.StartsAt, item.EndsAt);
        }).ToArray();
        if (announcements.GroupBy(item => item.Id, StringComparer.OrdinalIgnoreCase)
            .Any(group => group.Count() > 1))
            throw new L12OperationsConfigException("duplicate_announcement", "长期公告 ID 不能重复");

        return new L12OperationsConfigPayload(
            new L12SeasonConfig(seasonId, seasonName, seasonStatus,
                payload.Season.StartsAt, payload.Season.EndsAt),
            new L12SeasonDisasterPoolConfig(disasterIds, true),
            restrictions.OrderBy(item => item.CardId, StringComparer.OrdinalIgnoreCase).ToArray(),
            defaultDecks,
            new L12DefaultRoomConfig(defaultMatchModeId, defaultSpectating, defaultHandVisibility,
                defaultDisasterMode),
            modes.OrderBy(item => item.Id, StringComparer.OrdinalIgnoreCase).ToArray(),
            flags,
            new L12MaintenanceConfig(payload.Maintenance.Enabled, maintenanceMessage,
                payload.Maintenance.StartsAt, payload.Maintenance.EndsAt,
                payload.Maintenance.AdvanceBroadcastHours, payload.Maintenance.ExpectedDurationHours),
            announcements.OrderBy(item => item.SortOrder)
                .ThenBy(item => item.Id, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private L12OperationsConfigPayload PrepareOperationsSectionCandidate(OperationsConfigRow current,
        string section, L12OperationsSectionPayload payload, long? expectedRevision,
        IReadOnlyDictionary<string, long>? expectedFieldRevisions, out IReadOnlyList<string> changes,
        out IReadOnlyDictionary<string, long> validatedFields)
    {
        var currentRevision = SectionRevision(current, section);
        if (expectedRevision is null || expectedRevision < 1 || expectedRevision > currentRevision)
            throw new L12OperationsConfigException("operations_section_conflict",
                "该运营分区版本已变化，未覆盖最新数据；当前编辑已保留，可继续编辑后提交");
        var suppliedFields = expectedFieldRevisions is null
            ? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, long>(expectedFieldRevisions, StringComparer.OrdinalIgnoreCase);
        foreach (var (field, expectedFieldRevision) in suppliedFields)
        {
            EnsureOperationsSectionField(section, field);
            if (expectedFieldRevision < 0 || expectedFieldRevision != FieldRevision(current, field))
                throw new L12OperationsConfigException("operations_field_conflict",
                    $"运营字段 {field} 已变化，未覆盖最新数据；当前编辑已保留，可继续编辑后提交");
        }
        if (expectedRevision != currentRevision && suppliedFields.Count == 0)
            throw new L12OperationsConfigException("operations_section_conflict",
                "该运营分区已变化，未覆盖最新数据；当前编辑已保留，可继续编辑后提交");

        var patched = ApplyOperationsSectionFields(ToPayload(current), section, payload, suppliedFields.Keys);
        var normalized = NormalizeOperationsPayload(patched);
        var actualChanges = DescribeOperationsFieldChanges(ToPayload(current), normalized)
            .Where(suppliedFields.ContainsKey)
            .OrderBy(field => field, StringComparer.OrdinalIgnoreCase).ToArray();
        changes = actualChanges;
        validatedFields = actualChanges.ToDictionary(field => field,
            field => FieldRevision(current, field), StringComparer.OrdinalIgnoreCase);
        return normalized;
    }

    private static void EnsureOperationsSectionFieldSet(string section,
        L12OperationsSectionPayload payload,
        IReadOnlyDictionary<string, long>? expectedFieldRevisions)
    {
        if ((expectedFieldRevisions?.Count ?? 0) == 0
            && OperationsSectionPayloadIsPresent(section, payload))
            throw new L12OperationsConfigException("operations_field_revisions_required",
                "分区保存必须声明待写字段及其字段版本");
    }

    private static bool OperationsSectionPayloadIsPresent(string section,
        L12OperationsSectionPayload payload)
        => section switch
        {
            OperationsRoomSection => payload.DefaultRoomConfig is not null || payload.MatchModes is not null,
            OperationsFeaturesSection => payload.FeatureFlags is not null,
            OperationsAnnouncementsSection => payload.Announcements is not null,
            OperationsMaintenanceSection => payload.Maintenance is not null,
            _ => false,
        };

    private static L12OperationsConfigPayload ApplyOperationsSectionFields(
        L12OperationsConfigPayload current, string section, L12OperationsSectionPayload payload,
        IEnumerable<string> fields)
    {
        var requested = fields.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (section == OperationsRoomSection)
        {
            var sourceDefaults = payload.DefaultRoomConfig
                ?? throw new L12OperationsConfigException("invalid_operations_config",
                    "对战与房间分区字段不完整");
            var sourceModes = payload.MatchModes
                ?? throw new L12OperationsConfigException("invalid_operations_config",
                    "对战与房间分区字段不完整");
            var defaults = current.DefaultRoomConfig;
            var modes = current.MatchModes.ToList();
            foreach (var field in requested)
            {
                switch (field)
                {
                    case "room/defaultRoomConfig/matchModeId":
                        defaults = defaults with { MatchModeId = sourceDefaults.MatchModeId };
                        break;
                    case "room/defaultRoomConfig/spectating":
                        defaults = defaults with { Spectating = sourceDefaults.Spectating };
                        break;
                    case "room/defaultRoomConfig/handVisibility":
                        defaults = defaults with { HandVisibility = sourceDefaults.HandVisibility };
                        break;
                    case "room/defaultRoomConfig/disasterMode":
                        defaults = defaults with { DisasterMode = sourceDefaults.DisasterMode };
                        break;
                    default:
                    {
                        var id = field["room/matchModes/".Length..];
                        var source = sourceModes.FirstOrDefault(item =>
                            string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
                        modes.RemoveAll(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
                        if (source is not null) modes.Add(source);
                        break;
                    }
                }
            }
            return current with { DefaultRoomConfig = defaults, MatchModes = modes };
        }
        if (section == OperationsFeaturesSection)
        {
            var source = payload.FeatureFlags
                ?? throw new L12OperationsConfigException("invalid_operations_config",
                    "功能开关分区字段不完整");
            var flags = new Dictionary<string, bool>(current.FeatureFlags, StringComparer.OrdinalIgnoreCase);
            foreach (var field in requested)
            {
                var id = field["features/featureFlags/".Length..];
                var sourceItem = source.FirstOrDefault(item =>
                    string.Equals(item.Key, id, StringComparison.OrdinalIgnoreCase));
                flags.Remove(id);
                if (!string.IsNullOrEmpty(sourceItem.Key)) flags[sourceItem.Key] = sourceItem.Value;
            }
            return current with { FeatureFlags = flags };
        }
        if (section == OperationsAnnouncementsSection)
        {
            var source = payload.Announcements
                ?? throw new L12OperationsConfigException("invalid_operations_config",
                    "长期公告分区字段不完整");
            var announcements = (current.Announcements ?? []).ToList();
            foreach (var field in requested)
            {
                var id = field["announcements/items/".Length..];
                var sourceItem = source.FirstOrDefault(item =>
                    string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
                announcements.RemoveAll(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
                if (sourceItem is not null) announcements.Add(sourceItem);
            }
            return current with { Announcements = announcements };
        }
        var sourceMaintenance = payload.Maintenance
            ?? throw new L12OperationsConfigException("invalid_operations_config",
                "预约维护分区字段不完整");
        var maintenance = current.Maintenance;
        foreach (var field in requested)
        {
            maintenance = field switch
            {
                "maintenance/enabled" => maintenance with { Enabled = sourceMaintenance.Enabled },
                "maintenance/message" => maintenance with { Message = sourceMaintenance.Message },
                "maintenance/startsAt" => maintenance with { StartsAt = sourceMaintenance.StartsAt },
                "maintenance/endsAt" => maintenance with { EndsAt = sourceMaintenance.EndsAt },
                "maintenance/advanceBroadcastHours" => maintenance with
                    { AdvanceBroadcastHours = sourceMaintenance.AdvanceBroadcastHours },
                "maintenance/expectedDurationHours" => maintenance with
                    { ExpectedDurationHours = sourceMaintenance.ExpectedDurationHours },
                _ => maintenance,
            };
        }
        return current with { Maintenance = maintenance };
    }

    private static IReadOnlyList<string> DescribeOperationsFieldChanges(
        L12OperationsConfigPayload current, L12OperationsConfigPayload next)
    {
        var changes = new List<string>();
        if (!string.Equals(current.DefaultRoomConfig.MatchModeId, next.DefaultRoomConfig.MatchModeId,
                StringComparison.Ordinal)) changes.Add("room/defaultRoomConfig/matchModeId");
        if (!string.Equals(current.DefaultRoomConfig.Spectating, next.DefaultRoomConfig.Spectating,
                StringComparison.Ordinal)) changes.Add("room/defaultRoomConfig/spectating");
        if (!string.Equals(current.DefaultRoomConfig.HandVisibility, next.DefaultRoomConfig.HandVisibility,
                StringComparison.Ordinal)) changes.Add("room/defaultRoomConfig/handVisibility");
        if (!string.Equals(current.DefaultRoomConfig.DisasterMode, next.DefaultRoomConfig.DisasterMode,
                StringComparison.Ordinal)) changes.Add("room/defaultRoomConfig/disasterMode");
        foreach (var id in current.MatchModes.Select(item => item.Id).Concat(next.MatchModes.Select(item => item.Id))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var before = current.MatchModes.FirstOrDefault(item =>
                string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
            var after = next.MatchModes.FirstOrDefault(item =>
                string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
            if (!JsonEqual(before, after)) changes.Add($"room/matchModes/{id}");
        }
        foreach (var key in current.FeatureFlags.Keys.Concat(next.FeatureFlags.Keys)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var beforeExists = current.FeatureFlags.TryGetValue(key, out var before);
            var afterExists = next.FeatureFlags.TryGetValue(key, out var after);
            if (beforeExists != afterExists || before != after) changes.Add($"features/featureFlags/{key}");
        }
        if (current.Maintenance.Enabled != next.Maintenance.Enabled) changes.Add("maintenance/enabled");
        if (!string.Equals(current.Maintenance.Message, next.Maintenance.Message, StringComparison.Ordinal))
            changes.Add("maintenance/message");
        if (current.Maintenance.StartsAt != next.Maintenance.StartsAt) changes.Add("maintenance/startsAt");
        if (current.Maintenance.EndsAt != next.Maintenance.EndsAt) changes.Add("maintenance/endsAt");
        if (current.Maintenance.AdvanceBroadcastHours != next.Maintenance.AdvanceBroadcastHours)
            changes.Add("maintenance/advanceBroadcastHours");
        if (current.Maintenance.ExpectedDurationHours != next.Maintenance.ExpectedDurationHours)
            changes.Add("maintenance/expectedDurationHours");
        foreach (var id in (current.Announcements ?? []).Select(item => item.Id)
                     .Concat((next.Announcements ?? []).Select(item => item.Id))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var before = (current.Announcements ?? []).FirstOrDefault(item =>
                string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
            var after = (next.Announcements ?? []).FirstOrDefault(item =>
                string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
            if (!JsonEqual(before, after)) changes.Add($"announcements/items/{id}");
        }
        return changes;
    }

    private static IEnumerable<string> OperationsSectionFields(L12OperationsConfigPayload payload,
        string? section = null)
    {
        foreach (var field in StaticOperationsFieldKeys)
            if (section is null || FieldBelongsToSection(field, section)) yield return field;
        if (section is null || section == OperationsRoomSection)
            foreach (var mode in payload.MatchModes) yield return $"room/matchModes/{mode.Id}";
        if (section is null || section == OperationsFeaturesSection)
            foreach (var key in payload.FeatureFlags.Keys) yield return $"features/featureFlags/{key}";
        if (section is null || section == OperationsAnnouncementsSection)
            foreach (var item in payload.Announcements ?? []) yield return $"announcements/items/{item.Id}";
    }

    private static string NormalizeOperationsSection(string? section)
    {
        var normalized = section?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!WritableOperationsSections.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            throw new L12OperationsConfigException("operations_section_not_found", "运营配置分区不存在");
        return normalized;
    }

    private static void EnsureOperationsSectionField(string section, string field)
    {
        var valid = section switch
        {
            OperationsRoomSection => StaticOperationsFieldKeys.Contains(field, StringComparer.OrdinalIgnoreCase)
                && FieldBelongsToSection(field, OperationsRoomSection)
                || field.StartsWith("room/matchModes/", StringComparison.OrdinalIgnoreCase)
                   && OperationsIdPattern.IsMatch(field["room/matchModes/".Length..]),
            OperationsFeaturesSection => field.StartsWith("features/featureFlags/",
                    StringComparison.OrdinalIgnoreCase)
                && OperationsIdPattern.IsMatch(field["features/featureFlags/".Length..]),
            OperationsAnnouncementsSection => field.StartsWith("announcements/items/",
                    StringComparison.OrdinalIgnoreCase)
                && OperationsIdPattern.IsMatch(field["announcements/items/".Length..]),
            OperationsMaintenanceSection => StaticOperationsFieldKeys.Contains(field,
                StringComparer.OrdinalIgnoreCase) && FieldBelongsToSection(field, OperationsMaintenanceSection),
            _ => false,
        };
        if (!valid)
            throw new L12OperationsConfigException("invalid_operations_field",
                $"字段 {field} 不属于运营分区 {section}");
    }

    private static string SectionForField(string field)
        => field.Split('/', 2)[0].ToLowerInvariant();

    private static bool FieldBelongsToSection(string field, string section)
        => string.Equals(SectionForField(field), section, StringComparison.OrdinalIgnoreCase);

    private static long SectionRevision(OperationsConfigRow row, string section)
        => row.SectionRevisions.TryGetValue(section, out var revision) ? Math.Max(1, revision) : 1;

    private static long FieldRevision(OperationsConfigRow row, string field)
        => row.FieldRevisions.TryGetValue(field, out var revision) ? Math.Max(0, revision) : 0;

    private static L12OperationsSectionPayload ToSectionPayload(OperationsConfigRow row, string section)
        => ToSectionPayload(ToPayload(row), section);

    private static L12OperationsSectionPayload ToSectionPayload(L12OperationsConfigPayload payload,
        string section)
        => section switch
        {
            OperationsRoomSection => new L12OperationsSectionPayload(payload.DefaultRoomConfig,
                payload.MatchModes.ToArray()),
            OperationsFeaturesSection => new L12OperationsSectionPayload(FeatureFlags:
                new Dictionary<string, bool>(payload.FeatureFlags, StringComparer.OrdinalIgnoreCase)),
            OperationsAnnouncementsSection => new L12OperationsSectionPayload(Announcements:
                (payload.Announcements ?? []).ToArray()),
            OperationsMaintenanceSection => new L12OperationsSectionPayload(Maintenance: payload.Maintenance),
            _ => throw new L12OperationsConfigException("operations_section_not_found",
                "运营配置分区不存在"),
        };

    private static L12OperationsSectionView ToSectionView(OperationsConfigRow row, string section)
        => new(section, SectionRevision(row, section), row.Version, row.VersionId,
            ToSectionPayload(row, section), row.FieldRevisions
                .Where(item => FieldBelongsToSection(item.Key, section))
                .ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase),
            row.UpdatedBy, row.UpdatedAt);

    private static L12OperationsSectionVersionView ToSectionView(OperationsConfigVersionRow row,
        string section)
    {
        var changedFields = row.ChangedFields.Where(field => FieldBelongsToSection(field, section))
            .OrderBy(field => field, StringComparer.OrdinalIgnoreCase).ToArray();
        return new L12OperationsSectionVersionView(row.Id, section,
            SectionRevision(row.Config, section), row.Version, row.Action,
            ToSectionPayload(row.Config, section), changedFields, row.ActorId, row.ActorName,
            row.Reason, row.CreatedAt);
    }

    private static IReadOnlyList<string> OperationsSectionWarnings(string section,
        L12OperationsConfigPayload payload)
    {
        var warnings = new List<string>();
        if (section == OperationsMaintenanceSection && payload.Maintenance.Enabled)
            warnings.Add("maintenance-enabled");
        if (section == OperationsRoomSection && payload.MatchModes.Any(item => !item.Enabled))
            warnings.Add("match-modes-disabled");
        if (section == OperationsRoomSection && payload.DefaultRoomConfig.DisasterMode == "season"
            && !IsSeasonActive(payload.Season, DateTimeOffset.UtcNow))
            warnings.Add("default-season-disaster-unavailable");
        if (section == OperationsFeaturesSection && payload.FeatureFlags.Any(item => !item.Value))
            warnings.Add("features-disabled");
        return warnings;
    }

    private static IReadOnlyList<string> DescribeOperationsChanges(L12OperationsConfigPayload current,
        L12OperationsConfigPayload next)
    {
        var changes = new List<string>();
        if (!JsonEqual(current.Season, next.Season)) changes.Add("season");
        if (!JsonEqual(current.DisasterPool, next.DisasterPool)) changes.Add("disasterPool");
        if (!JsonEqual(current.CardRestrictions, next.CardRestrictions)) changes.Add("cardRestrictions");
        if (!JsonEqual(current.DefaultPresetDeckIds, next.DefaultPresetDeckIds)) changes.Add("defaultPresetDeckIds");
        if (!JsonEqual(current.DefaultRoomConfig, next.DefaultRoomConfig)) changes.Add("defaultRoomConfig");
        if (!JsonEqual(current.MatchModes, next.MatchModes)) changes.Add("matchModes");
        if (!JsonEqual(current.FeatureFlags, next.FeatureFlags)) changes.Add("featureFlags");
        if (!JsonEqual(current.Maintenance, next.Maintenance)) changes.Add("maintenance");
        if (!JsonEqual(current.Announcements ?? [], next.Announcements ?? [])) changes.Add("announcements");
        return changes;
    }

    private static IReadOnlyList<string> OperationsWarnings(L12OperationsConfigPayload payload)
    {
        var warnings = new List<string>();
        if (payload.Maintenance.Enabled) warnings.Add("maintenance-enabled");
        if (payload.CardRestrictions.Any(item => item.MaxCopies == 0)) warnings.Add("cards-banned");
        if (payload.MatchModes.Any(item => !item.Enabled)) warnings.Add("match-modes-disabled");
        if (payload.DefaultRoomConfig.DisasterMode == "season"
            && !IsSeasonActive(payload.Season, DateTimeOffset.UtcNow))
            warnings.Add("default-season-disaster-unavailable");
        if (payload.FeatureFlags.Any(item => !item.Value)) warnings.Add("features-disabled");
        return warnings;
    }

    private static bool JsonEqual<T>(T left, T right)
        => JsonSerializer.Serialize(left) == JsonSerializer.Serialize(right);

    private static OperationsConfigVersionRow NewOperationsHistory(OperationsConfigRow config, string action,
        L12AccountView actor, string reason, string? section = null,
        IReadOnlyList<string>? changedFields = null)
        => new()
        {
            Id = config.VersionId,
            Version = config.Version,
            Action = action,
            Config = CloneOperationsRow(config),
            ActorId = actor.Id,
            ActorName = actor.Username,
            Reason = reason,
            Section = section ?? (config.LastChangedSections.Count == 1
                ? config.LastChangedSections[0] : null),
            SectionRevision = (section ?? (config.LastChangedSections.Count == 1
                    ? config.LastChangedSections[0] : null)) is { } changedSection
                ? SectionRevision(config, changedSection) : null,
            ChangedFields = (changedFields ?? config.LastChangedFields).ToList(),
            CreatedAt = config.UpdatedAt,
        };

    private void TrimOperationsHistory()
    {
        if (_data.OperationsConfigHistory.Count <= OperationsHistoryLimit) return;
        _data.OperationsConfigHistory = _data.OperationsConfigHistory
            .OrderByDescending(row => row.Version).ThenByDescending(row => row.CreatedAt)
            .Take(OperationsHistoryLimit).ToList();
    }

    private OperationsConfigRow ToRow(L12OperationsConfigPayload payload, long version, string actorName,
        OperationsImmediateMaintenanceRow? immediateMaintenance = null)
    {
        var now = DateTimeOffset.UtcNow;
        var previous = _data.OperationsConfig;
        var changedFields = previous is null
            ? OperationsSectionFields(payload).ToArray()
            : DescribeOperationsFieldChanges(ToPayload(previous), payload).ToArray();
        var changedSections = changedFields.Select(SectionForField)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var sectionRevisions = previous is null
            ? WritableOperationsSections.ToDictionary(section => section, _ => 1L,
                StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, long>(previous.SectionRevisions, StringComparer.OrdinalIgnoreCase);
        var fieldRevisions = previous is null
            ? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, long>(previous.FieldRevisions, StringComparer.OrdinalIgnoreCase);
        foreach (var field in OperationsSectionFields(payload))
            if (!fieldRevisions.ContainsKey(field)) fieldRevisions[field] = 1;
        if (previous is not null)
        {
            foreach (var field in changedFields)
                fieldRevisions[field] = FieldRevision(previous, field) + 1;
            foreach (var section in changedSections)
                sectionRevisions[section] = SectionRevision(previous, section) + 1;
        }
        return new OperationsConfigRow
        {
            Version = version,
            VersionId = $"ops-{version:D8}-{Guid.NewGuid():N}",
            Season = new OperationsSeasonRow
            {
                Id = payload.Season.Id,
                Name = payload.Season.Name,
                Status = payload.Season.Status,
                StartsAt = payload.Season.StartsAt,
                EndsAt = payload.Season.EndsAt,
            },
            DisasterPool = new OperationsDisasterPoolRow
            {
                CardIds = payload.DisasterPool.CardIds.ToList(),
                AnnihilationLocked = true,
            },
            CardRestrictions = payload.CardRestrictions.Select(item => new OperationsCardRestrictionRow
            {
                CardId = item.CardId,
                MaxCopies = item.MaxCopies,
                Reason = item.Reason,
                MasterId = item.MasterId,
                ExcludedMasterIds = item.ExcludedMasterIds,
            }).ToList(),
            DefaultPresetDeckIds = payload.DefaultPresetDeckIds.ToList(),
            DefaultRoomConfig = new OperationsDefaultRoomConfigRow
            {
                MatchModeId = payload.DefaultRoomConfig.MatchModeId,
                Spectating = payload.DefaultRoomConfig.Spectating,
                HandVisibility = payload.DefaultRoomConfig.HandVisibility,
                DisasterMode = payload.DefaultRoomConfig.DisasterMode,
            },
            MatchModes = payload.MatchModes.Select(item => new OperationsMatchModeRow
            {
                Id = item.Id,
                Name = item.Name,
                Enabled = item.Enabled,
            }).ToList(),
            FeatureFlags = new Dictionary<string, bool>(payload.FeatureFlags, StringComparer.OrdinalIgnoreCase),
            Maintenance = new OperationsMaintenanceRow
            {
                Enabled = payload.Maintenance.Enabled,
                Message = payload.Maintenance.Message,
                StartsAt = payload.Maintenance.StartsAt,
                EndsAt = payload.Maintenance.EndsAt,
                AdvanceBroadcastHours = payload.Maintenance.AdvanceBroadcastHours,
                ExpectedDurationHours = payload.Maintenance.ExpectedDurationHours,
            },
            ImmediateMaintenance = CloneImmediateMaintenance(immediateMaintenance),
            Announcements = (payload.Announcements ?? []).Select(item => new OperationsAnnouncementRow
            {
                Id = item.Id,
                Content = item.Content,
                Enabled = item.Enabled,
                SortOrder = item.SortOrder,
                StartsAt = item.StartsAt,
                EndsAt = item.EndsAt,
            }).ToList(),
            SectionRevisions = sectionRevisions,
            FieldRevisions = fieldRevisions,
            LastChangedSections = changedSections.ToList(),
            LastChangedFields = changedFields.ToList(),
            UpdatedBy = actorName,
            UpdatedAt = now,
        };
    }

    private static L12OperationsConfigPayload ToPayload(OperationsConfigRow row)
        => new(
            new L12SeasonConfig(row.Season.Id, row.Season.Name, row.Season.Status,
                row.Season.StartsAt, row.Season.EndsAt),
            new L12SeasonDisasterPoolConfig(row.DisasterPool.CardIds.ToArray(), true),
            row.CardRestrictions.Select(item => new L12CardRestrictionConfig(item.CardId,
                item.MaxCopies, item.Reason, item.MasterId, item.ExcludedMasterIds?.ToImmutableArray())).ToArray(),
            row.DefaultPresetDeckIds.ToArray(),
            new L12DefaultRoomConfig(row.DefaultRoomConfig!.MatchModeId, row.DefaultRoomConfig.Spectating,
                row.DefaultRoomConfig.HandVisibility, row.DefaultRoomConfig.DisasterMode),
            row.MatchModes.Select(item => new L12MatchModeConfig(item.Id, item.Name, item.Enabled)).ToArray(),
            new Dictionary<string, bool>(row.FeatureFlags, StringComparer.OrdinalIgnoreCase),
            new L12MaintenanceConfig(row.Maintenance.Enabled, row.Maintenance.Message,
                row.Maintenance.StartsAt, row.Maintenance.EndsAt,
                row.Maintenance.AdvanceBroadcastHours, row.Maintenance.ExpectedDurationHours),
            row.Announcements.Select(item => new L12AnnouncementConfig(item.Id, item.Content,
                item.Enabled, item.SortOrder, item.StartsAt, item.EndsAt)).ToArray());

    private static L12OperationsPolicySnapshot ToPolicySnapshot(OperationsConfigRow row)
    {
        var payload = ToPayload(row);
        return new L12OperationsPolicySnapshot(
            row.Version,
            row.VersionId,
            payload.Season,
            payload.DisasterPool.CardIds.ToArray(),
            payload.CardRestrictions.ToArray(),
            payload.DefaultPresetDeckIds.ToArray(),
            payload.DefaultRoomConfig,
            payload.MatchModes.ToArray(),
            new Dictionary<string, bool>(payload.FeatureFlags, StringComparer.OrdinalIgnoreCase),
            payload.Maintenance,
            payload.Announcements?.ToArray() ?? [],
            ToView(row.ImmediateMaintenance));
    }

    private static L12OperationsConfigView ToView(OperationsConfigRow row)
        => new(row.Version, row.VersionId, ToPayload(row), row.UpdatedBy, row.UpdatedAt,
            ToView(row.ImmediateMaintenance),
            new Dictionary<string, long>(row.SectionRevisions, StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, long>(row.FieldRevisions, StringComparer.OrdinalIgnoreCase));

    private static L12OperationsConfigVersionView ToView(OperationsConfigVersionRow row)
        => new(row.Id, row.Version, row.Action, ToPayload(row.Config), row.ActorId, row.ActorName,
            row.Reason, row.CreatedAt, ToView(row.Config.ImmediateMaintenance), row.Section,
            row.SectionRevision, row.ChangedFields.ToArray());

    private static L12ImmediateMaintenanceView ToView(OperationsImmediateMaintenanceRow row)
        => new(row.Enabled, row.ExpectedDurationHours, row.StartedAt);

    private static OperationsImmediateMaintenanceRow CloneImmediateMaintenance(
        OperationsImmediateMaintenanceRow? row)
        => row is null
            ? new OperationsImmediateMaintenanceRow()
            : new OperationsImmediateMaintenanceRow
            {
                Enabled = row.Enabled,
                ExpectedDurationHours = row.ExpectedDurationHours,
                StartedAt = row.StartedAt,
            };

    private OperationsConfigRow RequireOperationsConfig()
        => _data.OperationsConfig ?? throw new InvalidOperationException("运营配置尚未初始化");

    private static OperationsConfigRow CloneOperationsRow(OperationsConfigRow row)
        => JsonSerializer.Deserialize<OperationsConfigRow>(JsonSerializer.Serialize(row))!;

    private static bool NormalizeOperationsRow(OperationsConfigRow row)
    {
        var changed = false;
        if (row.Version < 1) { row.Version = 1; changed = true; }
        if (string.IsNullOrWhiteSpace(row.VersionId))
        {
            row.VersionId = $"ops-{row.Version:D8}-{Guid.NewGuid():N}";
            changed = true;
        }
        if (row.Season is null) { row.Season = new OperationsSeasonRow(); changed = true; }
        if (row.DisasterPool is null) { row.DisasterPool = new OperationsDisasterPoolRow(); changed = true; }
        if (row.DisasterPool.CardIds is null) { row.DisasterPool.CardIds = []; changed = true; }
        if (!row.DisasterPool.AnnihilationLocked) { row.DisasterPool.AnnihilationLocked = true; changed = true; }
        if (row.CardRestrictions is null) { row.CardRestrictions = []; changed = true; }
        if (row.DefaultPresetDeckIds is null) { row.DefaultPresetDeckIds = []; changed = true; }
        if (row.DefaultRoomConfig is null)
        {
            row.DefaultRoomConfig = new OperationsDefaultRoomConfigRow();
            changed = true;
        }
        if (string.IsNullOrWhiteSpace(row.DefaultRoomConfig.MatchModeId))
        { row.DefaultRoomConfig.MatchModeId = "casual"; changed = true; }
        if (string.IsNullOrWhiteSpace(row.DefaultRoomConfig.Spectating))
        { row.DefaultRoomConfig.Spectating = "public"; changed = true; }
        if (string.IsNullOrWhiteSpace(row.DefaultRoomConfig.HandVisibility))
        { row.DefaultRoomConfig.HandVisibility = "request"; changed = true; }
        if (string.IsNullOrWhiteSpace(row.DefaultRoomConfig.DisasterMode))
        { row.DefaultRoomConfig.DisasterMode = "all"; changed = true; }
        if (row.MatchModes is null) { row.MatchModes = []; changed = true; }
        if (row.FeatureFlags is null)
        { row.FeatureFlags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); changed = true; }
        if (row.Maintenance is null) { row.Maintenance = new OperationsMaintenanceRow(); changed = true; }
        if (row.ImmediateMaintenance is null)
        {
            row.ImmediateMaintenance = new OperationsImmediateMaintenanceRow();
            changed = true;
        }
        if (row.ImmediateMaintenance.ExpectedDurationHours is < 1 or > 168)
        {
            row.ImmediateMaintenance.ExpectedDurationHours = 2;
            changed = true;
        }
        if (row.ImmediateMaintenance.Enabled && row.ImmediateMaintenance.StartedAt is null)
        {
            row.ImmediateMaintenance.StartedAt = row.UpdatedAt == default ? DateTimeOffset.UtcNow : row.UpdatedAt;
            changed = true;
        }
        else if (!row.ImmediateMaintenance.Enabled && row.ImmediateMaintenance.StartedAt is not null)
        {
            row.ImmediateMaintenance.StartedAt = null;
            changed = true;
        }
        if (row.Announcements is null) { row.Announcements = []; changed = true; }
        row.SectionRevisions = row.SectionRevisions is null
            ? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, long>(row.SectionRevisions, StringComparer.OrdinalIgnoreCase);
        foreach (var section in WritableOperationsSections)
        {
            if (row.SectionRevisions.TryGetValue(section, out var revision) && revision >= 1) continue;
            row.SectionRevisions[section] = 1;
            changed = true;
        }
        row.FieldRevisions = row.FieldRevisions is null
            ? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, long>(row.FieldRevisions, StringComparer.OrdinalIgnoreCase);
        foreach (var field in OperationsSectionFields(ToPayload(row)))
        {
            if (row.FieldRevisions.TryGetValue(field, out var revision) && revision >= 1) continue;
            row.FieldRevisions[field] = 1;
            changed = true;
        }
        if (row.LastChangedSections is null) { row.LastChangedSections = []; changed = true; }
        if (row.LastChangedFields is null) { row.LastChangedFields = []; changed = true; }
        if (string.IsNullOrWhiteSpace(row.UpdatedBy)) { row.UpdatedBy = "系统"; changed = true; }
        if (row.UpdatedAt == default) { row.UpdatedAt = DateTimeOffset.UtcNow; changed = true; }
        return changed;
    }

    private static void EnsureOperationsVersion(OperationsConfigRow current, long? expectedVersion)
    {
        if (expectedVersion is { } expected && expected != current.Version)
            throw new L12OperationsConfigException("operations_version_conflict", "运营配置已在后台更新，未覆盖最新数据；当前编辑已保留，可继续编辑后提交");
    }

    private static void EnsureOperationsPermission(L12AccountView actor, L12Permission permission)
    {
        if (!L12Authorization.HasPermission(actor, permission))
            throw new L12OperationsConfigException("permission_denied", "账号缺少运营配置权限");
    }

    private static string RequireOperationsReason(string? reason)
        => RequireOperationsText(reason, "变更理由", 500);

    private static string RequireOperationsId(string? value, string label)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (!OperationsIdPattern.IsMatch(normalized))
            throw new L12OperationsConfigException("invalid_operations_config", $"{label}格式无效");
        return normalized;
    }

    private static string RequireSeasonId(string? value)
    {
        var normalized = NormalizeSeasonIdentity(value);
        if (!OperationsIdPattern.IsMatch(normalized))
            throw new L12OperationsConfigException("invalid_operations_config", "赛季 ID格式无效");
        return normalized;
    }

    private static string NormalizeSeasonIdentity(string? value)
        => (value ?? string.Empty).Trim().Normalize(NormalizationForm.FormKC);

    private static bool SeasonIdsEqual(string? left, string? right)
        => string.Equals(NormalizeSeasonIdentity(left), NormalizeSeasonIdentity(right),
            StringComparison.OrdinalIgnoreCase);

    private IReadOnlyList<string>? NormalizeMasterExclusions(L12CardRestrictionConfig rule)
    {
        if (rule.ExcludedMasterIds is not { Count: > 0 } ids) return null;
        if (!string.IsNullOrWhiteSpace(rule.MasterId))
            throw new L12OperationsConfigException("invalid_restriction_scope", "只有通用禁限可以设置例外主宰");
        var unique = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            var key = RequireCardId(id, "例外主宰卡号");
            if (key == "S01-02M2" || _officialCards.Count > 0 &&
                (!_officialCards.TryGetValue(key, out var master) || master.CardType != "master"))
                throw new L12OperationsConfigException("invalid_restriction_exception", $"无效的例外主宰：{key}");
            unique.Add(key);
        }
        return Array.AsReadOnly(unique.ToArray());
    }

    private static string RequireCardId(string? value, string label)
    {
        var normalized = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalized.Length is < 3 or > 64 || !normalized.All(character =>
                char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.'))
            throw new L12OperationsConfigException("invalid_operations_config", $"{label}格式无效");
        return normalized;
    }

    private static string RequireOperationsText(string? value, string label, int maxLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length is < 1 || normalized.Length > maxLength || normalized.Any(char.IsControl))
            throw new L12OperationsConfigException("invalid_operations_config", $"{label}长度或字符无效");
        return normalized;
    }

    private static string OptionalOperationsText(string? value, int maxLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length > maxLength || normalized.Any(char.IsControl))
            throw new L12OperationsConfigException("invalid_operations_config", "配置文本长度或字符无效");
        return normalized;
    }

    private static string OptionalOperationsMultilineText(string? value, int maxLength)
    {
        var normalized = (value ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n').Trim();
        if (normalized.Length > maxLength || normalized.Any(character => character != '\n' && char.IsControl(character)))
            throw new L12OperationsConfigException("invalid_operations_config", "配置文本长度或字符无效");
        return normalized;
    }

    private static string NormalizeOperationsChoice(string? value, string label, params string[] allowed)
    {
        var normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!allowed.Contains(normalized, StringComparer.Ordinal))
            throw new L12OperationsConfigException("invalid_operations_config",
                $"{label}必须为 {string.Join("、", allowed)} 之一");
        return normalized;
    }

    private static bool IsSeasonActive(L12SeasonConfig season, DateTimeOffset now)
        => string.Equals(season.Status, "active", StringComparison.OrdinalIgnoreCase)
           && (season.StartsAt is null || season.StartsAt <= now)
           && (season.EndsAt is null || season.EndsAt > now);

    private static void EnsureTimeRange(DateTimeOffset? startsAt, DateTimeOffset? endsAt, string label)
    {
        if (startsAt is not null && endsAt is not null && startsAt >= endsAt)
            throw new L12OperationsConfigException("invalid_time_range", $"{label}开始时间必须早于结束时间");
    }
}
