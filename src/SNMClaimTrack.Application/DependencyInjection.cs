using Microsoft.Extensions.DependencyInjection;
using SNMClaimTrack.Application.DemoData;
using SNMClaimTrack.Application.Services;

namespace SNMClaimTrack.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ClientService>();
        services.AddScoped<PolicyService>();
        services.AddScoped<ClaimService>();
        services.AddScoped<TicketService>();
        services.AddScoped<ReportService>();
        services.AddScoped<DemoDataSeeder>();
        return services;
    }
}
