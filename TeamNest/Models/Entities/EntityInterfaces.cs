namespace TeamNest.Models.Entities;

/// <summary>Every table row with an integer primary key called Id.</summary>
public interface IEntity
{
    int Id { get; set; }
}

/// <summary>
/// Rows that belong to one organization (tenant).
/// The generic repository adds "WHERE OrganizationId = @TenantId" to every query for these.
/// </summary>
public interface ITenantEntity : IEntity
{
    int OrganizationId { get; set; }
}

/// <summary>Rows that are hidden instead of deleted. The generic repository filters out IsDeleted = 1.</summary>
public interface ISoftDelete
{
    bool IsDeleted { get; set; }
}
