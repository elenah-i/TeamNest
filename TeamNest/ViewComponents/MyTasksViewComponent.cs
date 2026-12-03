using Microsoft.AspNetCore.Mvc;
using TeamNest.Repositories;
using TeamNest.Services;

namespace TeamNest.ViewComponents;

/// <summary>
/// "My tasks" widget for the dashboard. Takes a parameter:
///   &lt;vc:my-tasks count="6"&gt;&lt;/vc:my-tasks&gt;
/// </summary>
public class MyTasksViewComponent : ViewComponent
{
    private readonly ITaskRepository _tasks;
    private readonly ICurrentUserService _currentUser;

    public MyTasksViewComponent(ITaskRepository tasks, ICurrentUserService currentUser)
    {
        _tasks = tasks;
        _currentUser = currentUser;
    }

    public async Task<IViewComponentResult> InvokeAsync(int count = 5)
    {
        var tasks = await _tasks.GetOpenTasksForUserAsync(_currentUser.UserId, count);
        return View(tasks);
    }
}
