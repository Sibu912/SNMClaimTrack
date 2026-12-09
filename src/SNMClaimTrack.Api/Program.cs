using SNMClaimTrack.Api;
using SNMClaimTrack.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApiCore(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "SNMClaimTrack API v1");
        o.DocumentTitle = "SNMClaimTrack API";
    });
}

app.UseCors(ApiSetup.AngularCorsPolicy);
app.MapControllers();
app.MapHealthChecks("/health");

await app.Services.InitialiseDatabaseAsync(app.Configuration);

app.Run();

/// <summary>Exposed so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
