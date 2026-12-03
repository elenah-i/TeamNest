using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Reflection;
using Dapper;
using TeamNest.Data;
using TeamNest.Models.Entities;
using TeamNest.Services;

namespace TeamNest.Repositories.Generic;

/// <summary>
/// Generic Dapper repository. It reads the entity class with reflection to build the SQL:
///   - table name from the [Table("...")] attribute
///   - columns from the simple public properties (int, string, DateTime, enum, bool...)
/// Multi-tenancy and soft delete are handled here once, so no repository can forget them:
///   - ITenantEntity → every query gets "AND OrganizationId = @TenantId"
///   - ISoftDelete   → every query gets "AND IsDeleted = 0"
/// </summary>
public class Repository<T> : IRepository<T> where T : class, IEntity
{
    protected readonly ISqlConnectionFactory Db;
    private readonly ICurrentUserService _currentUser;

    public Repository(ISqlConnectionFactory db, ICurrentUserService currentUser)
    {
        Db = db;
        _currentUser = currentUser;
    }

    // ---------- Worked out once per entity type (static fields are separate for each T) ----------

    protected static readonly string TableName =
        typeof(T).GetCustomAttribute<TableAttribute>()?.Name ?? typeof(T).Name + "s";

    private static readonly PropertyInfo[] Columns = typeof(T)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanRead && p.CanWrite
                    && IsSimpleType(p.PropertyType)
                    && p.GetCustomAttribute<NotMappedAttribute>() is null)
        .ToArray();

    protected static readonly bool IsTenantEntity = typeof(ITenantEntity).IsAssignableFrom(typeof(T));
    protected static readonly bool IsSoftDelete = typeof(ISoftDelete).IsAssignableFrom(typeof(T));

    private static readonly string SelectList = string.Join(", ", Columns.Select(c => $"[{c.Name}]"));

    // Extra WHERE conditions added to every query
    protected static readonly string StandardFilter =
        (IsTenantEntity ? " AND [OrganizationId] = @TenantId" : string.Empty) +
        (IsSoftDelete ? " AND [IsDeleted] = 0" : string.Empty);

    private static readonly string[] InsertColumns =
        Columns.Where(c => c.Name != nameof(IEntity.Id)).Select(c => c.Name).ToArray();

    private static readonly string[] UpdateColumns =
        Columns.Where(c => c.Name != nameof(IEntity.Id) && c.Name != nameof(ITenantEntity.OrganizationId))
               .Select(c => c.Name).ToArray();

    internal static readonly string SelectByIdSql =
        $"SELECT {SelectList} FROM [{TableName}] WHERE [Id] = @Id{StandardFilter};";

    internal static readonly string SelectAllSql =
        $"SELECT {SelectList} FROM [{TableName}] WHERE 1 = 1{StandardFilter} ORDER BY [Id] DESC;";

    internal static readonly string CountSql =
        $"SELECT COUNT(*) FROM [{TableName}] WHERE 1 = 1{StandardFilter};";

    internal static readonly string InsertSql =
        $"INSERT INTO [{TableName}] ({string.Join(", ", InsertColumns.Select(c => $"[{c}]"))}) " +
        $"OUTPUT INSERTED.[Id] VALUES ({string.Join(", ", InsertColumns.Select(c => "@" + c))});";

    internal static readonly string UpdateSql =
        $"UPDATE [{TableName}] SET {string.Join(", ", UpdateColumns.Select(c => $"[{c}] = @{c}"))} " +
        $"WHERE [Id] = @Id{StandardFilter};";

    internal static readonly string DeleteSql = IsSoftDelete
        ? $"UPDATE [{TableName}] SET [IsDeleted] = 1 WHERE [Id] = @Id{StandardFilter};"
        : $"DELETE FROM [{TableName}] WHERE [Id] = @Id{StandardFilter};";

    // ---------- Helpers for this class and the specific repositories ----------

    /// <summary>The signed-in user's organization. Only read for tenant entities.</summary>
    protected int TenantId => _currentUser.OrganizationId;

    /// <summary>Builds query parameters and adds @TenantId automatically for tenant entities.</summary>
    protected DynamicParameters CreateParameters(object? values = null)
    {
        var parameters = new DynamicParameters(values);
        if (IsTenantEntity)
        {
            parameters.Add("TenantId", TenantId);
        }
        return parameters;
    }

    // ---------- IRepository<T> ----------

    public virtual async Task<T?> GetByIdAsync(int id)
    {
        using var connection = Db.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<T>(SelectByIdSql, CreateParameters(new { Id = id }));
    }

    public virtual async Task<IEnumerable<T>> GetAllAsync()
    {
        using var connection = Db.CreateConnection();
        return await connection.QueryAsync<T>(SelectAllSql, CreateParameters());
    }

    public virtual async Task<int> CountAsync()
    {
        using var connection = Db.CreateConnection();
        return await connection.ExecuteScalarAsync<int>(CountSql, CreateParameters());
    }

    public virtual async Task<int> AddAsync(T entity)
    {
        // The tenant always comes from the login cookie, never from the browser
        if (entity is ITenantEntity tenantEntity)
        {
            tenantEntity.OrganizationId = TenantId;
        }

        using var connection = Db.CreateConnection();
        var id = await connection.ExecuteScalarAsync<int>(InsertSql, ColumnParameters(entity, InsertColumns));
        entity.Id = id;
        return id;
    }

    public virtual async Task<bool> UpdateAsync(T entity)
    {
        var parameters = ColumnParameters(entity, UpdateColumns);
        parameters.Add("Id", entity.Id);
        if (IsTenantEntity)
        {
            parameters.Add("TenantId", TenantId);
        }

        using var connection = Db.CreateConnection();
        return await connection.ExecuteAsync(UpdateSql, parameters) > 0;
    }

    public virtual async Task<bool> DeleteAsync(int id)
    {
        using var connection = Db.CreateConnection();
        return await connection.ExecuteAsync(DeleteSql, CreateParameters(new { Id = id })) > 0;
    }

    // ---------- Reflection helpers ----------

    private static DynamicParameters ColumnParameters(T entity, IEnumerable<string> columnNames)
    {
        var parameters = new DynamicParameters();
        foreach (var name in columnNames)
        {
            var property = Columns.First(c => c.Name == name);
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var value = property.GetValue(entity);

            // Enums are stored as int columns
            if (type.IsEnum && value is not null)
            {
                value = Convert.ToInt32(value);
            }

            parameters.Add(name, value, ToDbType(type));
        }
        return parameters;
    }

    private static bool IsSimpleType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum
            || type == typeof(string) || type == typeof(decimal)
            || type == typeof(DateTime) || type == typeof(DateTimeOffset)
            || type == typeof(Guid);
    }

    // Telling SQL Server the type matters for NULL values (e.g. a NULL DueDate)
    private static DbType ToDbType(Type type) =>
        type.IsEnum ? DbType.Int32
        : type == typeof(string) ? DbType.String
        : type == typeof(int) ? DbType.Int32
        : type == typeof(long) ? DbType.Int64
        : type == typeof(bool) ? DbType.Boolean
        : type == typeof(decimal) ? DbType.Decimal
        : type == typeof(double) ? DbType.Double
        : type == typeof(DateTime) ? DbType.DateTime2
        : type == typeof(DateTimeOffset) ? DbType.DateTimeOffset
        : type == typeof(Guid) ? DbType.Guid
        : DbType.Object;
}
