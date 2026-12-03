using Microsoft.AspNetCore.SignalR;
using TeamNest.Hubs;
using TeamNest.Models.Entities;
using TeamNest.Repositories;

namespace TeamNest.Services;

public interface INotificationService
{
    /// <summary>Saves a notification and pushes it live to that user's open tabs.</summary>
    Task NotifyUserAsync(string userId, string message, string? link);

    /// <summary>Tells everyone looking at a project's board to refresh it.</summary>
    Task BoardChangedAsync(int projectId, string message);
}

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notifications;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly ICurrentUserService _currentUser;

    // IHubContext lets controllers and services send SignalR messages from outside the hub
    public NotificationService(
        INotificationRepository notifications,
        IHubContext<NotificationHub> hub,
        ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _hub = hub;
        _currentUser = currentUser;
    }

    public async Task NotifyUserAsync(string userId, string message, string? link)
    {
        // Don't notify people about their own actions
        if (userId == _currentUser.UserId)
        {
            return;
        }

        await _notifications.AddAsync(new Notification
        {
            UserId = userId,
            Message = message,
            Link = link,
            CreatedAt = DateTime.UtcNow
        });

        await _hub.Clients.User(userId).SendAsync("notification", new { message, link });
    }

    public Task BoardChangedAsync(int projectId, string message) =>
        _hub.Clients.Group(NotificationHub.ProjectGroup(projectId)).SendAsync("boardChanged", new
        {
            projectId,
            message,
            byUserId = _currentUser.UserId
        });
}
