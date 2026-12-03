using Microsoft.Extensions.Caching.Memory;
using TeamNest.Models.Dtos;
using TeamNest.Models.Entities;
using TeamNest.Repositories;

namespace TeamNest.Services;

/// <summary>
/// In-memory cache for data that is read on almost every page but rarely changes.
/// Pattern used: "cache-aside" — look in the cache first; if it's missing, load from the
/// database and keep it for a while. When the data changes, remove it so the next read is fresh.
/// </summary>
public interface IWorkspaceCache
{
    Task<Organization?> GetOrganizationAsync(int organizationId);
    Task<IReadOnlyList<TeamMemberDto>> GetMembersAsync(int organizationId);
    Task<WorkspaceStats> GetStatsAsync(int organizationId);

    void RemoveOrganization(int organizationId);
    void RemoveMembers(int organizationId);
    void RemoveStats(int organizationId);
}

public class WorkspaceCache : IWorkspaceCache
{
    private readonly IMemoryCache _cache;
    private readonly IOrganizationRepository _organizations;

    public WorkspaceCache(IMemoryCache cache, IOrganizationRepository organizations)
    {
        _cache = cache;
        _organizations = organizations;
    }

    // One key per organization, so companies never see each other's cached data
    private static string OrganizationKey(int id) => $"org:{id}";
    private static string MembersKey(int id) => $"org:{id}:members";
    private static string StatsKey(int id) => $"org:{id}:stats";

    public Task<Organization?> GetOrganizationAsync(int organizationId) =>
        _cache.GetOrCreateAsync(OrganizationKey(organizationId), entry =>
        {
            // The sidebar shows the organization name on every page: one query every 10 minutes instead of every request
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return _organizations.GetByIdAsync(organizationId);
        });

    public async Task<IReadOnlyList<TeamMemberDto>> GetMembersAsync(int organizationId) =>
        await _cache.GetOrCreateAsync(MembersKey(organizationId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return (IReadOnlyList<TeamMemberDto>)(await _organizations.GetMembersAsync(organizationId)).ToList();
        }) ?? Array.Empty<TeamMemberDto>();

    public async Task<WorkspaceStats> GetStatsAsync(int organizationId) =>
        await _cache.GetOrCreateAsync(StatsKey(organizationId), entry =>
        {
            // Short expiry as a safety net; we also remove it whenever projects or tasks change
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            return _organizations.GetStatsAsync(organizationId);
        }) ?? new WorkspaceStats();

    public void RemoveOrganization(int organizationId) => _cache.Remove(OrganizationKey(organizationId));
    public void RemoveMembers(int organizationId) => _cache.Remove(MembersKey(organizationId));
    public void RemoveStats(int organizationId) => _cache.Remove(StatsKey(organizationId));
}
