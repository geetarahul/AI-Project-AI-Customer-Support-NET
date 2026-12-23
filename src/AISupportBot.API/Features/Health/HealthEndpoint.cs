using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AISupportBot.API.Features.Health;

public static class HealthEndpoint
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json";

                var response = new
                {
                    status = report.Status.ToString(),
                    timestamp = DateTimeOffset.UtcNow,
                    checks = report.Entries.Select(entry => new
                    {
                        name = entry.Key,
                        status = entry.Value.Status.ToString(),
                        description = entry.Value.Description,
                        durationMs = entry.Value.Duration.TotalMilliseconds
                    })
                };

                await context.Response.WriteAsJsonAsync(response);
            }
        });

        app.MapGet("/health/live", () => Results.Ok(new
        {
            status = HealthStatus.Healthy.ToString(),
            timestamp = DateTimeOffset.UtcNow
        }))
        .WithName("LivenessCheck")
        .WithTags("Health");

        return app;
    }
}
