using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TeamNest.Models;
using TeamNest.Models.Entities;
using TeamNest.Models.ViewModels;
using TeamNest.Repositories;
using TeamNest.Services;

namespace TeamNest.Controllers;

// Claim-based: only users with an OrganizationId claim (members of a workspace)
[Authorize(Policy = AppPolicies.HasWorkspace)]
public class TeamController : Controller
{
    private readonly IOrganizationRepository _organizations;
    private readonly ITaskRepository _tasks;
    private readonly IWorkspaceCache _cache;
    private readonly ICurrentUserService _currentUser;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notifications;

    public TeamController(
        IOrganizationRepository organizations,
        ITaskRepository tasks,
        IWorkspaceCache cache,
        ICurrentUserService currentUser,
        UserManager<ApplicationUser> userManager,
        INotificationService notifications)
    {
        _organizations = organizations;
        _tasks = tasks;
        _cache = cache;
        _currentUser = currentUser;
        _userManager = userManager;
        _notifications = notifications;
    }

    // GET: /Team
    public async Task<IActionResult> Index()
    {
        var organization = await _cache.GetOrganizationAsync(_currentUser.OrganizationId);
        if (organization is null)
        {
            return NotFound();
        }

        var model = new TeamViewModel
        {
            OrganizationName = organization.Name,
            InviteCode = organization.InviteCode,
            Members = await _cache.GetMembersAsync(organization.Id),
            CurrentUserId = _currentUser.UserId,
            IsOwner = _currentUser.IsInRole(AppRoles.Owner)
        };

        return View(model);
    }

    // POST: /Team/RegenerateInviteCode   (AJAX, policy-based: Owner only)
    [HttpPost]
    [Authorize(Policy = AppPolicies.OwnerOnly)]
    public async Task<IActionResult> RegenerateInviteCode()
    {
        var newCode = await _organizations.GenerateUniqueInviteCodeAsync();
        await _organizations.UpdateInviteCodeAsync(_currentUser.OrganizationId, newCode);
        _cache.RemoveOrganization(_currentUser.OrganizationId);   // cached copy has the old code

        return Json(new { success = true, code = newCode, message = "New invite code created. The old one no longer works." });
    }

    // ---------------- Member management (role-based: Owner only) ----------------

    // POST: /Team/ChangeRole   (AJAX)  makes a member an Admin, or an Admin a Member
    [HttpPost]
    [Authorize(Roles = AppRoles.Owner)]
    public async Task<IActionResult> ChangeRole(string userId, string role)
    {
        if (role != AppRoles.Admin && role != AppRoles.Member)
        {
            return BadRequest(new { message = "Choose Admin or Member." });
        }

        var (member, error) = await FindManageableMemberAsync(userId);
        if (member is null)
        {
            return error!;
        }

        // Remove any workspace role, then add the new one
        var currentRoles = await _userManager.GetRolesAsync(member);
        await _userManager.RemoveFromRolesAsync(member, currentRoles.Intersect(AppRoles.WorkspaceRoles));
        await _userManager.AddToRoleAsync(member, role);

        _cache.RemoveMembers(_currentUser.OrganizationId);

        var organization = await _cache.GetOrganizationAsync(_currentUser.OrganizationId);
        await _notifications.NotifyUserAsync(member.Id,
            $"{_currentUser.FullName} changed your role in {organization?.Name} to {role}.",
            Url.Action("Index", "Dashboard"));

        // Their login cookie is rebuilt within a minute (SecurityStampValidator interval in Program.cs)
        return Json(new { success = true, message = $"{member.FullName} is now {(role == AppRoles.Admin ? "an Admin" : "a Member")}. It applies within a minute." });
    }

    // POST: /Team/SetInvitePermission   (AJAX)  gives or takes away the "invite_members" claim
    [HttpPost]
    [Authorize(Roles = AppRoles.Owner)]
    public async Task<IActionResult> SetInvitePermission(string userId, bool enabled)
    {
        var (member, error) = await FindManageableMemberAsync(userId);
        if (member is null)
        {
            return error!;
        }

        // Claims are stored per user in the AspNetUserClaims table
        var claim = new Claim(AppClaimTypes.Permission, AppPermissions.InviteMembers);
        var claims = await _userManager.GetClaimsAsync(member);
        var hasClaim = claims.Any(c => c.Type == claim.Type && c.Value == claim.Value);

        if (enabled && !hasClaim)
        {
            await _userManager.AddClaimAsync(member, claim);
        }
        else if (!enabled && hasClaim)
        {
            await _userManager.RemoveClaimAsync(member, claim);
        }

        _cache.RemoveMembers(_currentUser.OrganizationId);

        return Json(new
        {
            success = true,
            message = enabled
                ? $"{member.FullName} can now see and share the invite code."
                : $"{member.FullName} can no longer see the invite code."
        });
    }

    // POST: /Team/RemoveMember   (AJAX)  takes someone out of this workspace
    [HttpPost]
    [Authorize(Roles = AppRoles.Owner)]
    public async Task<IActionResult> RemoveMember(string userId)
    {
        var (member, error) = await FindManageableMemberAsync(userId);
        if (member is null)
        {
            return error!;
        }

        // 1. Their tasks in this workspace become unassigned
        await _tasks.UnassignUserAsync(member.Id);

        // 2. Remove workspace roles and permission claims
        var roles = await _userManager.GetRolesAsync(member);
        await _userManager.RemoveFromRolesAsync(member, roles.Intersect(AppRoles.WorkspaceRoles));

        var permissionClaims = (await _userManager.GetClaimsAsync(member))
            .Where(c => c.Type == AppClaimTypes.Permission)
            .ToList();
        if (permissionClaims.Count > 0)
        {
            await _userManager.RemoveClaimsAsync(member, permissionClaims);
        }

        // 3. Detach from the organization, and change the security stamp so their current login stops working
        member.OrganizationId = null;
        await _userManager.UpdateAsync(member);
        await _userManager.UpdateSecurityStampAsync(member);

        _cache.RemoveMembers(_currentUser.OrganizationId);
        _cache.RemoveStats(_currentUser.OrganizationId);

        return Json(new { success = true, message = $"{member.FullName} was removed from the workspace. Their tasks are now unassigned." });
    }

    /// <summary>
    /// Loads a user the Owner is allowed to manage: same organization, not themselves, not the Owner.
    /// The user id comes from the browser, so all of this must be checked on the server.
    /// </summary>
    private async Task<(ApplicationUser? Member, IActionResult? Error)> FindManageableMemberAsync(string userId)
    {
        var member = await _userManager.FindByIdAsync(userId ?? string.Empty);

        if (member is null || member.OrganizationId != _currentUser.OrganizationId)
        {
            return (null, NotFound(new { message = "That person isn't in this workspace." }));
        }

        if (member.Id == _currentUser.UserId || await _userManager.IsInRoleAsync(member, AppRoles.Owner))
        {
            return (null, BadRequest(new { message = "The Owner's role can't be changed here." }));
        }

        return (member, null);
    }
}
