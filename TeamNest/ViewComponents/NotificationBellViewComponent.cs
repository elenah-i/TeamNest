using Microsoft.AspNetCore.Mvc;
using TeamNest.Models.ViewModels;
using TeamNest.Repositories;
using TeamNest.Services;

namespace TeamNest.ViewComponents;

/// <summary>
/// The bell in the top bar with the unread count and latest notifications.
/// Rendered in the layout with &lt;vc:notification-bell /&gt;, and also returned by
/// NotificationsController.Bell so JavaScript can refresh it after a SignalR message.
/// </summary>
public class NotificationBellViewComponent : ViewComponent
{
    private readonly INotificationRepository _notifications;
    private readonly ICurrentUserService _currentUser;

    public NotificationBellViewComponent(INotificationRepository notifications, ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _currentUser = currentUser;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = _currentUser.UserId;

        return View(new NotificationBellViewModel
        {
            UnreadCount = await _notifications.GetUnreadCountAsync(userId),
            Items = await _notifications.GetRecentForUserAsync(userId, 8)
        });
    }
}
