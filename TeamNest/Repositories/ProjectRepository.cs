using Dapper;
using TeamNest.Data;
using TeamNest.Models.Dtos;
using TeamNest.Models.Entities;
using TeamNest.Repositories.Generic;
using TeamNest.Services;

namespace TeamNest.Repositories;

public class ProjectRepository : Repository<Project>, IProjectRepository
{
    public ProjectRepository(ISqlConnectionFactory db, ICurrentUserService currentUser)
        : base(db, currentUser)
    {
    }

    // Projects with their task counts (for the progress bar)
    private const string ListQuery = @"
        SELECT {0} p.Id, p.Name, p.Description, p.Status, p.StartDate, p.DueDate, p.CreatedAt,
               u.FullName AS CreatedByName,
               ISNULL(t.TaskCount, 0) AS TaskCount,
               ISNULL(t.DoneCount, 0) AS DoneCount
        FROM Projects p
        LEFT JOIN AspNetUsers u ON u.Id = p.CreatedByUserId
        LEFT JOIN (
            SELECT ProjectId,
                   COUNT(*) AS TaskCount,
                   SUM(CASE WHEN Status = @DoneTask THEN 1 ELSE 0 END) AS DoneCount
            FROM Tasks
            WHERE OrganizationId = @TenantId AND IsDeleted = 0
            GROUP BY ProjectId
        ) t ON t.ProjectId = p.Id
        WHERE p.OrganizationId = @TenantId AND p.IsDeleted = 0";

    public async Task<IEnumerable<ProjectListItem>> SearchAsync(string? term, ProjectStatus? status)
    {
        var sql = string.Format(ListQuery, string.Empty) + @"
              AND (@Term IS NULL OR p.Name LIKE @Term OR p.Description LIKE @Term)
              AND (@Status IS NULL OR p.Status = @Status)
            ORDER BY p.CreatedAt DESC;";

        var parameters = CreateParameters(new { DoneTask = (int)TaskItemStatus.Done, Status = (int?)status });
        parameters.Add("Term", string.IsNullOrWhiteSpace(term) ? null : $"%{term.Trim()}%", System.Data.DbType.String);

        using var connection = Db.CreateConnection();
        return await connection.QueryAsync<ProjectListItem>(sql, parameters);
    }

    public async Task<IEnumerable<ProjectListItem>> GetRecentAsync(int count)
    {
        var sql = string.Format(ListQuery, "TOP (@Count)") + " ORDER BY p.CreatedAt DESC;";

        using var connection = Db.CreateConnection();
        return await connection.QueryAsync<ProjectListItem>(
            sql, CreateParameters(new { Count = count, DoneTask = (int)TaskItemStatus.Done }));
    }

    public async Task<bool> ExistsInOrganizationAsync(int projectId, int organizationId)
    {
        const string sql = @"
            SELECT COUNT(1) FROM Projects
            WHERE Id = @ProjectId AND OrganizationId = @OrganizationId AND IsDeleted = 0;";

        using var connection = Db.CreateConnection();
        return await connection.ExecuteScalarAsync<int>(
            sql, new { ProjectId = projectId, OrganizationId = organizationId }) > 0;
    }
}
