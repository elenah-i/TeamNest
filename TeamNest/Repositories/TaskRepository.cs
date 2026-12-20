using Dapper;
using TeamNest.Data;
using TeamNest.Models.Dtos;
using TeamNest.Models.Entities;
using TeamNest.Repositories.Generic;
using TeamNest.Services;

namespace TeamNest.Repositories;

public interface ITaskRepository : IRepository<TaskItem>
{
    Task<IEnumerable<TaskCardDto>> GetBoardAsync(int projectId);
    Task<IEnumerable<MyTaskDto>> GetOpenTasksForUserAsync(string userId, int count);
    Task<int> GetNextPositionAsync(int projectId, TaskItemStatus status);

    /// <summary>Moves a card to a column and saves the new order of that column.</summary>
    Task<bool> MoveAsync(int taskId, int projectId, TaskItemStatus status, IReadOnlyList<int> orderedIds);

    /// <summary>Clears the assignee on every task of this organization assigned to the user (used when they're removed).</summary>
    Task<int> UnassignUserAsync(string userId);
}

public class TaskRepository : Repository<TaskItem>, ITaskRepository
{
    public TaskRepository(ISqlConnectionFactory db, ICurrentUserService currentUser)
        : base(db, currentUser)
    {
    }

    public async Task<IEnumerable<TaskCardDto>> GetBoardAsync(int projectId)
    {
        const string sql = @"
            SELECT t.Id, t.ProjectId, t.Title, t.Description, t.Status, t.Priority,
                   t.AssigneeId, u.FullName AS AssigneeName, t.DueDate, t.Position
            FROM Tasks t
            LEFT JOIN AspNetUsers u ON u.Id = t.AssigneeId
            WHERE t.ProjectId = @ProjectId AND t.OrganizationId = @TenantId AND t.IsDeleted = 0
            ORDER BY t.Status, t.Position, t.Id;";

        using var connection = Db.CreateConnection();
        return await connection.QueryAsync<TaskCardDto>(sql, CreateParameters(new { ProjectId = projectId }));
    }

    public async Task<IEnumerable<MyTaskDto>> GetOpenTasksForUserAsync(string userId, int count)
    {
        // Overdue and soonest first; tasks without a due date go last
        const string sql = @"
            SELECT TOP (@Count) t.Id, t.Title, t.ProjectId, p.Name AS ProjectName,
                   t.Status, t.Priority, t.DueDate
            FROM Tasks t
            INNER JOIN Projects p ON p.Id = t.ProjectId AND p.IsDeleted = 0
            WHERE t.AssigneeId = @UserId
              AND t.Status <> @Done
              AND t.OrganizationId = @TenantId
              AND t.IsDeleted = 0
            ORDER BY CASE WHEN t.DueDate IS NULL THEN 1 ELSE 0 END, t.DueDate, t.Priority DESC;";

        using var connection = Db.CreateConnection();
        return await connection.QueryAsync<MyTaskDto>(
            sql, CreateParameters(new { UserId = userId, Count = count, Done = (int)TaskItemStatus.Done }));
    }

    public async Task<int> GetNextPositionAsync(int projectId, TaskItemStatus status)
    {
        const string sql = @"
            SELECT ISNULL(MAX(Position), -1) + 1 FROM Tasks
            WHERE ProjectId = @ProjectId AND Status = @Status AND OrganizationId = @TenantId AND IsDeleted = 0;";

        using var connection = Db.CreateConnection();
        return await connection.ExecuteScalarAsync<int>(
            sql, CreateParameters(new { ProjectId = projectId, Status = (int)status }));
    }

    public async Task<bool> MoveAsync(int taskId, int projectId, TaskItemStatus status, IReadOnlyList<int> orderedIds)
    {
        const string moveSql = @"
            UPDATE Tasks SET Status = @Status, UpdatedAt = SYSUTCDATETIME()
            WHERE Id = @Id AND ProjectId = @ProjectId AND OrganizationId = @TenantId AND IsDeleted = 0;";

        const string orderSql = @"
            UPDATE Tasks SET Position = @Position
            WHERE Id = @Id AND ProjectId = @ProjectId AND Status = @Status
              AND OrganizationId = @TenantId AND IsDeleted = 0;";

        using var connection = Db.CreateConnection();
        connection.Open();

        // A transaction: either the move and the new order are both saved, or neither is
        using var transaction = connection.BeginTransaction();

        var moved = await connection.ExecuteAsync(moveSql, new
        {
            Id = taskId,
            ProjectId = projectId,
            Status = (int)status,
            TenantId
        }, transaction);

        if (moved == 0)
        {
            transaction.Rollback();
            return false;
        }

        // Dapper runs the UPDATE once for each item in the list
        var tenantId = TenantId;
        await connection.ExecuteAsync(orderSql, orderedIds.Select((id, index) => new
        {
            Id = id,
            Position = index,
            ProjectId = projectId,
            Status = (int)status,
            TenantId = tenantId
        }), transaction);

        transaction.Commit();
        return true;
    }

    public async Task<int> UnassignUserAsync(string userId)
    {
        const string sql = @"
            UPDATE Tasks SET AssigneeId = NULL, UpdatedAt = SYSUTCDATETIME()
            WHERE AssigneeId = @UserId AND OrganizationId = @TenantId AND IsDeleted = 0;";

        using var connection = Db.CreateConnection();
        return await connection.ExecuteAsync(sql, CreateParameters(new { UserId = userId }));
    }
}
