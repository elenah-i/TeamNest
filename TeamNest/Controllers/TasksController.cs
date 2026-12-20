using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TeamNest.Helpers;
using TeamNest.Models;
using TeamNest.Models.Dtos;
using TeamNest.Models.Entities;
using TeamNest.Models.ViewModels;
using TeamNest.Repositories;
using TeamNest.Repositories.Generic;
using TeamNest.Services;

namespace TeamNest.Controllers;

// Claim-based: only users with an OrganizationId claim (members of a workspace)
[Authorize(Policy = AppPolicies.HasWorkspace)]
public class TasksController : Controller
{
    private readonly ITaskRepository _tasks;
    private readonly IRepository<Project> _projects;   // the generic repository is enough here
    private readonly IWorkspaceCache _cache;
    private readonly IRecentProjectsService _recentProjects;
    private readonly INotificationService _notifications;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuthorizationService _authorization;

    public TasksController(
        ITaskRepository tasks,
        IRepository<Project> projects,
        IWorkspaceCache cache,
        IRecentProjectsService recentProjects,
        INotificationService notifications,
        ICurrentUserService currentUser,
        IAuthorizationService authorization)
    {
        _tasks = tasks;
        _projects = projects;
        _cache = cache;
        _recentProjects = recentProjects;
        _notifications = notifications;
        _currentUser = currentUser;
        _authorization = authorization;
    }

    private static string MineOnlyKey(int projectId) => $"Board:{projectId}:MineOnly";

    // ---------------- Board ----------------

    // GET: /Tasks/Board/5   (5 = project id)
    public async Task<IActionResult> Board(int id)
    {
        var project = await _projects.GetByIdAsync(id);
        if (project is null)
        {
            return NotFound();
        }

        // Session: remember this board in the sidebar's "Recent" list
        _recentProjects.Add(project.Id, project.Name);

        return View(await BuildBoardAsync(project));
    }

    // GET: /Tasks/Columns/5   (AJAX: just the four columns as HTML)
    [HttpGet]
    public async Task<IActionResult> Columns(int id)
    {
        var project = await _projects.GetByIdAsync(id);
        if (project is null)
        {
            return NotFound();
        }

        return PartialView("_BoardColumns", await BuildBoardAsync(project));
    }

    // POST: /Tasks/MineOnly/5   (AJAX: the "Only my tasks" switch, remembered in Session)
    [HttpPost]
    public IActionResult MineOnly(int id, bool enabled)
    {
        HttpContext.Session.SetInt32(MineOnlyKey(id), enabled ? 1 : 0);
        return Json(new { success = true });
    }

    private async Task<BoardViewModel> BuildBoardAsync(Project project)
    {
        var mineOnly = HttpContext.Session.GetInt32(MineOnlyKey(project.Id)) == 1;
        var userId = _currentUser.UserId;
        var allTasks = (await _tasks.GetBoardAsync(project.Id)).ToList();
        var visible = mineOnly ? allTasks.Where(t => t.AssigneeId == userId).ToList() : allTasks;

        return new BoardViewModel
        {
            ProjectId = project.Id,
            ProjectName = project.Name,
            ProjectStatus = project.Status,
            ProjectDescription = project.Description,
            MineOnly = mineOnly,
            CanManage = await CanManageAsync(),
            CurrentUserId = userId,
            TotalTasks = allTasks.Count,
            DoneTasks = allTasks.Count(t => t.Status == TaskItemStatus.Done),
            Columns = Enum.GetValues<TaskItemStatus>()
                .Select(status => new BoardColumn
                {
                    Status = status,
                    Title = status.GetDisplayName(),
                    Tasks = visible.Where(t => t.Status == status).ToList()
                })
                .ToList()
        };
    }

    // ---------------- Create ----------------

    // GET: /Tasks/Create?projectId=5   (AJAX: the form for the modal)
    [HttpGet]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Create(int projectId, TaskItemStatus status = TaskItemStatus.ToDo)
    {
        if (await _projects.GetByIdAsync(projectId) is null)
        {
            return NotFound();
        }

        var model = new TaskFormViewModel { ProjectId = projectId, Status = status };
        await FillAssigneeOptionsAsync(model);
        return PartialView("_TaskForm", model);
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Create(TaskFormViewModel model)
    {
        var project = await _projects.GetByIdAsync(model.ProjectId);
        if (project is null)
        {
            return NotFound();
        }

        await ValidateAssigneeAsync(model);
        if (!ModelState.IsValid)
        {
            await FillAssigneeOptionsAsync(model);
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return PartialView("_TaskForm", model);
        }

        var task = new TaskItem
        {
            ProjectId = project.Id,
            Title = model.Title.Trim(),
            Description = model.Description?.Trim(),
            Status = model.Status,
            Priority = model.Priority,
            AssigneeId = string.IsNullOrEmpty(model.AssigneeId) ? null : model.AssigneeId,
            DueDate = model.DueDate,
            Position = await _tasks.GetNextPositionAsync(project.Id, model.Status),
            CreatedByUserId = _currentUser.UserId,
            CreatedAt = DateTime.UtcNow
        };

        await _tasks.AddAsync(task);   // generic repository method

        if (task.AssigneeId is not null)
        {
            await _notifications.NotifyUserAsync(task.AssigneeId,
                $"{_currentUser.FullName} assigned you \"{task.Title}\" in {project.Name}.",
                Url.Action(nameof(Board), new { id = project.Id }));
        }

        await AfterBoardChangeAsync(project.Id, $"{_currentUser.FullName} added \"{task.Title}\".");
        return Json(new { success = true, message = "Task added." });
    }

    // ---------------- Edit ----------------

    // GET: /Tasks/Edit/12   (AJAX: the form for the modal)
    [HttpGet]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Edit(int id)
    {
        var task = await _tasks.GetByIdAsync(id);
        if (task is null)
        {
            return NotFound();
        }

        var model = new TaskFormViewModel
        {
            Id = task.Id,
            ProjectId = task.ProjectId,
            Title = task.Title,
            Description = task.Description,
            Status = task.Status,
            Priority = task.Priority,
            AssigneeId = task.AssigneeId,
            DueDate = task.DueDate
        };
        await FillAssigneeOptionsAsync(model);
        return PartialView("_TaskForm", model);
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Edit(int id, TaskFormViewModel model)
    {
        // Load → change → save: the generic UpdateAsync writes every column
        var task = await _tasks.GetByIdAsync(id);
        if (task is null)
        {
            return NotFound();
        }

        model.Id = id;
        model.ProjectId = task.ProjectId;
        await ValidateAssigneeAsync(model);
        if (!ModelState.IsValid)
        {
            await FillAssigneeOptionsAsync(model);
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return PartialView("_TaskForm", model);
        }

        var newAssignee = string.IsNullOrEmpty(model.AssigneeId) ? null : model.AssigneeId;
        var assigneeChanged = newAssignee != task.AssigneeId;

        if (model.Status != task.Status)
        {
            task.Position = await _tasks.GetNextPositionAsync(task.ProjectId, model.Status);
        }

        task.Title = model.Title.Trim();
        task.Description = model.Description?.Trim();
        task.Status = model.Status;
        task.Priority = model.Priority;
        task.AssigneeId = newAssignee;
        task.DueDate = model.DueDate;
        task.UpdatedAt = DateTime.UtcNow;

        await _tasks.UpdateAsync(task);

        if (assigneeChanged && newAssignee is not null)
        {
            var project = await _projects.GetByIdAsync(task.ProjectId);
            await _notifications.NotifyUserAsync(newAssignee,
                $"{_currentUser.FullName} assigned you \"{task.Title}\" in {project?.Name}.",
                Url.Action(nameof(Board), new { id = task.ProjectId }));
        }

        await AfterBoardChangeAsync(task.ProjectId, $"{_currentUser.FullName} updated \"{task.Title}\".");
        return Json(new { success = true, message = "Task saved." });
    }

    // ---------------- Move (drag and drop) ----------------

    // POST: /Tasks/Move   (AJAX, JSON body)
    [HttpPost]
    public async Task<IActionResult> Move([FromBody] TaskMoveRequest request)
    {
        var task = await _tasks.GetByIdAsync(request.TaskId);
        if (task is null || task.ProjectId != request.ProjectId)
        {
            return NotFound(new { message = "That task no longer exists. The board will refresh." });
        }

        // Policy-based, resource-based check: TaskMoveAuthorizationHandler decides using this task
        // (Owners and Admins can move any task; Members only tasks assigned to them)
        var permission = await _authorization.AuthorizeAsync(User, task, AppPolicies.CanMoveTask);
        if (!permission.Succeeded)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "You can only move tasks assigned to you." });
        }

        var previousStatus = task.Status;
        await _tasks.MoveAsync(task.Id, task.ProjectId, request.Status, request.OrderedIds);

        if (previousStatus != request.Status)
        {
            var statusName = request.Status.GetDisplayName();

            // Let the person who created the task know when it's finished
            if (request.Status == TaskItemStatus.Done)
            {
                await _notifications.NotifyUserAsync(task.CreatedByUserId,
                    $"{_currentUser.FullName} finished \"{task.Title}\".",
                    Url.Action(nameof(Board), new { id = task.ProjectId }));
            }

            await AfterBoardChangeAsync(task.ProjectId,
                $"{_currentUser.FullName} moved \"{task.Title}\" to {statusName}.");
        }
        else
        {
            await AfterBoardChangeAsync(task.ProjectId, string.Empty);
        }

        return Json(new { success = true });
    }

    // ---------------- Delete ----------------

    [HttpPost]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Delete(int id)
    {
        var task = await _tasks.GetByIdAsync(id);
        if (task is null || !await _tasks.DeleteAsync(id))   // soft delete (TaskItem is ISoftDelete)
        {
            return NotFound(new { message = "That task no longer exists." });
        }

        await AfterBoardChangeAsync(task.ProjectId, $"{_currentUser.FullName} deleted \"{task.Title}\".");
        return Json(new { success = true, message = "Task deleted." });
    }

    // ---------------- Helpers ----------------

    private async Task<bool> CanManageAsync() =>
        (await _authorization.AuthorizeAsync(User, AppPolicies.CanManageProjects)).Succeeded;

    private async Task FillAssigneeOptionsAsync(TaskFormViewModel model)
    {
        var members = await _cache.GetMembersAsync(_currentUser.OrganizationId);
        model.AssigneeOptions = members.Select(m => new SelectListItem(m.FullName, m.Id, m.Id == model.AssigneeId));
    }

    // The browser could send any user id, so check it's someone in this organization
    private async Task ValidateAssigneeAsync(TaskFormViewModel model)
    {
        if (string.IsNullOrEmpty(model.AssigneeId))
        {
            return;
        }

        var members = await _cache.GetMembersAsync(_currentUser.OrganizationId);
        if (members.All(m => m.Id != model.AssigneeId))
        {
            ModelState.AddModelError(nameof(model.AssigneeId), "Pick someone from your team.");
        }
    }

    private async Task AfterBoardChangeAsync(int projectId, string message)
    {
        _cache.RemoveStats(_currentUser.OrganizationId);   // dashboard numbers changed
        await _notifications.BoardChangedAsync(projectId, message);   // SignalR: refresh other viewers
    }
}
