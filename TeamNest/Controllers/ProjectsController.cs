using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamNest.Models;
using TeamNest.Models.Entities;
using TeamNest.Models.ViewModels;
using TeamNest.Repositories;
using TeamNest.Services;

namespace TeamNest.Controllers;

// Claim-based: only users with an OrganizationId claim (members of a workspace)
[Authorize(Policy = AppPolicies.HasWorkspace)]
public class ProjectsController : Controller
{
    private readonly IProjectRepository _projects;
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceCache _cache;
    private readonly IRecentProjectsService _recentProjects;

    public ProjectsController(
        IProjectRepository projects,
        ICurrentUserService currentUser,
        IWorkspaceCache cache,
        IRecentProjectsService recentProjects)
    {
        _projects = projects;
        _currentUser = currentUser;
        _cache = cache;
        _recentProjects = recentProjects;
    }

    // GET: /Projects
    public async Task<IActionResult> Index(string? term, ProjectStatus? status)
    {
        var model = new ProjectsIndexViewModel
        {
            Term = term,
            Status = status,
            Projects = await _projects.SearchAsync(term, status)
        };

        return View(model);
    }

    // GET: /Projects/Search?term=web&status=1   (AJAX: returns only the list as HTML)
    [HttpGet]
    public async Task<IActionResult> Search(string? term, ProjectStatus? status)
    {
        var projects = await _projects.SearchAsync(term, status);
        return PartialView("_ProjectList", projects);
    }

    // POST: /Projects/Create   (AJAX from the "New project" modal)
    [HttpPost]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Create(ProjectFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            // Send the form back with error messages so the modal can show them
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return PartialView("_ProjectForm", model);
        }

        var project = new Project
        {
            Name = model.Name.Trim(),
            Description = model.Description?.Trim(),
            Status = model.Status,
            StartDate = model.StartDate,
            DueDate = model.DueDate,
            CreatedByUserId = _currentUser.UserId,
            CreatedAt = DateTime.UtcNow
        };

        var id = await _projects.AddAsync(project);   // from the generic repository
        _cache.RemoveStats(_currentUser.OrganizationId);

        return Json(new { success = true, id, message = $"Project \"{project.Name}\" created." });
    }

    // GET: /Projects/Edit/5   (normal full-page form)
    [HttpGet]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Edit(int id)
    {
        var project = await _projects.GetByIdAsync(id);
        if (project is null)
        {
            return NotFound();
        }

        var model = new ProjectFormViewModel
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            Status = project.Status,
            StartDate = project.StartDate,
            DueDate = project.DueDate
        };

        return View(model);
    }

    // POST: /Projects/Edit/5
    [HttpPost]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Edit(int id, ProjectFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Id = id;
            return View(model);
        }

        // Load → change → save, so columns we don't edit (like CreatedByUserId) keep their values
        var project = await _projects.GetByIdAsync(id);
        if (project is null)
        {
            return NotFound();
        }

        project.Name = model.Name.Trim();
        project.Description = model.Description?.Trim();
        project.Status = model.Status;
        project.StartDate = model.StartDate;
        project.DueDate = model.DueDate;

        await _projects.UpdateAsync(project);
        _cache.RemoveStats(_currentUser.OrganizationId);
        _recentProjects.Remove(id);   // name may have changed; it's re-added when the board opens

        TempData["Toast"] = "Changes saved.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Projects/Delete/5   (AJAX)
    [HttpPost]
    [Authorize(Policy = AppPolicies.CanManageProjects)]
    public async Task<IActionResult> Delete(int id)
    {
        // Project implements ISoftDelete, so the generic DeleteAsync only hides it
        var deleted = await _projects.DeleteAsync(id);

        if (!deleted)
        {
            return NotFound(new { success = false, message = "That project no longer exists." });
        }

        _cache.RemoveStats(_currentUser.OrganizationId);
        _recentProjects.Remove(id);

        return Json(new { success = true, message = "Project deleted." });
    }
}
