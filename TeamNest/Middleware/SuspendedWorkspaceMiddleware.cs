using TeamNest.Models;
using TeamNest.Services;

namespace TeamNest.Middleware;

/// <summary>
/// Custom middleware #3: blocks members of a workspace that a platform admin suspended.
/// Runs after UseAuthentication (so it knows the user) and before the controllers.
///   - Normal page → redirect to /Account/Suspended
///   - AJAX or SignalR request → 403 Forbidden
/// The organization is read from the in-memory cache, so this adds no database query on most requests.
/// </summary>
public class SuspendedWorkspaceMiddleware
{
    private static readonly string[] AllowedPaths = { "/Account/Suspended", "/Account/Logout" };

    private readonly RequestDelegate _next;

    public SuspendedWorkspaceMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    // Scoped services (like IWorkspaceCache) are passed to InvokeAsync, not the constructor
    public async Task InvokeAsync(HttpContext context, IWorkspaceCache cache)
    {
        var organizationClaim = context.User.FindFirst(AppClaimTypes.OrganizationId)?.Value;

        if (context.User.Identity?.IsAuthenticated == true
            && int.TryParse(organizationClaim, out var organizationId)
            && !AllowedPaths.Any(p => context.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)))
        {
            var organization = await cache.GetOrganizationAsync(organizationId);

            if (organization?.IsSuspended == true)
            {
                var isAjax = context.Request.Headers.XRequestedWith == "XMLHttpRequest"
                             || context.Request.Path.StartsWithSegments("/hubs");

                if (isAjax)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsJsonAsync(new { message = "This workspace has been suspended." });
                }
                else
                {
                    context.Response.Redirect("/Account/Suspended");
                }
                return;   // stop here: the rest of the pipeline doesn't run
            }
        }

        await _next(context);
    }
}
