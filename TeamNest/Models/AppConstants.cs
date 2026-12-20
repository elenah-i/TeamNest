namespace TeamNest.Models;

/// <summary>Role names used with Identity. Keep them in one place to avoid typos.</summary>
public static class AppRoles
{
    // Roles inside one organization (workspace)
    public const string Owner = "Owner";
    public const string Admin = "Admin";
    public const string Member = "Member";

    // Platform-wide role: runs the Admin portal, belongs to no organization
    public const string SuperAdmin = "SuperAdmin";

    public static readonly string[] WorkspaceRoles = { Owner, Admin, Member };

    /// <summary>Every role, created at startup by DbSeeder.</summary>
    public static readonly string[] All = { Owner, Admin, Member, SuperAdmin };
}

/// <summary>Authorization policy names registered in Program.cs.</summary>
public static class AppPolicies
{
    // Role-based policies
    public const string CanManageProjects = "CanManageProjects";   // Owner or Admin
    public const string OwnerOnly = "OwnerOnly";

    // Claim-based policies
    public const string HasWorkspace = "HasWorkspace";             // has an OrganizationId claim
    public const string CanInviteMembers = "CanInviteMembers";     // Owner role OR the invite permission claim

    // Custom requirement + handler (resource-based: depends on the task being moved)
    public const string CanMoveTask = "CanMoveTask";
}

/// <summary>Custom claim types in the login cookie.</summary>
public static class AppClaimTypes
{
    // Added by AppClaimsPrincipalFactory from AspNetUsers columns
    public const string OrganizationId = "teamnest:organization_id";
    public const string FullName = "teamnest:full_name";

    // Stored per user in the AspNetUserClaims table; Identity loads them into the cookie
    public const string Permission = "teamnest:permission";
}

/// <summary>Values for the Permission claim that an Owner can grant to a member.</summary>
public static class AppPermissions
{
    public const string InviteMembers = "invite_members";
}
