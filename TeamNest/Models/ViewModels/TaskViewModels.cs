using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using TeamNest.Models.Dtos;
using TeamNest.Models.Entities;

namespace TeamNest.Models.ViewModels;

/// <summary>The "New task" and "Edit task" form in the board's modal.</summary>
public class TaskFormViewModel
{
    public int? Id { get; set; }

    public int ProjectId { get; set; }

    [Required(ErrorMessage = "Give the task a title.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Use 2 to 150 characters.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "Use 2000 characters or fewer.")]
    public string? Description { get; set; }

    public TaskItemStatus Status { get; set; } = TaskItemStatus.ToDo;

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    [Display(Name = "Assigned to")]
    public string? AssigneeId { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Due date")]
    public DateTime? DueDate { get; set; }

    // Dropdown options: filled by the controller, not posted back by the form
    [ValidateNever]
    public IEnumerable<SelectListItem> AssigneeOptions { get; set; } = Enumerable.Empty<SelectListItem>();

    public bool IsNew => Id is null;
}

public class BoardColumn
{
    public TaskItemStatus Status { get; set; }
    public string Title { get; set; } = string.Empty;
    public List<TaskCardDto> Tasks { get; set; } = new();
}

public class BoardViewModel
{
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public ProjectStatus ProjectStatus { get; set; }
    public string? ProjectDescription { get; set; }

    public List<BoardColumn> Columns { get; set; } = new();

    public bool MineOnly { get; set; }
    public bool CanManage { get; set; }
    public string CurrentUserId { get; set; } = string.Empty;

    public int TotalTasks { get; set; }
    public int DoneTasks { get; set; }
    public int ProgressPercent => TotalTasks == 0 ? 0 : (int)Math.Round(DoneTasks * 100.0 / TotalTasks);

    /// <summary>Owners and Admins can move any card; Members only cards assigned to them.</summary>
    public bool CanMove(TaskCardDto task) => CanManage || task.AssigneeId == CurrentUserId;
}
