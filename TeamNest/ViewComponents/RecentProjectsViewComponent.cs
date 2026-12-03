using Microsoft.AspNetCore.Mvc;
using TeamNest.Services;

namespace TeamNest.ViewComponents;

/// <summary>Sidebar list of boards opened recently in this browser session (stored in Session).</summary>
public class RecentProjectsViewComponent : ViewComponent
{
    private readonly IRecentProjectsService _recentProjects;

    public RecentProjectsViewComponent(IRecentProjectsService recentProjects)
    {
        _recentProjects = recentProjects;
    }

    public IViewComponentResult Invoke()
    {
        return View(_recentProjects.GetAll());
    }
}
