using ArjenRuokaApuri.Api.Data;

namespace ArjenRuokaApuri.Api.Services;

/// <summary>
/// HTTP-riippumaton palvelu sovelluksen ja tietokantayhteyden tilan tarkistamiseen.
/// </summary>
public class HealthService(AppDbContext dbContext) : IHealthService
{
    public async Task<HealthStatus> GetHealthAsync(CancellationToken ct = default)
    {
        var canConnect = await dbContext.Database.CanConnectAsync(ct);
        var status = canConnect ? "ok" : "degraded";
        return new HealthStatus(status, canConnect, "scaffold");
    }
}
