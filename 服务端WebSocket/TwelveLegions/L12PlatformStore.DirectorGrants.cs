namespace TwelveLegions.Server;

public sealed record L12DirectorGrantRequest(bool? Granted, string? Reason, int? ExpectedPermissionVersion);

public sealed partial class L12PlatformStore
{
    // Same account version as role and eligibility changes. A concurrent change must
    // invalidate the confirmation even if the director flag itself did not change.
    internal L12AccountView SetDirectorGrant(L12AccountView actor, string accountId,
        L12DirectorGrantRequest request, L12AdminAuditContext context)
    {
        if (request.Granted is not bool granted || request.ExpectedPermissionVersion is not > 0)
            throw new ArgumentException("请确认导播授权操作并提供当前权限版本");
        var reason = RequireText(request.Reason, "导播授权操作理由", 500);
        lock (_gate)
        {
            var staff = _data.Accounts.FirstOrDefault(x => x.Id == actor.Id);
            if (staff is null || staff.Disabled || staff.Deleted || staff.PermissionVersion != actor.PermissionVersion ||
                !L12Authorization.HasPermission(staff.Role, L12Permission.AdminAccountRolesWrite))
                throw new L12TournamentScopeException("当前账号无权管理导播资格");
            var row = _data.Accounts.FirstOrDefault(x => x.Id == accountId && !x.Deleted)
                ?? throw new KeyNotFoundException("账号不存在或已删除");
            if (row.Id == staff.Id || row.Role == "admin" || row.Username == "Admin")
                throw new L12TournamentScopeException("管理员自带完全导播，不能在此修改本人或管理员资格");
            if (row.PermissionVersion != request.ExpectedPermissionVersion || row.DirectorGranted == granted)
                throw new L12TournamentVersionConflictException("账号权限已变化，请刷新后再操作");
            if (granted && row.Disabled)
                throw new L12TournamentVersionConflictException("不能向已禁用账号授予完全导播");
            row.DirectorGranted = granted;
            row.PermissionVersion++;
            AddAdminAudit(ToView(staff), "account", granted ? "director-grant" : "director-revoke",
                row.Id, granted ? "none" : "full", granted ? "full" : "none", reason,
                context with { ExpectedVersion = request.ExpectedPermissionVersion, Reason = reason });
            SaveFrom(SaveEntry.Admin);
            return ToView(row);
        }
    }
}
