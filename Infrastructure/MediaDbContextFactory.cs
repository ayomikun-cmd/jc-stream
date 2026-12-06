using CovenantMedia.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CovenantMedia.Infrastructure;

/// <summary>
/// Used only by `dotnet ef` when generating or applying migrations. The web host builds its own context, but
/// asking that host to start would run the start-up migration path (and need a reachable database) just to
/// read the model, so the design-time tool gets a context that never connects.
/// </summary>
public sealed class MediaDbContextFactory : IDesignTimeDbContextFactory<MediaDbContext>
{
    public MediaDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();
        var options = new DbContextOptionsBuilder<MediaDbContext>()
            .UseNpgsql(DatabaseConnection.ResolveForMigrations(configuration))
            .Options;
        return new MediaDbContext(options);
    }
}
