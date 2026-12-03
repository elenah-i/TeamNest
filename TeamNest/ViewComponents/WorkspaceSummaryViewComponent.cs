using Microsoft.AspNetCore.Mvc;
using TeamNest.Models.ViewModels;
using TeamNest.Services;

namespace TeamNest.ViewComponents;

/// <summary>
/// Sidebar card with the workspace name and the signed-in user.
/// Shown on every app page, so it reads the organization from the in-memory cache.
/// Used in _AppLayout.cshtml with: &lt;vc:workspace-summary /&gt;
/// </summary>
public class WorkspaceSummaryViewComponent : ViewComponent
{
    private readonly IWorkspaceCache _cache;
    private readonly ICurrentUserService _currentUser;

    public WorkspaceSummaryViewComponent(IWorkspaceCache cache, ICurrentUserService currentUser)
    {
        _cache = cache;
        _currentUser = currentUser;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var organization = await _cache.GetOrganizationAsync(_currentUser.OrganizationId);

        return View(new WorkspaceSummaryViewModel
        {
            OrganizationName = organization?.Name ?? "Workspace",
            FullName = _currentUser.FullName,
            Role = _currentUser.Role
        });
    }
}
