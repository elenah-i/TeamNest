using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using TeamNest.Areas.Admin.Models;
using TeamNest.Repositories;
using TeamNest.Services;

namespace TeamNest.Areas.Admin.Controllers;

public class OrganizationsController : AdminControllerBase
{
    private readonly IAdminRepository _admin;
    private readonly IOrganizationRepository _organizations;
    private readonly IWorkspaceCache _workspaceCache;
    private readonly IMemoryCache _cache;

    public OrganizationsController(
        IAdminRepository admin,
        IOrganizationRepository organizations,
        IWorkspaceCache workspaceCache,
        IMemoryCache cache)
    {
        _admin = admin;
        _organizations = organizations;
        _workspaceCache = workspaceCache;
        _cache = cache;
    }

    // GET: /Admin/Organizations?term=acme
    public async Task<IActionResult> Index(string? term)
    {
        return View(new AdminOrganizationsViewModel
        {
            Term = term,
            Organizations = await _admin.GetOrganizationsAsync(term)
        });
    }

    // GET: /Admin/Organizations/Details/5
    public async Task<IActionResult> Details(int id)
    {
        var organization = await _admin.GetOrganizationAsync(id);
        if (organization is null)
        {
            return NotFound();
        }

        return View(new AdminOrganizationDetailsViewModel
        {
            Organization = organization,
            Members = await _organizations.GetMembersAsync(id)
        });
    }

    // POST: /Admin/Organizations/Suspend/5
    [HttpPost]
    public async Task<IActionResult> Suspend(int id)
    {
        return await SetSuspendedAsync(id, suspended: true);
    }

    // POST: /Admin/Organizations/Reactivate/5
    [HttpPost]
    public async Task<IActionResult> Reactivate(int id)
    {
        return await SetSuspendedAsync(id, suspended: false);
    }

    private async Task<IActionResult> SetSuspendedAsync(int id, bool suspended)
    {
        var organization = await _admin.GetOrganizationAsync(id);
        if (organization is null || !await _admin.SetSuspendedAsync(id, suspended))
        {
            return NotFound();
        }

        // Clear cached copies so SuspendedWorkspaceMiddleware sees the change on the next request
        _workspaceCache.RemoveOrganization(id);
        _cache.Remove(StatsCacheKey);

        TempData["Toast"] = suspended
            ? $"{organization.Name} is suspended. Its members can't use the workspace until you reactivate it."
            : $"{organization.Name} is active again.";

        return RedirectToAction(nameof(Details), new { id });
    }
}
