using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamNest.Models;
using TeamNest.Models.ViewModels;
using TeamNest.Repositories;
using TeamNest.Services;

namespace TeamNest.Controllers;

// Claim-based: only users with an OrganizationId claim (members of a workspace)
[Authorize(Policy = AppPolicies.HasWorkspace)]
public class DashboardController : Controller
{
    private readonly IWorkspaceCache _cache;
    private readonly IProjectRepository _projects;
    private readonly ICurrentUserService _currentUser;

    public DashboardController(
        IWorkspaceCache cache,
        IProjectRepository projects,
        ICurrentUserService currentUser)
    {
        _cache = cache;
        _projects = projects;
        _currentUser = currentUser;
    }

    public async Task<IActionResult> Index()
    {
        var organizationId = _currentUser.OrganizationId;
        var organization = await _cache.GetOrganizationAsync(organizationId);   // in-memory cache

        if (organization is null)
        {
            return NotFound();
        }

        var model = new DashboardViewModel
        {
            FullName = _currentUser.FullName,
            OrganizationName = organization.Name,
            InviteCode = organization.InviteCode,
            Role = _currentUser.Role,
            Stats = await _cache.GetStatsAsync(organizationId),
            RecentProjects = await _projects.GetRecentAsync(5)
        };

        return View(model);
    }
}
