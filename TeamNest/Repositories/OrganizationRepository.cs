using Dapper;
using TeamNest.Data;
using TeamNest.Helpers;
using TeamNest.Models;
using TeamNest.Models.Dtos;
using TeamNest.Models.Entities;
using TeamNest.Repositories.Generic;
using TeamNest.Services;

namespace TeamNest.Repositories;

/// <summary>
/// Organization is the tenant itself, so it is NOT an ITenantEntity:
/// the generic base class won't add a tenant filter here (needed on the sign-up page, before login).
/// </summary>
public class OrganizationRepository : Repository<Organization>, IOrganizationRepository
{
    public OrganizationRepository(ISqlConnectionFactory db, ICurrentUserService currentUser)
        : base(db, currentUser)
    {
    }

    public Task<int> CreateAsync(string name, string inviteCode) =>
        AddAsync(new Organization { Name = name, InviteCode = inviteCode, CreatedAt = DateTime.UtcNow });

    public async Task<Organization?> GetByInviteCodeAsync(string inviteCode)
    {
        const string sql = "SELECT Id, Name, InviteCode, CreatedAt, IsSuspended FROM Organizations WHERE InviteCode = @InviteCode;";

        using var connection = Db.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<Organization>(
            sql, new { InviteCode = InviteCodeGenerator.Normalize(inviteCode) });
    }

    public async Task<bool> InviteCodeExistsAsync(string inviteCode)
    {
        const string sql = "SELECT COUNT(1) FROM Organizations WHERE InviteCode = @InviteCode;";

        using var connection = Db.CreateConnection();
        var count = await connection.ExecuteScalarAsync<int>(
            sql, new { InviteCode = InviteCodeGenerator.Normalize(inviteCode) });
        return count > 0;
    }

    public async Task<string> GenerateUniqueInviteCodeAsync()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var code = InviteCodeGenerator.Create();
            if (!await InviteCodeExistsAsync(code))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Could not generate a unique invite code.");
    }

    public async Task UpdateInviteCodeAsync(int organizationId, string inviteCode)
    {
        const string sql = "UPDATE Organizations SET InviteCode = @InviteCode WHERE Id = @Id;";

        using var connection = Db.CreateConnection();
        await connection.ExecuteAsync(sql, new { Id = organizationId, InviteCode = inviteCode });
    }

    public async Task<IEnumerable<TeamMemberDto>> GetMembersAsync(int organizationId)
    {
        // Joins our custom AspNetUsers columns with the Identity role and claim tables.
        // CanInvite = the member has the "invite_members" permission claim in AspNetUserClaims.
        const string sql = @"
            SELECT u.Id, u.FullName, u.Email, u.CreatedAt AS JoinedAt, r.Name AS Role,
                   CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM AspNetUserClaims c
                        WHERE c.UserId = u.Id AND c.ClaimType = @ClaimType AND c.ClaimValue = @ClaimValue)
                   THEN 1 ELSE 0 END AS bit) AS CanInvite
            FROM AspNetUsers u
            LEFT JOIN AspNetUserRoles ur ON ur.UserId = u.Id
            LEFT JOIN AspNetRoles r ON r.Id = ur.RoleId
            WHERE u.OrganizationId = @OrganizationId
            ORDER BY CASE r.Name WHEN 'Owner' THEN 0 WHEN 'Admin' THEN 1 ELSE 2 END, u.FullName;";

        using var connection = Db.CreateConnection();
        return await connection.QueryAsync<TeamMemberDto>(sql, new
        {
            OrganizationId = organizationId,
            ClaimType = AppClaimTypes.Permission,
            ClaimValue = AppPermissions.InviteMembers
        });
    }

    public async Task<WorkspaceStats> GetStatsAsync(int organizationId)
    {
        // QueryMultiple: three SELECTs, one round trip to the database
        const string sql = @"
            SELECT COUNT(*) AS TotalProjects,
                   ISNULL(SUM(CASE WHEN Status = @ActiveProject THEN 1 ELSE 0 END), 0) AS ActiveProjects
            FROM Projects
            WHERE OrganizationId = @OrganizationId AND IsDeleted = 0;

            SELECT ISNULL(SUM(CASE WHEN t.Status <> @DoneTask THEN 1 ELSE 0 END), 0) AS OpenTasks,
                   ISNULL(SUM(CASE WHEN t.Status = @DoneTask THEN 1 ELSE 0 END), 0) AS DoneTasks
            FROM Tasks t
            INNER JOIN Projects p ON p.Id = t.ProjectId AND p.IsDeleted = 0
            WHERE t.OrganizationId = @OrganizationId AND t.IsDeleted = 0;

            SELECT COUNT(*) FROM AspNetUsers WHERE OrganizationId = @OrganizationId;";

        using var connection = Db.CreateConnection();
        using var results = await connection.QueryMultipleAsync(sql, new
        {
            OrganizationId = organizationId,
            ActiveProject = (int)ProjectStatus.Active,
            DoneTask = (int)TaskItemStatus.Done
        });

        var stats = await results.ReadSingleAsync<WorkspaceStats>();
        var tasks = await results.ReadSingleAsync<WorkspaceStats>();
        stats.OpenTasks = tasks.OpenTasks;
        stats.DoneTasks = tasks.DoneTasks;
        stats.MemberCount = await results.ReadSingleAsync<int>();
        return stats;
    }
}
