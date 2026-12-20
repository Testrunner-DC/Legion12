using System.Globalization;
using System.Text.Json.Serialization;

namespace TwelveLegions.Server;

public sealed record L12PublicTournamentCountsView(
    int Registered,
    int CheckedIn,
    int Active,
    int Waitlisted);

public sealed record L12PublicTournamentSummaryView(
    string Code,
    string Name,
    string OrganizerName,
    string Status,
    string Format,
    string Phase,
    int MaxPlayers,
    DateTimeOffset? StartAt,
    int RoundMinutes,
    int CheckInMinutes,
    string OperationMode,
    L12PublicTournamentCountsView Counts);

public sealed record L12PublicTournamentSummaryPage(
    IReadOnlyList<L12PublicTournamentSummaryView> Items,
    int Page,
    int PageSize,
    int Total,
    int TotalPages);

public sealed record L12PublicTournamentCardRestrictionView(
    string CardId,
    int MaxCopies,
    string? MasterId,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? ExcludedMasterIds = null);

public sealed record L12PublicTournamentRulesView(
    string Ruleset,
    string DisasterMode,
    string BanList,
    IReadOnlyList<string> DisasterCardIds,
    IReadOnlyList<L12PublicTournamentCardRestrictionView> CardRestrictions,
    string DeckVisibility,
    int SwissRounds,
    int? CutSize,
    int LateGraceMinutes,
    L12RankedTimeControlConfig TimeControl);

public sealed record L12PublicTournamentParticipantView(string Name, string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] L12TournamentFinishView? Finish = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] L12AwardList? AwardList = null);

public sealed record L12AwardList(string MasterId, IReadOnlyList<string> CardIds,
    IReadOnlyList<string> MoraleIds, IReadOnlyList<string> SpecialIds);

public sealed record L12PublicTournamentMatchView(
    int Table,
    string? PlayerAName,
    string? PlayerBName,
    string Status,
    string? Result,
    DateTimeOffset? StartedAt,
    DateTimeOffset? Deadline);

public sealed record L12PublicTournamentStandingView(
    int RoundNumber,
    int Rank,
    string Name,
    int Wins,
    int Losses,
    int Draws,
    int Byes,
    int OpponentScore,
    int OpponentsOpponentScore);

public sealed record L12PublicTournamentRoundView(
    int Number,
    string Stage,
    string Status,
    DateTimeOffset? StartedAt,
    IReadOnlyList<L12PublicTournamentMatchView> Matches,
    IReadOnlyList<L12PublicTournamentStandingView> Standings);

public sealed record L12PublicMasterUsage(string MasterId, int Players, int Advanced);

public sealed record L12PublicTournamentDetailView(
    string Code,
    string Name,
    string OrganizerName,
    string Status,
    string Format,
    string Phase,
    int MaxPlayers,
    DateTimeOffset? StartAt,
    int RoundMinutes,
    int CheckInMinutes,
    L12PublicTournamentCountsView Counts,
    string Description,
    string RegistrationVisibility,
    bool RegistrationOpen,
    string OperationMode,
    int IntermissionMinutes,
    string AutomationStatus,
    DateTimeOffset? NextAutomaticActionAt,
    L12PublicTournamentRulesView Rules,
    IReadOnlyList<L12PublicTournamentParticipantView> Participants,
    IReadOnlyList<L12PublicTournamentRoundView> Rounds,
    IReadOnlyList<L12PublicTournamentStandingView> FinalStandings, DateTimeOffset? RegistrationOpensAt = null, DateTimeOffset? RegistrationClosesAt = null, string Announcement = "",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] L12SwissPairingPolicyView? PairingPolicy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] L12TournamentSupplementView? Supplement = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SupplementMinutes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] L12TournamentProgress? Progress = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<L12PublicMasterUsage>? MasterUsage = null);

public sealed partial class L12PlatformStore
{
    public L12PublicTournamentSummaryPage PublicTournamentSummaries(string? section, string? format,
        string? search, int page = 1, int pageSize = 24, DateTimeOffset? startFrom = null,
        DateTimeOffset? startTo = null)
    {
        var cacheKey = string.Join('\u001f', "tournaments", section ?? string.Empty, format ?? string.Empty,
            search ?? string.Empty, page.ToString(CultureInfo.InvariantCulture),
            pageSize.ToString(CultureInfo.InvariantCulture), startFrom?.UtcDateTime.Ticks.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            startTo?.UtcDateTime.Ticks.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
        return GetOrCreatePublicReadCache(cacheKey, () => PublicTournamentSummariesCore(section, format, search,
            page, pageSize, startFrom, startTo));
    }

    private L12PublicTournamentSummaryPage PublicTournamentSummariesCore(string? section, string? format,
        string? search, int page = 1, int pageSize = 24, DateTimeOffset? startFrom = null,
        DateTimeOffset? startTo = null)
    {
        lock (_gate)
        {
            var normalizedSection = string.IsNullOrWhiteSpace(section)
                ? "discover" : Allowed(section, "公开赛事分类", "discover", "history");
            var normalizedFormat = string.IsNullOrWhiteSpace(format)
                ? null : Allowed(format, "赛制", "single", "swiss", "swiss-cut", "league");
            var normalizedSearch = search?.Trim() ?? string.Empty;
            if (normalizedSearch.Length > 100) throw new ArgumentException("搜索文字不能超过 100 个字符");
            if (startFrom is not null && startTo is not null && startFrom > startTo)
                throw new ArgumentException("开始时间范围无效");
            page = Math.Clamp(page, 1, 10_000);
            pageSize = Math.Clamp(pageSize, 1, 100);

            IEnumerable<TournamentRow> query = _data.Tournaments.Where(row => row.Visibility == "public");
            query = normalizedSection == "history"
                ? query.Where(row => row.Status is "completed" or "canceled")
                : query.Where(row => row.Status is not ("completed" or "canceled"));
            if (normalizedFormat is not null)
                query = query.Where(row => row.Format == normalizedFormat);
            if (startFrom is not null) query = query.Where(row => row.StartAt >= startFrom);
            if (startTo is not null) query = query.Where(row => row.StartAt < startTo);
            if (normalizedSearch.Length > 0)
                query = query.Where(row => row.Name.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase)
                    || row.Code.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase)
                    || PublicTournamentAccountName(row.OrganizerAccountId)
                        .Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase));

            var rows = (normalizedSection == "history"
                    ? query.OrderByDescending(row => row.CompletedAt ?? row.CanceledAt ?? row.UpdatedAt)
                        .ThenBy(row => row.Code, StringComparer.Ordinal)
                    : query.OrderBy(row => row.StartAt ?? DateTimeOffset.MaxValue)
                        .ThenByDescending(row => row.UpdatedAt)
                        .ThenBy(row => row.Code, StringComparer.Ordinal))
                .ToArray();
            var total = rows.Length;
            var offset = (page - 1L) * pageSize;
            L12PublicTournamentSummaryView[] items = offset >= total ? [] : rows.Skip((int)offset).Take(pageSize)
                .Select(ToPublicTournamentSummary).ToArray();
            return new L12PublicTournamentSummaryPage(items, page, pageSize, total,
                total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize));
        }
    }

    public L12PublicTournamentDetailView? PublicTournamentByCode(string code)
    {
        lock (_gate)
        {
            var normalized = code.Trim();
            if (normalized.Length is < 1 or > 64) return null;
            var row = _data.Tournaments.FirstOrDefault(item => item.Visibility == "public"
                && string.Equals(item.Code, normalized, StringComparison.OrdinalIgnoreCase));
            return row is null ? null : ToPublicTournamentDetail(row);
        }
    }

    private L12PublicTournamentSummaryView ToPublicTournamentSummary(TournamentRow row)
        => new(row.Code, row.Name, PublicTournamentAccountName(row.OrganizerAccountId), row.Status,
            row.Format, row.Phase, row.MaxPlayers, row.StartAt, row.RoundMinutes, row.CheckInMinutes,
            row.OperationMode, PublicTournamentCounts(row));

    private L12PublicTournamentDetailView ToPublicTournamentDetail(TournamentRow row)
    {
        var namesVisible = row.RegistrationVisibility == "public";
        var finishes = namesVisible ? TournamentFinishes(row) : null;
        // Never project a private deck snapshot, even for a privileged reader.
        L12AwardList? Award(TournamentParticipantRow item)
        {
            if (!item.AwardPublished || !CanShareAward(row, item, finishes?.GetValueOrDefault(item.AccountId))
                || AccountById(item.AccountId) is not { Deleted: false }) return null;
            var source = ReadTournamentDeckPayload(item.Deck);
            PreflightOnlineDeckProjection([source]);
            var payload = ExpandRuntimeDeckPayload(source);
            return new(item.Deck.MasterId, payload.MainCards.ToArray(), payload.MoraleCards.ToArray(), payload.SpecialCards.ToArray());
        }
        var participants = namesVisible
            ? row.Participants.Where(item => !item.Removed)
                .Select(item => new L12PublicTournamentParticipantView(
                    PublicTournamentAccountName(item.AccountId), PublicTournamentParticipantStatus(item),
                    finishes!.GetValueOrDefault(item.AccountId), Award(item)))
                .ToArray()
            : [];
        var rounds = row.Rounds.OrderBy(item => item.Number).Select(round =>
            new L12PublicTournamentRoundView(round.Number, round.Stage, round.Status, round.StartedAt,
                round.Matches.OrderBy(item => item.Table).Select(match =>
                    new L12PublicTournamentMatchView(match.Table,
                        namesVisible ? PublicTournamentAccountName(match.PlayerAAccountId) : null,
                        namesVisible && match.PlayerBAccountId is not null
                            ? PublicTournamentAccountName(match.PlayerBAccountId) : null,
                        match.Status, match.Status == "completed" ? match.Result : null,
                        match.StartedAt, match.Deadline)).ToArray(),
                namesVisible && round.Status == "completed" && round.StandingsCapturedAt is not null
                    ? round.Standings.OrderBy(item => item.Rank).Select(ToPublicTournamentStanding).ToArray()
                    : [])).ToArray();
        var rules = new L12PublicTournamentRulesView(row.Rules.Ruleset, row.Rules.DisasterMode,
            row.Rules.BanList, row.Rules.DisasterCardIds.ToArray(), row.Rules.CardRestrictions
                .Select(item => new L12PublicTournamentCardRestrictionView(item.CardId, item.MaxCopies,
                    item.MasterId, item.ExcludedMasterIds)).ToArray(), row.Rules.DeckVisibility, row.SwissRounds, row.CutSize,
            row.LateGraceMinutes, NormalizeRankedTimeControl(row.TimeControl));
        return new L12PublicTournamentDetailView(row.Code, row.Name,
            PublicTournamentAccountName(row.OrganizerAccountId), row.Status, row.Format, row.Phase,
            row.MaxPlayers, row.StartAt, row.RoundMinutes, row.CheckInMinutes, PublicTournamentCounts(row),
            row.Description, row.RegistrationVisibility, IsRegistrationAvailable(row, DateTimeOffset.UtcNow), row.OperationMode,
            row.IntermissionMinutes, row.AutomationStatus, row.NextAutomaticActionAt,
            rules, participants, rounds,
            namesVisible
                ? row.FinalSwissStandings.OrderBy(item => item.Rank).Select(ToPublicTournamentStanding).ToArray()
                : [], row.RegistrationOpensAt, row.RegistrationClosesAt, row.Announcement ?? string.Empty, SwissPairingPolicy(row),
            SupplementView(row, null),
            // Announce only the configured duration until the public window has its own status.
            row.Status == "registration" && row.Supplement is null ? SupplementMinutes(row) : null, Progress(row, null),
            PublicMasterUsage(row));
    }

    private static IReadOnlyList<L12PublicMasterUsage>? PublicMasterUsage(TournamentRow row)
    {
        if (row.Status != "completed" || row.Visibility != "public" || row.RegistrationVisibility != "public"
            || row.Rules.DeckVisibility is not ("after" or "always")) return null;
        var seated = new HashSet<string>(StringComparer.Ordinal);
        var advanced = new HashSet<string>(StringComparer.Ordinal);
        foreach (var round in row.Rounds.Where(r => r.Status == "completed"))
        foreach (var match in round.Matches)
        foreach (var id in new[] { match.PlayerAAccountId, match.PlayerBAccountId })
        {
            if (string.IsNullOrEmpty(id)) continue;
            seated.Add(id);
            if (row.Format == "swiss-cut" && round.Stage == "elimination") advanced.Add(id);
        }
        return row.Participants.Where(p => !p.Removed && !p.Waitlisted && seated.Contains(p.AccountId)
                && p.Deck.LockedAt is not null && !string.IsNullOrWhiteSpace(p.Deck.MasterId))
            .GroupBy(p => p.Deck.MasterId, StringComparer.Ordinal)
            .Select(g => new L12PublicMasterUsage(g.Key, g.Count(), g.Count(p => advanced.Contains(p.AccountId))))
            .OrderByDescending(item => item.Players).ThenBy(item => item.MasterId, StringComparer.Ordinal).ToArray();
    }

    private L12PublicTournamentStandingView ToPublicTournamentStanding(TournamentStandingRow row)
        => new(row.RoundNumber, row.Rank, PublicTournamentAccountName(row.AccountId), row.Wins,
            row.Losses, row.Draws, row.Byes, row.OpponentScore, row.OpponentsOpponentScore);

    private static L12PublicTournamentCountsView PublicTournamentCounts(TournamentRow row)
        => new(row.Participants.Count(item => !item.Removed && !item.Dropped && !item.Waitlisted),
            row.Participants.Count(item => !item.Removed && !item.Dropped && !item.Waitlisted
                && item.TournamentCheckedInAt is not null),
            row.Participants.Count(item => !item.Removed && !item.Dropped && !item.Waitlisted
                && item.TournamentCheckedInAt is not null),
            row.Participants.Count(item => !item.Removed && !item.Dropped && item.Waitlisted));

    private static string PublicTournamentParticipantStatus(TournamentParticipantRow row)
        => row.Waitlisted ? "waitlisted"
            : row.Dropped ? "dropped"
            : row.Eliminated ? "eliminated"
            : row.TournamentCheckedInAt is not null ? "checked-in"
            : "registered";

    private string PublicTournamentAccountName(string accountId)
        => AccountById(accountId) is { } account ? PublicUsername(account) : "已删除账号";
}
