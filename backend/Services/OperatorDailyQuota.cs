namespace ArjenRuokaApuri.Api.Services;

public sealed record OperatorQuotaOptions(
    int MaxDailyRagCalls = 100,
    int MaxDailyAgentCalls = 100);

public interface IOperatorDailyQuota
{
    bool TryConsume(string bucket, int limit);
    int GetRemaining(string bucket, int limit);
}

/// <summary>
/// Muistipohjainen, säieturvallinen UTC-päiväkohtainen kutsuraja paikallisen operaattorin mallikutsuille.
/// Ei säily palvelimen uudelleenkäynnistyksen yli.
/// </summary>
public sealed class InMemoryOperatorDailyQuota(TimeProvider? timeProvider = null) : IOperatorDailyQuota
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly object _lock = new();
    private readonly Dictionary<(DateOnly Day, string Bucket), int> _counts = [];

    public bool TryConsume(string bucket, int limit)
    {
        if (string.IsNullOrWhiteSpace(bucket) || limit <= 0)
        {
            return false;
        }

        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        lock (_lock)
        {
            var key = (today, bucket);
            var current = _counts.GetValueOrDefault(key, 0);
            if (current >= limit)
            {
                return false;
            }

            _counts[key] = current + 1;
            return true;
        }
    }

    public int GetRemaining(string bucket, int limit)
    {
        if (string.IsNullOrWhiteSpace(bucket) || limit <= 0)
        {
            return 0;
        }

        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        lock (_lock)
        {
            var current = _counts.GetValueOrDefault((today, bucket), 0);
            return Math.Max(0, limit - current);
        }
    }
}
