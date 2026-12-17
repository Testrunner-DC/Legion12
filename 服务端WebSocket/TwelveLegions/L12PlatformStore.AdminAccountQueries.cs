namespace TwelveLegions.Server;

public sealed record L12AdminAccountPageView(IReadOnlyList<L12AccountView> Items,
    int Page, int PageSize, int Total, int ActiveCount, int DeletedCount)
{
    public IReadOnlyList<string> PermissionKeys => L12Authorization.AllPermissionKeys;
}

public sealed record L12AccountAccessFilter(string? Role = null, string? Qualification = null,
    string? Source = null, string? Status = null, string? Permission = null);

public sealed partial class L12PlatformStore
{
    // Compatibility Accounts() remains unchanged. Only this explicit query
    // projects one bounded page; searching never hydrates private deck bodies.
    public L12AdminAccountPageView QueryAccounts(int page = 1, int pageSize = 10,
        string? search = null, bool deleted = false, CancellationToken cancellationToken = default,
        L12AccountAccessFilter? filter = null)
    {
        search = search?.Trim() ?? string.Empty;
        if (search.Length > 200) throw new ArgumentException("账号搜索最多200个字符", nameof(search));
        filter ??= new();
        L12Permission permission = default;
        if (filter.Role is not (null or "admin" or "player")
            || filter.Qualification is not (null or "director" or "tournament" or "organizer")
            || filter.Source is not (null or "admin" or "granted" or "organizer")
            || filter.Status is not (null or "active" or "disabled")
            || (filter.Permission is not null && !L12Authorization.TryFromKey(filter.Permission, out permission)))
            throw new ArgumentException("账号权限筛选条件无效");
        pageSize = Math.Clamp(pageSize, 1, 100);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            // The host may still run an existing event after losing creation rights.
            // Resolve ownership once per query. Only the requested page is projected.
            var hosts = _data.Tournaments.Select(t => t.OrganizerAccountId).ToHashSet(StringComparer.Ordinal);
            bool MatchesAccess(AccountRow row)
            {
                if (filter.Role != null && row.Role != filter.Role) return false;
                if (filter.Status != null && row.Disabled != (filter.Status == "disabled")) return false;
                if (filter.Permission != null && !L12Authorization.HasPermission(row.Role, permission)) return false;
                var eligible = TournamentEligibilityAllows(row.Role, row.TournamentEligibility?.Status);
                var source = row.Role == "admin" ? "admin" : row.DirectorGranted ? "granted"
                    : eligible || hosts.Contains(row.Id) ? "organizer" : null;
                if (filter.Source != null && source != filter.Source) return false;
                return filter.Qualification switch
                {
                    "director" => source is "admin" or "granted",
                    "organizer" => source == "organizer",
                    "tournament" => eligible,
                    _ => true
                };
            }
            var deletedCount = _data.Accounts.Count(row => row.Deleted);
            var matching = _data.Accounts.Where(row =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return row.Deleted == deleted && MatchesAccess(row) && (search.Length == 0
                    || PublicUsername(row).Contains(search, StringComparison.OrdinalIgnoreCase)
                    || row.Id.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || MaskEmail(row.Email)?.Contains(search, StringComparison.OrdinalIgnoreCase) == true
                    || row.DisabledReason?.Contains(search, StringComparison.OrdinalIgnoreCase) == true);
            }).OrderBy(row => row.CreatedAt).ThenBy(row => row.Id, StringComparer.Ordinal).ToArray();
            var pages = Math.Max(1, (int)Math.Ceiling(matching.Length / (double)pageSize));
            page = Math.Clamp(page, 1, pages);
            cancellationToken.ThrowIfCancellationRequested();
            return new(matching.Skip((page - 1) * pageSize).Take(pageSize)
                    .Select(row => ToView(row) with { OrganizerOfTournament = hosts.Contains(row.Id) }).ToArray(),
                page, pageSize, matching.Length, _data.Accounts.Count - deletedCount, deletedCount);
        }
    }
}
