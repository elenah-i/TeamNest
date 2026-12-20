using Dapper;
using TeamNest.Helpers;
using TeamNest.Models.Entities;
using TeamNest.Repositories;
using TeamNest.Tests.Fakes;
using TeamNest.Tests.Infrastructure;

namespace TeamNest.Tests.Repositories;

/// <summary>
/// CRUD tests for ProjectRepository (Create, Read, Update, Delete), which gets these methods
/// from the generic Repository&lt;T&gt;. Each test makes its own organization, so tests don't affect each other.
/// Pattern in every test: Arrange (set up data), Act (call the method), Assert (check the result).
/// </summary>
[Collection(DatabaseCollection.Name)]
public class ProjectRepositoryTests
{
    private readonly TestDatabaseFixture _database;
    private readonly FakeCurrentUserService _currentUser = new();

    public ProjectRepositoryTests(TestDatabaseFixture database)
    {
        _database = database;
    }

    // ---------------- Create ----------------

    [Fact]
    public async Task AddAsync_SavesProject_AndReturnsItsNewId()
    {
        // Arrange
        await LogInAsNewOrganizationAsync();
        var repository = CreateRepository();
        var project = NewProject("Website redesign");

        // Act
        var id = await repository.AddAsync(project);

        // Assert
        Assert.True(id > 0);
        Assert.Equal(id, project.Id);   // AddAsync also sets the Id on the object
        Assert.NotNull(await repository.GetByIdAsync(id));
    }

    [Fact]
    public async Task AddAsync_AlwaysUsesTheLoggedInUsersOrganization()
    {
        // Arrange: the object claims to belong to some other organization
        var organizationId = await LogInAsNewOrganizationAsync();
        var repository = CreateRepository();
        var project = NewProject("Mobile app");
        project.OrganizationId = 999_999;

        // Act
        var id = await repository.AddAsync(project);

        // Assert: the repository ignored it and used the tenant from the login
        var saved = await repository.GetByIdAsync(id);
        Assert.Equal(organizationId, saved!.OrganizationId);
    }

    // ---------------- Read ----------------

    [Fact]
    public async Task GetByIdAsync_ReturnsEverySavedValue()
    {
        // Arrange
        await LogInAsNewOrganizationAsync();
        var repository = CreateRepository();
        var project = NewProject("Brand guidelines");
        project.Description = "Logo, colors and fonts";
        project.Status = ProjectStatus.OnHold;
        project.StartDate = new DateTime(2026, 11, 1);
        project.DueDate = new DateTime(2026, 12, 20);
        var id = await repository.AddAsync(project);

        // Act
        var saved = await repository.GetByIdAsync(id);

        // Assert
        Assert.NotNull(saved);
        Assert.Equal("Brand guidelines", saved.Name);
        Assert.Equal("Logo, colors and fonts", saved.Description);
        Assert.Equal(ProjectStatus.OnHold, saved.Status);
        Assert.Equal(new DateTime(2026, 11, 1), saved.StartDate);
        Assert.Equal(new DateTime(2026, 12, 20), saved.DueDate);
        Assert.Equal("test-user", saved.CreatedByUserId);
        Assert.False(saved.IsDeleted);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNull_WhenTheProjectDoesNotExist()
    {
        await LogInAsNewOrganizationAsync();

        var result = await CreateRepository().GetByIdAsync(-1);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAllAsync_And_CountAsync_OnlyIncludeThisOrganizationsProjects()
    {
        // Arrange: organization B has one project, organization A has two
        await LogInAsNewOrganizationAsync();
        await CreateRepository().AddAsync(NewProject("Other company's project"));

        await LogInAsNewOrganizationAsync();
        var repository = CreateRepository();
        await repository.AddAsync(NewProject("First"));
        await repository.AddAsync(NewProject("Second"));

        // Act
        var projects = (await repository.GetAllAsync()).ToList();
        var count = await repository.CountAsync();

        // Assert
        Assert.Equal(2, projects.Count);
        Assert.Equal(2, count);
        Assert.DoesNotContain(projects, p => p.Name == "Other company's project");
    }

    [Fact]
    public async Task SearchAsync_FindsProjectsByNameAndStatus()
    {
        // Arrange
        await LogInAsNewOrganizationAsync();
        var repository = CreateRepository();
        await repository.AddAsync(NewProject("Website redesign", ProjectStatus.Active));
        await repository.AddAsync(NewProject("Website copy", ProjectStatus.Completed));
        await repository.AddAsync(NewProject("Hiring plan", ProjectStatus.Active));

        // Act
        var byName = await repository.SearchAsync("website", status: null);
        var byNameAndStatus = await repository.SearchAsync("website", ProjectStatus.Active);

        // Assert
        Assert.Equal(2, byName.Count());
        Assert.Equal("Website redesign", Assert.Single(byNameAndStatus).Name);
    }

    // ---------------- Update ----------------

    [Fact]
    public async Task UpdateAsync_SavesTheChangedValues()
    {
        // Arrange
        await LogInAsNewOrganizationAsync();
        var repository = CreateRepository();
        var id = await repository.AddAsync(NewProject("Old name"));

        var project = await repository.GetByIdAsync(id);
        project!.Name = "New name";
        project.Status = ProjectStatus.Completed;
        project.DueDate = new DateTime(2027, 1, 15);

        // Act
        var updated = await repository.UpdateAsync(project);

        // Assert
        Assert.True(updated);
        var saved = await repository.GetByIdAsync(id);
        Assert.Equal("New name", saved!.Name);
        Assert.Equal(ProjectStatus.Completed, saved.Status);
        Assert.Equal(new DateTime(2027, 1, 15), saved.DueDate);
    }

    // ---------------- Delete ----------------

    [Fact]
    public async Task DeleteAsync_SoftDeletes_SoTheRowIsHiddenButKept()
    {
        // Arrange
        await LogInAsNewOrganizationAsync();
        var repository = CreateRepository();
        var id = await repository.AddAsync(NewProject("To be deleted"));

        // Act
        var deleted = await repository.DeleteAsync(id);

        // Assert: the repository no longer returns it...
        Assert.True(deleted);
        Assert.Null(await repository.GetByIdAsync(id));
        Assert.Equal(0, await repository.CountAsync());

        // ...but the row is still in the table with IsDeleted = 1
        using var connection = _database.ConnectionFactory.CreateConnection();
        var isDeleted = await connection.ExecuteScalarAsync<bool>(
            "SELECT IsDeleted FROM Projects WHERE Id = @Id", new { Id = id });
        Assert.True(isDeleted);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsFalse_WhenTheProjectIsAlreadyDeleted()
    {
        await LogInAsNewOrganizationAsync();
        var repository = CreateRepository();
        var id = await repository.AddAsync(NewProject("Deleted twice"));
        await repository.DeleteAsync(id);

        var deletedAgain = await repository.DeleteAsync(id);

        Assert.False(deletedAgain);
    }

    // ---------------- Multi-tenancy ----------------

    [Fact]
    public async Task AnotherOrganization_CannotReadUpdateOrDeleteTheProject()
    {
        // Arrange: organization A creates a project
        var organizationA = await LogInAsNewOrganizationAsync();
        var id = await CreateRepository().AddAsync(NewProject("Company A secret"));

        // Act: log in as organization B and try everything
        await LogInAsNewOrganizationAsync();
        var repositoryForB = CreateRepository();
        var readByB = await repositoryForB.GetByIdAsync(id);
        var updatedByB = await repositoryForB.UpdateAsync(new Project { Id = id, Name = "Hacked", CreatedByUserId = "b" });
        var deletedByB = await repositoryForB.DeleteAsync(id);

        // Assert: B saw nothing and changed nothing
        Assert.Null(readByB);
        Assert.False(updatedByB);
        Assert.False(deletedByB);

        _currentUser.OrganizationId = organizationA;
        var stillThere = await CreateRepository().GetByIdAsync(id);
        Assert.Equal("Company A secret", stillThere!.Name);
    }

    // ---------------- Helpers ----------------

    private ProjectRepository CreateRepository() => new(_database.ConnectionFactory, _currentUser);

    /// <summary>Creates a new organization and makes the fake user a member of it.</summary>
    private async Task<int> LogInAsNewOrganizationAsync()
    {
        var organizations = new OrganizationRepository(_database.ConnectionFactory, _currentUser);
        var organizationId = await organizations.CreateAsync($"Test org {Guid.NewGuid():N}", InviteCodeGenerator.Create());
        _currentUser.OrganizationId = organizationId;
        return organizationId;
    }

    private static Project NewProject(string name, ProjectStatus status = ProjectStatus.Planning) => new()
    {
        Name = name,
        Status = status,
        CreatedByUserId = "test-user",
        CreatedAt = DateTime.UtcNow
    };
}
