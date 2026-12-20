using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using TeamNest.Authorization;
using TeamNest.Models;
using TeamNest.Models.Entities;

namespace TeamNest.Tests.Authorization;

/// <summary>Pure unit tests for the custom policy handler that decides who may move a task.</summary>
public class TaskMoveAuthorizationHandlerTests
{
    private readonly TaskMoveAuthorizationHandler _handler = new();

    [Theory]
    [InlineData(AppRoles.Owner)]
    [InlineData(AppRoles.Admin)]
    public async Task OwnersAndAdmins_CanMoveAnyTask(string role)
    {
        var user = CreateUser("user-1", role);
        var task = new TaskItem { AssigneeId = "someone-else" };

        Assert.True(await IsAllowedAsync(user, task));
    }

    [Fact]
    public async Task Member_CanMoveATaskAssignedToThem()
    {
        var user = CreateUser("member-1", AppRoles.Member);
        var task = new TaskItem { AssigneeId = "member-1" };

        Assert.True(await IsAllowedAsync(user, task));
    }

    [Fact]
    public async Task Member_CannotMoveSomeoneElsesTask()
    {
        var user = CreateUser("member-1", AppRoles.Member);
        var task = new TaskItem { AssigneeId = "member-2" };

        Assert.False(await IsAllowedAsync(user, task));
    }

    [Fact]
    public async Task Member_CannotMoveAnUnassignedTask()
    {
        var user = CreateUser("member-1", AppRoles.Member);
        var task = new TaskItem { AssigneeId = null };

        Assert.False(await IsAllowedAsync(user, task));
    }

    private async Task<bool> IsAllowedAsync(ClaimsPrincipal user, TaskItem task)
    {
        var requirement = new TaskMoveRequirement();
        var context = new AuthorizationHandlerContext(new[] { requirement }, user, task);

        await _handler.HandleAsync(context);

        return context.HasSucceeded;
    }

    private static ClaimsPrincipal CreateUser(string userId, string role) =>
        new(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Role, role)
        }, authenticationType: "Test"));
}
