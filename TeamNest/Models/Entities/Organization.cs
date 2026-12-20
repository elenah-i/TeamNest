using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace TeamNest.Models.Entities;

/// <summary>A company or team using TeamNest. Each organization is one "tenant".</summary>
[Table("Organizations")]
[Index(nameof(InviteCode), IsUnique = true)]
public class Organization : IEntity
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    // Teammates type this code on the sign-up page to join
    [Required, MaxLength(12)]
    public string InviteCode { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Set by a platform admin in the Admin portal. Suspended workspaces can't be used or joined.
    // (Stored as "IsSuspended", not "IsActive", so existing rows default to false = active.)
    public bool IsSuspended { get; set; }

    public ICollection<Project> Projects { get; set; } = new List<Project>();
}
