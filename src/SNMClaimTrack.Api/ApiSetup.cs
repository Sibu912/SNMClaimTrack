using System.Text.Json.Serialization;
using SNMClaimTrack.Api.ErrorHandling;
using SNMClaimTrack.Application;

namespace SNMClaimTrack.Api;

public static class ApiSetup
{
    public const string AngularCorsPolicy = "Angular";

    /// <summary>Controllers, JSON settings, error handling, CORS and the application services.</summary>
    public static IServiceCollection AddApiCore(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddControllers()
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:4200"];
        services.AddCors(o => o.AddPolicy(AngularCorsPolicy, p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

        // Inject the clock so business rules use UTC and tests can control time (see RCA-001).
        services.AddSingleton(TimeProvider.System);

        services.AddApplication();
        services.AddHealthChecks();
        return services;
    }
}
