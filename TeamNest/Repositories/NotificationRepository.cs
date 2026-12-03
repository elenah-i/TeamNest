using Dapper;
using TeamNest.Data;
using TeamNest.Models.Entities;
using TeamNest.Repositories.Generic;
using TeamNest.Services;

namespace TeamNest.Repositories;

public interface INotificationRepository : IRepository<Notification>
{
    Task<IEnumerable<Notification>> GetRecentForUserAsync(string userId, int count);
    Task<int> GetUnreadCountAsync(string userId);
    Task MarkAllReadAsync(string userId);
}

public class NotificationRepository : Repository<Notification>, INotificationRepository
{
    public NotificationRepository(ISqlConnectionFactory db, ICurrentUserService currentUser)
        : base(db, currentUser)
    {
    }

    public async Task<IEnumerable<Notification>> GetRecentForUserAsync(string userId, int count)
    {
        const string sql = @"
            SELECT TOP (@Count) Id, OrganizationId, UserId, Message, Link, IsRead, CreatedAt
            FROM Notifications
            WHERE UserId = @UserId AND OrganizationId = @TenantId
            ORDER BY CreatedAt DESC;";

        using var connection = Db.CreateConnection();
        return await connection.QueryAsync<Notification>(sql, CreateParameters(new { UserId = userId, Count = count }));
    }

    public async Task<int> GetUnreadCountAsync(string userId)
    {
        const string sql = @"
            SELECT COUNT(*) FROM Notifications
            WHERE UserId = @UserId AND IsRead = 0 AND OrganizationId = @TenantId;";

        using var connection = Db.CreateConnection();
        return await connection.ExecuteScalarAsync<int>(sql, CreateParameters(new { UserId = userId }));
    }

    public async Task MarkAllReadAsync(string userId)
    {
        const string sql = @"
            UPDATE Notifications SET IsRead = 1
            WHERE UserId = @UserId AND IsRead = 0 AND OrganizationId = @TenantId;";

        using var connection = Db.CreateConnection();
        await connection.ExecuteAsync(sql, CreateParameters(new { UserId = userId }));
    }
}
