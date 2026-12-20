using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamNest.Models;
using TeamNest.Repositories;
using TeamNest.Services;

namespace TeamNest.Controllers;

// Claim-based: only users with an OrganizationId claim (members of a workspace)
[Authorize(Policy = AppPolicies.HasWorkspace)]
public class NotificationsController : Controller
{
    private readonly INotificationRepository _notifications;
    private readonly ICurrentUserService _currentUser;

    public NotificationsController(INotificationRepository notifications, ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _currentUser = currentUser;
    }

    // GET: /Notifications/Bell   (AJAX: a controller can return a view component's HTML directly)
    [HttpGet]
    public IActionResult Bell()
    {
        return ViewComponent("NotificationBell");
    }

    // POST: /Notifications/MarkAllRead   (AJAX)
    [HttpPost]
    public async Task<IActionResult> MarkAllRead()
    {
        await _notifications.MarkAllReadAsync(_currentUser.UserId);
        return Json(new { success = true });
    }
}
