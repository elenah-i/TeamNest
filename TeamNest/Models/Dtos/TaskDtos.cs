using TeamNest.Models.Entities;

namespace TeamNest.Models.Dtos;

/// <summary>One card on the board.</summary>
public class TaskCardDto
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public TaskItemStatus Status { get; set; }
    public TaskPriority Priority { get; set; }
    public string? AssigneeId { get; set; }
    public string? AssigneeName { get; set; }
    public DateTime? DueDate { get; set; }
    public int Position { get; set; }

    public bool IsOverdue =>
        DueDate.HasValue && DueDate.Value.Date < DateTime.Today && Status != TaskItemStatus.Done;

    public string AssigneeInitials =>
        string.Concat((AssigneeName ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(part => char.ToUpperInvariant(part[0])));
}

/// <summary>One row in the "My tasks" widget on the dashboard.</summary>
public class MyTaskDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public TaskItemStatus Status { get; set; }
    public TaskPriority Priority { get; set; }
    public DateTime? DueDate { get; set; }

    public bool IsOverdue => DueDate.HasValue && DueDate.Value.Date < DateTime.Today;
}

/// <summary>Sent by the board's JavaScript when a card is dropped.</summary>
public class TaskMoveRequest
{
    public int TaskId { get; set; }
    public int ProjectId { get; set; }
    public TaskItemStatus Status { get; set; }

    // Every card id in the target column, top to bottom, after the drop
    public List<int> OrderedIds { get; set; } = new();
}
