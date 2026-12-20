using TeamNest.Models.Dtos;

namespace TeamNest.Areas.Admin.Models;

public class AdminDashboardViewModel
{
    public PlatformStats Stats { get; set; } = new();
    public IEnumerable<AdminOrganizationRow> RecentOrganizations { get; set; } = Enumerable.Empty<AdminOrganizationRow>();

    public int CompletionPercent => Stats.Tasks == 0 ? 0 : (int)Math.Round(Stats.TasksDone * 100.0 / Stats.Tasks);
}

public class AdminOrganizationsViewModel
{
    public string? Term { get; set; }
    public IEnumerable<AdminOrganizationRow> Organizations { get; set; } = Enumerable.Empty<AdminOrganizationRow>();
}

public class AdminOrganizationDetailsViewModel
{
    public AdminOrganizationRow Organization { get; set; } = new();
    public IEnumerable<TeamMemberDto> Members { get; set; } = Enumerable.Empty<TeamMemberDto>();
}

public class AdminUsersViewModel
{
    public string? Term { get; set; }
    public IEnumerable<AdminUserRow> Users { get; set; } = Enumerable.Empty<AdminUserRow>();
    public string CurrentUserId { get; set; } = string.Empty;
}
