using ColdStore.Infrastructure.Identity;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Persistence.Repositories;
using ColdStore.Infrastructure.Seeding;
using ColdStore.Infrastructure.Services;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ColdStore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Default")
                 ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<TenantRlsConnectionInterceptor>();
        services.AddScoped<TenantRlsCommandInterceptor>();

        services.AddDbContext<AppDbContext>((sp, o) => o
            .UseNpgsql(cs, npg => npg.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<TenantRlsConnectionInterceptor>(), sp.GetRequiredService<TenantRlsCommandInterceptor>()));

        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireNonAlphanumeric = false;
                o.User.RequireUniqueEmail = false; // enforced globally (across tenants) by a unique index + service checks
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        services.AddScoped<IPlanLimitService, PlanLimitService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IFacilityService, FacilityService>();
        services.AddScoped<ICommodityService, CommodityService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IDocumentNumberer, DocumentNumberer>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<ISeasonService, SeasonService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IInwardPassService, InwardPassService>();
        services.AddScoped<IBillingService, BillingService>();
        services.AddScoped<IAccountsService, AccountsService>();
        services.AddScoped<ICollectionService, CollectionService>();
        services.AddScoped<IReminderService, ReminderService>();
        services.AddScoped<IDuesService, LedgerDuesService>();
        services.AddScoped<IGateRentService, GateRentService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IOutwardPassService, OutwardPassService>();
        services.AddScoped<IReservationService, ReservationService>();
        services.AddMemoryCache();
        services.AddScoped<ITenantAccessGate, TenantAccessGate>();
        services.AddScoped<IUserAccessGate, UserAccessGate>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IStockOperationsService, StockOperationsService>();
        services.AddScoped<IPlatformAdminAccountService, PlatformAdminAccountService>();
        services.AddScoped<IPlatformAdminService, PlatformAdminService>();
        services.AddScoped<DataSeeder>();
        return services;
    }
}
