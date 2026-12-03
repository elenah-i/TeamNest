using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace TeamNest.Models.Entities;

/// <summary>
/// A message for one user, like "Ayesha assigned you 'Build login page'".
/// Saved in the database so the bell still shows it after a refresh,
/// and pushed live with SignalR if the user is online.
/// </summary>
[Table("Notifications")]
[Index(nameof(UserId), nameof(IsRead))]
public class Notification : ITenantEntity
{
    public int Id { get; set; }

    public int OrganizationId { get; set; }

    // Who receives it (AspNetUsers.Id)
    [Required, MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    [Required, MaxLength(300)]
    public string Message { get; set; } = string.Empty;

    // Page to open when clicked
    [MaxLength(300)]
    public string? Link { get; set; }

    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
