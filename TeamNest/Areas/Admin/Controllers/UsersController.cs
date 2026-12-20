using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TeamNest.Areas.Admin.Models;
using TeamNest.Models;
using TeamNest.Models.Entities;
using TeamNest.Repositories;

namespace TeamNest.Areas.Admin.Controllers;

public class UsersController : AdminControllerBase
{
    private readonly IAdminRepository _admin;
    private readonly UserManager<ApplicationUser> _userManager;

    public UsersController(IAdminRepository admin, UserManager<ApplicationUser> userManager)
    {
        _admin = admin;
        _userManager = userManager;
    }

    // GET: /Admin/Users?term=ayesha
    public async Task<IActionResult> Index(string? term)
    {
        return View(new AdminUsersViewModel
        {
            Term = term,
            Users = await _admin.GetUsersAsync(term),
            CurrentUserId = _userManager.GetUserId(User) ?? string.Empty
        });
    }

    // POST: /Admin/Users/Lock/abc-123
    [HttpPost]
    public async Task<IActionResult> Lock(string id, string? term)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == _userManager.GetUserId(User) || await _userManager.IsInRoleAsync(user, AppRoles.SuperAdmin))
        {
            TempData["Toast"] = "Platform admin accounts can't be locked here.";
            return RedirectToAction(nameof(Index), new { term });
        }

        // Lockout until far in the future = locked until an admin unlocks it
        await _userManager.SetLockoutEnabledAsync(user, true);
        await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);

        // New security stamp: their current login stops working within a minute
        await _userManager.UpdateSecurityStampAsync(user);

        TempData["Toast"] = $"{user.FullName} is locked and will be signed out.";
        return RedirectToAction(nameof(Index), new { term });
    }

    // POST: /Admin/Users/Unlock/abc-123
    [HttpPost]
    public async Task<IActionResult> Unlock(string id, string? term)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);

        TempData["Toast"] = $"{user.FullName} can log in again.";
        return RedirectToAction(nameof(Index), new { term });
    }
}
