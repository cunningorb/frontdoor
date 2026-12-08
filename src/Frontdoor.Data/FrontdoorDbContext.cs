using Frontdoor.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Frontdoor.Data;

public sealed class FrontdoorDbContext(DbContextOptions<FrontdoorDbContext> options) : DbContext(options)
{
    public DbSet<Submission> Submissions => Set<Submission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FrontdoorDbContext).Assembly);

    /// <summary>The one place the provider is configured, used by the API, the tests and the EF tools.</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention(); // PendingSignOff becomes pending_sign_off, the PostgreSQL convention
}

/// <summary>
/// Lets `dotnet ef migrations add` build the context without starting the API. It never connects:
/// creating a migration only needs the model.
/// </summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<FrontdoorDbContext>
{
    public FrontdoorDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FrontdoorDbContext>();
        FrontdoorDbContext.Configure(options, "Host=localhost;Database=frontdoor_design_time");
        return new(options.Options);
    }
}
