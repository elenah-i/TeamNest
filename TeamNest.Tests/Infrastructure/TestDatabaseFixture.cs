using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TeamNest.Data;

namespace TeamNest.Tests.Infrastructure;

/// <summary>
/// Creates a fresh, separate test database once per test run (never the real TeamNestDb).
/// EF Core builds the same tables as the app (EnsureCreated uses ApplicationDbContext),
/// then the tests use the real Dapper repositories against it.
///
/// Default server: .\SQLEXPRESS. To use another one, set the environment variable
/// TEAMNEST_TEST_CONNECTION to a full connection string whose database name contains "Test".
/// </summary>
public sealed class TestDatabaseFixture
{
    public const string ConnectionStringVariable = "TEAMNEST_TEST_CONNECTION";

    private const string DefaultConnectionString =
        @"Server=.\SQLEXPRESS;Database=TeamNestTestDb;Trusted_Connection=True;TrustServerCertificate=True";

    public string ConnectionString { get; }
    public ISqlConnectionFactory ConnectionFactory { get; }

    public TestDatabaseFixture()
    {
        ConnectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable) ?? DefaultConnectionString;

        // Safety: this fixture DELETES the database it points at, so refuse anything that isn't clearly a test database
        var databaseName = new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;
        if (!databaseName.Contains("Test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Refusing to run tests against database '{databaseName}'. Its name must contain 'Test'.");
        }

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

        try
        {
            using var context = new ApplicationDbContext(options);
            context.Database.EnsureDeleted();   // start from an empty database every run
            context.Database.EnsureCreated();   // create all tables from the model
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Could not create the test database '{databaseName}'. Check that SQL Server Express is running " +
                $"(or set {ConnectionStringVariable}). Error: {ex.Message}", ex);
        }

        ConnectionFactory = new SqlConnectionFactory(ConnectionString);
    }
}

/// <summary>
/// Every test class marked [Collection("Database")] shares ONE TestDatabaseFixture,
/// so the database is created once, and those classes run one after another.
/// </summary>
[CollectionDefinition(Name)]
public class DatabaseCollection : ICollectionFixture<TestDatabaseFixture>
{
    public const string Name = "Database";
}
