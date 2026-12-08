using Frontdoor.Data;
using Frontdoor.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Frontdoor.Tests;

/// <summary>
/// One real PostgreSQL in Docker (Testcontainers), set up the way every environment is: the
/// roles script as administrator, then the migrations as frontdoor_migrator. Tests connect as
/// frontdoor_app, like the API. Real, because the in-memory provider has no xmin, no roles and
/// no SQL, so these tests would pass there without proving anything.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string TestPassword = "test-only";

    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder("postgres:17-alpine").WithDatabase("frontdoor").Build();

    public string AppConnectionString => As("frontdoor_app");

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using (var admin = new NpgsqlConnection(_postgres.GetConnectionString()))
        {
            await admin.OpenAsync();
            await Execute(admin, await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "db", "roles.sql")));
            await Execute(admin, $"ALTER ROLE frontdoor_migrator PASSWORD '{TestPassword}'; " +
                                 $"ALTER ROLE frontdoor_app PASSWORD '{TestPassword}';");
        }

        await using var migrator = new FrontdoorDbContext(Options(As("frontdoor_migrator")));
        await migrator.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    public FrontdoorDbContext NewContext() => new(Options(AppConnectionString));

    public async Task<Guid> SaveAsync(Submission submission)
    {
        await using var db = NewContext();
        db.Submissions.Add(submission);
        await db.SaveChangesAsync();
        return submission.Id;
    }

    private string As(string role) =>
        new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Username = role, Password = TestPassword }.ConnectionString;

    private static DbContextOptions<FrontdoorDbContext> Options(string connectionString)
    {
        var options = new DbContextOptionsBuilder<FrontdoorDbContext>();
        FrontdoorDbContext.Configure(options, connectionString);
        return options.Options;
    }

    private static async Task Execute(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition("Postgres")]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;
