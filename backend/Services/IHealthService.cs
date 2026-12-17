namespace ArjenRuokaApuri.Api.Services;

public record HealthStatus(string Status, bool DatabaseConnected, string Stage);

public interface IHealthService
{
    Task<HealthStatus> GetHealthAsync(CancellationToken ct = default);
}
