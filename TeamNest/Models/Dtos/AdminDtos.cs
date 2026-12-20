namespace TeamNest.Models.Dtos;

/// <summary>Numbers for the Admin portal overview (whole platform, every organization).</summary>
public class PlatformStats
{
    public int Organizations { get; set; }
    public int SuspendedOrganizations { get; set; }
    public int Users { get; set; }
    public int NewUsersLast7Days { get; set; }
    public int Projects { get; set; }
    public int Tasks { get; set; }
    public int TasksDone { get; set; }
}

/// <summary>One organization row in the Admin portal.</summary>
public class AdminOrganizationRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string InviteCode { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsSuspended { get; set; }
    public string? OwnerName { get; set; }
    public string? OwnerEmail { get; set; }
    public int MemberCount { get; set; }
    public int ProjectCount { get; set; }
    public int TaskCount { get; set; }
}

/// <summary>One user row in the Admin portal.</summary>
public class AdminUserRow
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Role { get; set; }
    public int? OrganizationId { get; set; }
    public string? OrganizationName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }

    public bool IsLocked => LockoutEnd.HasValue && LockoutEnd.Value > DateTimeOffset.UtcNow;
    public bool IsSuperAdmin => Role == AppRoles.SuperAdmin;
}
