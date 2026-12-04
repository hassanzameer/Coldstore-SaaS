using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ColdStore.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` to build migrations without starting the API.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("COLDSTORE_DESIGN_CS")
                 ?? "Host=localhost;Database=coldstore_design;Username=postgres;Password=postgres";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(cs, o => o.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .Options;
        var tenant = new TenantContext();
        tenant.SetSystem();
        return new AppDbContext(options, tenant, TimeProvider.System);
    }
}
