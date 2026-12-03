using TeamNest.Models.Dtos;
using TeamNest.Models.Entities;
using TeamNest.Repositories.Generic;

namespace TeamNest.Repositories;

public interface IOrganizationRepository : IRepository<Organization>
{
    Task<int> CreateAsync(string name, string inviteCode);
    Task<Organization?> GetByInviteCodeAsync(string inviteCode);
    Task<bool> InviteCodeExistsAsync(string inviteCode);
    Task<string> GenerateUniqueInviteCodeAsync();
    Task UpdateInviteCodeAsync(int organizationId, string inviteCode);

    Task<IEnumerable<TeamMemberDto>> GetMembersAsync(int organizationId);
    Task<WorkspaceStats> GetStatsAsync(int organizationId);
}
