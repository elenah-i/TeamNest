using Dapper;
using TeamNest.Data;
using TeamNest.Models;
using TeamNest.Models.Dtos;

namespace TeamNest.Repositories;

/// <summary>
/// Queries for the Admin portal. These deliberately look across ALL organizations,
/// so this is not a tenant-filtered Repository&lt;T&gt;. Only SuperAdmin controllers use it.
/// </summary>
public interface IAdminRepository
{
    Task<PlatformStats> GetStatsAsync();
    Task<IEnumerable<AdminOrganizationRow>> GetOrganizationsAsync(string? term, int? top = null);
    Task<AdminOrganizationRow?> GetOrganizationAsync(int organizationId);
    Task<bool> SetSuspendedAsync(int organizationId, bool suspended);
    Task<IEnumerable<AdminUserRow>> GetUsersAsync(string? term);
}

public class AdminRepository : IAdminRepository
{
    private readonly ISqlConnectionFactory _db;

    public AdminRepository(ISqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<PlatformStats> GetStatsAsync()
    {
        const string sql = @"
            SELECT
                (SELECT COUNT(*) FROM Organizations) AS Organizations,
                (SELECT COUNT(*) FROM Organizations WHERE IsSuspended = 1) AS SuspendedOrganizations,
                (SELECT COUNT(*) FROM AspNetUsers WHERE OrganizationId IS NOT NULL) AS Users,
                (SELECT COUNT(*) FROM AspNetUsers WHERE OrganizationId IS NOT NULL
                                                    AND CreatedAt >= DATEADD(day, -7, SYSUTCDATETIME())) AS NewUsersLast7Days,
                (SELECT COUNT(*) FROM Projects WHERE IsDeleted = 0) AS Projects,
                (SELECT COUNT(*) FROM Tasks WHERE IsDeleted = 0) AS Tasks,
                (SELECT COUNT(*) FROM Tasks WHERE IsDeleted = 0 AND Status = 3) AS TasksDone;";

        using var connection = _db.CreateConnection();
        return await connection.QuerySingleAsync<PlatformStats>(sql);
    }

    // Shared SELECT for the organization list and the details page
    private const string OrganizationSelect = @"
        SELECT {0} o.Id, o.Name, o.InviteCode, o.CreatedAt, o.IsSuspended,
               owner.FullName AS OwnerName, owner.Email AS OwnerEmail,
               (SELECT COUNT(*) FROM AspNetUsers u WHERE u.OrganizationId = o.Id) AS MemberCount,
               (SELECT COUNT(*) FROM Projects p WHERE p.OrganizationId = o.Id AND p.IsDeleted = 0) AS ProjectCount,
               (SELECT COUNT(*) FROM Tasks t WHERE t.OrganizationId = o.Id AND t.IsDeleted = 0) AS TaskCount
        FROM Organizations o
        OUTER APPLY (
            SELECT TOP (1) u.FullName, u.Email
            FROM AspNetUsers u
            INNER JOIN AspNetUserRoles ur ON ur.UserId = u.Id
            INNER JOIN AspNetRoles r ON r.Id = ur.RoleId AND r.Name = @OwnerRole
            WHERE u.OrganizationId = o.Id
        ) owner";

    public async Task<IEnumerable<AdminOrganizationRow>> GetOrganizationsAsync(string? term, int? top = null)
    {
        var sql = string.Format(OrganizationSelect, top.HasValue ? "TOP (@Top)" : string.Empty) + @"
            WHERE (@Term IS NULL OR o.Name LIKE @Term OR owner.Email LIKE @Term)
            ORDER BY o.CreatedAt DESC;";

        var parameters = new DynamicParameters(new { OwnerRole = AppRoles.Owner, Top = top ?? 0 });
        parameters.Add("Term", string.IsNullOrWhiteSpace(term) ? null : $"%{term.Trim()}%", System.Data.DbType.String);

        using var connection = _db.CreateConnection();
        return await connection.QueryAsync<AdminOrganizationRow>(sql, parameters);
    }

    public async Task<AdminOrganizationRow?> GetOrganizationAsync(int organizationId)
    {
        var sql = string.Format(OrganizationSelect, string.Empty) + " WHERE o.Id = @Id;";

        using var connection = _db.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<AdminOrganizationRow>(
            sql, new { Id = organizationId, OwnerRole = AppRoles.Owner });
    }

    public async Task<bool> SetSuspendedAsync(int organizationId, bool suspended)
    {
        const string sql = "UPDATE Organizations SET IsSuspended = @Suspended WHERE Id = @Id;";

        using var connection = _db.CreateConnection();
        return await connection.ExecuteAsync(sql, new { Id = organizationId, Suspended = suspended }) > 0;
    }

    public async Task<IEnumerable<AdminUserRow>> GetUsersAsync(string? term)
    {
        const string sql = @"
            SELECT TOP (200) u.Id, u.FullName, u.Email, u.CreatedAt, u.LockoutEnd,
                   u.OrganizationId, o.Name AS OrganizationName,
                   (SELECT TOP (1) r.Name FROM AspNetUserRoles ur
                    INNER JOIN AspNetRoles r ON r.Id = ur.RoleId
                    WHERE ur.UserId = u.Id) AS Role
            FROM AspNetUsers u
            LEFT JOIN Organizations o ON o.Id = u.OrganizationId
            WHERE (@Term IS NULL OR u.FullName LIKE @Term OR u.Email LIKE @Term OR o.Name LIKE @Term)
            ORDER BY u.CreatedAt DESC;";

        var parameters = new DynamicParameters();
        parameters.Add("Term", string.IsNullOrWhiteSpace(term) ? null : $"%{term.Trim()}%", System.Data.DbType.String);

        using var connection = _db.CreateConnection();
        return await connection.QueryAsync<AdminUserRow>(sql, parameters);
    }
}
