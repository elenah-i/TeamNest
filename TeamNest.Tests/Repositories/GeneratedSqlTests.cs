using TeamNest.Models.Entities;
using TeamNest.Repositories.Generic;

namespace TeamNest.Tests.Repositories;

/// <summary>
/// Pure unit tests (no database): check the SQL that the generic Repository&lt;T&gt; builds with reflection.
/// These make sure the tenant filter and soft delete can never be forgotten.
/// </summary>
public class GeneratedSqlTests
{
    [Fact]
    public void ProjectQueries_FilterByOrganization_AndHideDeletedRows()
    {
        var sql = Repository<Project>.SelectByIdSql;

        Assert.Contains("FROM [Projects]", sql);
        Assert.Contains("[OrganizationId] = @TenantId", sql);
        Assert.Contains("[IsDeleted] = 0", sql);
    }

    [Fact]
    public void ProjectDelete_IsASoftDelete()
    {
        Assert.StartsWith("UPDATE [Projects] SET [IsDeleted] = 1", Repository<Project>.DeleteSql);
    }

    [Fact]
    public void ProjectUpdate_NeverChangesTheOrganization()
    {
        var sql = Repository<Project>.UpdateSql;

        Assert.DoesNotContain("[OrganizationId] = @OrganizationId", sql);   // not in the SET list
        Assert.Contains("WHERE [Id] = @Id AND [OrganizationId] = @TenantId", sql);
    }

    [Fact]
    public void Insert_LetsTheDatabaseCreateTheId()
    {
        var sql = Repository<Project>.InsertSql;

        Assert.DoesNotContain("@Id", sql);
        Assert.Contains("OUTPUT INSERTED.[Id]", sql);
    }

    [Fact]
    public void Organizations_AreNotTenantFiltered_AndAreReallyDeleted()
    {
        // Organization is the tenant itself, so it has no OrganizationId and no IsDeleted column
        Assert.DoesNotContain("@TenantId", Repository<Organization>.SelectByIdSql);
        Assert.StartsWith("DELETE FROM [Organizations]", Repository<Organization>.DeleteSql);
    }

    [Fact]
    public void TableName_ComesFromTheTableAttribute()
    {
        // TaskItem is stored in the "Tasks" table because of [Table("Tasks")]
        Assert.Contains("FROM [Tasks]", Repository<TaskItem>.SelectAllSql);
    }
}
