using TeamNest.Models;
using TeamNest.Services;

namespace TeamNest.Tests.Fakes;

/// <summary>
/// Stands in for the logged-in user. Repositories read the tenant (OrganizationId) from
/// ICurrentUserService, so a test can "log in" as any organization by setting this property.
/// </summary>
public class FakeCurrentUserService : ICurrentUserService
{
    public string UserId { get; set; } = "test-user";
    public string FullName { get; set; } = "Test User";
    public int OrganizationId { get; set; }
    public string Role { get; set; } = AppRoles.Owner;

    public bool IsInRole(string role) => role == Role;
}
