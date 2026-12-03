using TeamNest.Models.Dtos;
using TeamNest.Models.Entities;
using TeamNest.Repositories.Generic;

namespace TeamNest.Repositories;

/// <summary>
/// Project-specific queries. GetById, Add, Update, Delete and Count come from the generic Repository&lt;Project&gt;.
/// </summary>
public interface IProjectRepository : IRepository<Project>
{
    Task<IEnumerable<ProjectListItem>> SearchAsync(string? term, ProjectStatus? status);
    Task<IEnumerable<ProjectListItem>> GetRecentAsync(int count);

    /// <summary>Used by the SignalR hub, where there's no normal HTTP request to read the tenant from.</summary>
    Task<bool> ExistsInOrganizationAsync(int projectId, int organizationId);
}
