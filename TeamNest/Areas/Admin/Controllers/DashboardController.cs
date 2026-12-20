using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using TeamNest.Areas.Admin.Models;
using TeamNest.Models.Dtos;
using TeamNest.Repositories;

namespace TeamNest.Areas.Admin.Controllers;

public class DashboardController : AdminControllerBase
{
    private readonly IAdminRepository _admin;
    private readonly IMemoryCache _cache;

    public DashboardController(IAdminRepository admin, IMemoryCache cache)
    {
        _admin = admin;
        _cache = cache;
    }

    // GET: /Admin
    public async Task<IActionResult> Index()
    {
        // In-memory cache: the platform totals scan every table, so keep them for one minute
        var stats = await _cache.GetOrCreateAsync(StatsCacheKey, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            return _admin.GetStatsAsync();
        }) ?? new PlatformStats();

        var model = new AdminDashboardViewModel
        {
            Stats = stats,
            RecentOrganizations = await _admin.GetOrganizationsAsync(term: null, top: 6)
        };

        return View(model);
    }
}
