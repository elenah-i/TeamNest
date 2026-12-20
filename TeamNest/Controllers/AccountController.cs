using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TeamNest.Helpers;
using TeamNest.Models;
using TeamNest.Models.Entities;
using TeamNest.Models.ViewModels;
using TeamNest.Repositories;
using TeamNest.Services;

namespace TeamNest.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IOrganizationRepository _organizations;
    private readonly IWorkspaceCache _cache;
    private readonly ILogger<AccountController> _logger;

    // Dependency Injection: ASP.NET Core passes these in automatically
    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IOrganizationRepository organizations,
        IWorkspaceCache cache,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _organizations = organizations;
        _cache = cache;
        _logger = logger;
    }

    // ---------------- Login ----------------

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToHome(User);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // We use the email as the Identity user name
        var result = await _signInManager.PasswordSignInAsync(
            model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _logger.LogInformation("User {Email} logged in.", model.Email);

            // Start with an empty session so nothing from a previous user on this browser carries over
            HttpContext.Session.Clear();

            // The cookie was just created, so build the principal to decide where this user goes
            var signedInUser = await _userManager.FindByEmailAsync(model.Email);
            var principal = await _signInManager.CreateUserPrincipalAsync(signedInUser!);

            // Only redirect to pages on our own site (prevents "open redirect" attacks)
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl) && signedInUser!.OrganizationId.HasValue)
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToHome(principal);
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "This account is locked. Try again later or contact the site administrator.");
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
        return View(model);
    }

    // ---------------- Register ----------------

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToHome(User);
        }

        return View(new RegisterViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        int organizationId;
        string role;
        var createdNewOrganization = false;

        if (model.Choice == WorkspaceChoice.Join)
        {
            var organization = await _organizations.GetByInviteCodeAsync(model.InviteCode!);
            if (organization is null)
            {
                ModelState.AddModelError(nameof(model.InviteCode), "No organization uses this code. Check it and try again.");
                return View(model);
            }

            if (organization.IsSuspended)
            {
                ModelState.AddModelError(nameof(model.InviteCode), "This workspace is suspended and can't take new members.");
                return View(model);
            }

            organizationId = organization.Id;
            role = AppRoles.Member;
        }
        else
        {
            var inviteCode = await _organizations.GenerateUniqueInviteCodeAsync();
            organizationId = await _organizations.CreateAsync(model.OrganizationName!.Trim(), inviteCode);
            role = AppRoles.Owner;
            createdNewOrganization = true;
        }

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            FullName = model.FullName.Trim(),
            OrganizationId = organizationId,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, model.Password);

        if (!result.Succeeded)
        {
            // Identity couldn't create the user (e.g. email already taken).
            // Remove the organization we just made so we don't leave an empty one behind.
            if (createdNewOrganization)
            {
                await _organizations.DeleteAsync(organizationId);
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, role);
        await _signInManager.SignInAsync(user, isPersistent: false);
        HttpContext.Session.Clear();

        // The team list and member count changed for this organization
        _cache.RemoveMembers(organizationId);
        _cache.RemoveStats(organizationId);

        _logger.LogInformation("New user {Email} registered as {Role}.", model.Email, role);

        TempData["Toast"] = createdNewOrganization
            ? $"Welcome to TeamNest! Your workspace \"{model.OrganizationName}\" is ready."
            : "Welcome to TeamNest! You've joined your team's workspace.";

        return RedirectToAction("Index", "Dashboard");
    }

    // Remote validation endpoint, called by AJAX from the register form.
    // Returns true when valid, or an error message string when not.
    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> CheckInviteCode(string? inviteCode)
    {
        if (string.IsNullOrWhiteSpace(inviteCode))
        {
            return Json(true); // the "required" rule handles empty values
        }

        var organization = await _organizations.GetByInviteCodeAsync(inviteCode);
        if (organization is null)
        {
            return Json("No organization uses this code. Check it and try again.");
        }

        return Json(organization.IsSuspended ? "This workspace is suspended and can't take new members." : true);
    }

    // ---------------- Join a workspace (signed in, but no organization) ----------------
    // Happens to someone an Owner removed from their workspace.

    [HttpGet]
    [Authorize]
    public IActionResult Join()
    {
        if (User.HasClaim(c => c.Type == AppClaimTypes.OrganizationId) || User.IsInRole(AppRoles.SuperAdmin))
        {
            return RedirectToHome(User);
        }

        return View(new JoinWorkspaceViewModel());
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Join(JoinWorkspaceViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToAction(nameof(Login));
        }

        if (user.OrganizationId.HasValue || User.IsInRole(AppRoles.SuperAdmin))
        {
            return RedirectToHome(User);
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var organization = await _organizations.GetByInviteCodeAsync(model.InviteCode);
        if (organization is null || organization.IsSuspended)
        {
            ModelState.AddModelError(nameof(model.InviteCode),
                organization is null ? "No organization uses this code. Check it and try again." : "This workspace is suspended and can't take new members.");
            return View(model);
        }

        user.OrganizationId = organization.Id;
        await _userManager.UpdateAsync(user);
        await _userManager.AddToRoleAsync(user, AppRoles.Member);

        // Rebuild the login cookie right away so it gets the new OrganizationId and role claims
        await _signInManager.RefreshSignInAsync(user);
        HttpContext.Session.Clear();

        _cache.RemoveMembers(organization.Id);
        _cache.RemoveStats(organization.Id);

        TempData["Toast"] = $"You've joined {organization.Name}.";
        return RedirectToAction("Index", "Dashboard");
    }

    // ---------------- Suspended workspace ----------------

    // SuspendedWorkspaceMiddleware sends members of a suspended workspace here
    [HttpGet]
    [Authorize]
    public IActionResult Suspended()
    {
        return View();
    }

    /// <summary>Where a signed-in user belongs: Admin portal, join page, or their dashboard.</summary>
    private IActionResult RedirectToHome(System.Security.Claims.ClaimsPrincipal principal)
    {
        if (principal.IsInRole(AppRoles.SuperAdmin))
        {
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }

        if (!principal.HasClaim(c => c.Type == AppClaimTypes.OrganizationId))
        {
            return RedirectToAction(nameof(Join));
        }

        return RedirectToAction("Index", "Dashboard", new { area = "" });
    }

    // ---------------- Logout & access denied ----------------

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
