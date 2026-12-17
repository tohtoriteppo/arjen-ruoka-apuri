using ArjenRuokaApuri.Api.Services;

namespace ArjenRuokaApuri.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", async (IHealthService healthService, CancellationToken ct) =>
        {
            var status = await healthService.GetHealthAsync(ct);
            return Results.Ok(status);
        });

        return app;
    }
}
