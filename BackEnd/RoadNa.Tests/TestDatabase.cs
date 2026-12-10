using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;

namespace RoadNa.Tests;

/// <summary>
/// The test database (RoadNa_Tests on SQL Server). It is created and migrated once, before the first test.
/// Set TEST_DB_CONNECTION to point somewhere else, for example a SQL Server running in Docker on a build server.
/// </summary>
public sealed class TestDatabase : IAsyncLifetime
{
    public static string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")
        ?? "Server=localhost;Database=RoadNa_Tests;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

    public static DbContextOptions<ApplicationDbContext> Options(SqlConnection connection) =>
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connection, sql => sql.UseNetTopologySuite())
            .Options;

    public async Task InitializeAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await using var db = new ApplicationDbContext(Options(connection));
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

/// <summary>All test classes share one TestDatabase and run one after another (they share one SQL Server).</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DatabaseCollection : ICollectionFixture<TestDatabase>
{
    public const string Name = "database";
}
