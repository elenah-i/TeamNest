using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace TeamNest.Models.Entities;

/// <summary>
/// A task on a project's board. Named TaskItem (not Task) so it doesn't clash with System.Threading.Tasks.Task.
/// </summary>
[Table("Tasks")]
[Index(nameof(ProjectId), nameof(Status), nameof(Position))]
public class TaskItem : ITenantEntity, ISoftDelete
{
    public int Id { get; set; }

    // Plain tenant column (no navigation), so SQL Server doesn't get two cascade paths from Organizations
    public int OrganizationId { get; set; }

    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    [Required, MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    public TaskItemStatus Status { get; set; } = TaskItemStatus.ToDo;

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    // The team member doing the task (an AspNetUsers.Id), or null if unassigned
    [MaxLength(450)]
    public string? AssigneeId { get; set; }

    public DateTime? DueDate { get; set; }

    // Order of the card inside its board column (0 = top)
    public int Position { get; set; }

    [Required, MaxLength(450)]
    public string CreatedByUserId { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }
}

public enum TaskItemStatus
{
    [Display(Name = "To do")]
    ToDo = 0,

    [Display(Name = "In progress")]
    InProgress = 1,

    Review = 2,

    Done = 3
}

public enum TaskPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}
