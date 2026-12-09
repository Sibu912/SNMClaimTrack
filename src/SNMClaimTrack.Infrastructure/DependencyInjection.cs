using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Application.DemoData;
using SNMClaimTrack.Infrastructure.Persistence;
using SNMClaimTrack.Infrastructure.Repositories;

namespace SNMClaimTrack.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing from appsettings.json.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(maxRetryCount: 3)));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<IPolicyRepository, PolicyRepository>();
        services.AddScoped<IClaimRepository, ClaimRepository>();
        services.AddScoped<ISupportTicketRepository, SupportTicketRepository>();
        services.AddScoped<IReportQueries, ReportQueries>();

        return services;
    }

    /// <summary>
    /// Creates or upgrades the database on startup, then adds demo data if "SeedDemoData" is true.
    /// If you have added EF migrations it applies them; otherwise it creates the schema directly.
    /// </summary>
    public static async Task InitialiseDatabaseAsync(this IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitialiser");

        if (db.Database.GetMigrations().Any())
        {
            logger.LogInformation("Applying EF Core migrations");
            await db.Database.MigrateAsync();
        }
        else
        {
            logger.LogInformation("No migrations found: creating schema with EnsureCreated");
            await db.Database.EnsureCreatedAsync();
        }

        if (configuration.GetValue("SeedDemoData", defaultValue: false))
            await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
    }
}
