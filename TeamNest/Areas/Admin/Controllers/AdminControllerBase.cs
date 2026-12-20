using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamNest.Models;

namespace TeamNest.Areas.Admin.Controllers;

/// <summary>
/// Base class for every Admin portal controller.
///   [Area("Admin")]                          → URLs start with /Admin and views come from Areas/Admin/Views
///   [Authorize(Roles = AppRoles.SuperAdmin)] → role-based authorization: only platform admins get in
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.SuperAdmin)]
public abstract class AdminControllerBase : Controller
{
    // Shared cache key for the overview numbers (see DashboardController)
    protected const string StatsCacheKey = "admin:platform-stats";
}
