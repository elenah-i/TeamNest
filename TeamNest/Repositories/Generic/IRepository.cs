using TeamNest.Models.Entities;

namespace TeamNest.Repositories.Generic;

/// <summary>
/// Generic repository: the basic operations every table needs, written once for any entity type T.
/// Specific repositories (projects, tasks...) inherit these and add their own queries.
/// </summary>
public interface IRepository<T> where T : class, IEntity
{
    Task<T?> GetByIdAsync(int id);
    Task<IEnumerable<T>> GetAllAsync();
    Task<int> CountAsync();

    /// <summary>Inserts the row and returns its new Id (also set on the object).</summary>
    Task<int> AddAsync(T entity);

    /// <summary>Saves every column except Id and OrganizationId. Load the row first, change it, then call this.</summary>
    Task<bool> UpdateAsync(T entity);

    /// <summary>Soft-deletes when T implements ISoftDelete, otherwise deletes the row.</summary>
    Task<bool> DeleteAsync(int id);
}
