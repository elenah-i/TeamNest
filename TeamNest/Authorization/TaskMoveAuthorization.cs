using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using TeamNest.Models;
using TeamNest.Models.Entities;

namespace TeamNest.Authorization;

/// <summary>
/// Policy-based authorization with a custom requirement.
/// The rule depends on the task itself (resource-based): Owners and Admins can move any task,
/// Members only tasks assigned to them.
/// Used in TasksController.Move:  _authorization.AuthorizeAsync(User, task, AppPolicies.CanMoveTask)
/// </summary>
public class TaskMoveRequirement : IAuthorizationRequirement
{
}

public class TaskMoveAuthorizationHandler : AuthorizationHandler<TaskMoveRequirement, TaskItem>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        TaskMoveRequirement requirement,
        TaskItem task)
    {
        var user = context.User;
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);

        if (user.IsInRole(AppRoles.Owner) || user.IsInRole(AppRoles.Admin))
        {
            context.Succeed(requirement);
        }
        else if (userId is not null && task.AssigneeId == userId)
        {
            context.Succeed(requirement);
        }

        // Not calling Succeed means "not allowed" (unless another handler allows it)
        return Task.CompletedTask;
    }
}
