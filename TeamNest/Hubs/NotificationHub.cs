using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TeamNest.Models;
using TeamNest.Repositories;

namespace TeamNest.Hubs;

/// <summary>
/// SignalR hub: a live connection between each open browser tab and the server.
///   - Personal notifications go to Clients.User(userId) (SignalR knows the user from the login cookie).
///   - Board updates go to a group per project, which tabs join when they open that board.
/// The browser side is in wwwroot/js/notifications.js and wwwroot/js/board.js.
/// </summary>
// Claim-based: only users with an OrganizationId claim (members of a workspace)
[Authorize(Policy = AppPolicies.HasWorkspace)]
public class NotificationHub : Hub
{
    private readonly IProjectRepository _projects;

    public NotificationHub(IProjectRepository projects)
    {
        _projects = projects;
    }

    public static string ProjectGroup(int projectId) => $"project-{projectId}";

    /// <summary>Called by the board page so this tab receives "boardChanged" messages for that project.</summary>
    public async Task JoinProject(int projectId)
    {
        // Security: only join boards of your own organization
        var organizationClaim = Context.User?.FindFirst(AppClaimTypes.OrganizationId)?.Value;
        if (!int.TryParse(organizationClaim, out var organizationId)
            || !await _projects.ExistsInOrganizationAsync(projectId, organizationId))
        {
            throw new HubException("You can't open this board.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, ProjectGroup(projectId));
    }

    public Task LeaveProject(int projectId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, ProjectGroup(projectId));
}
