namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Lukee ympäristömuuttujan tai paikallisen .env-tiedoston arvon paljastamatta salaisuuksia.
/// </summary>
public static class DotEnvLoader
{
    public static string? ResolveValue(string key, string? envFilePath = null)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var fromEnv = Environment.GetEnvironmentVariable(key);
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return fromEnv.Trim();
        }

        var resolvedEnvFile = envFilePath is not null
            ? (File.Exists(envFilePath) ? envFilePath : null)
            : FindEnvFile();

        if (resolvedEnvFile is null)
        {
            return null;
        }

        foreach (var rawLine in File.ReadLines(resolvedEnvFile))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line["export ".Length..].TrimStart();
            }

            var separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var candidateKey = line[..separatorIndex].Trim();
            if (!string.Equals(candidateKey, key, StringComparison.Ordinal))
            {
                continue;
            }

            var value = line[(separatorIndex + 1)..].Trim();
            if (value.Length >= 2 &&
                ((value.StartsWith('"') && value.EndsWith('"')) ||
                 (value.StartsWith('\'') && value.EndsWith('\''))))
            {
                value = value[1..^1];
            }

            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        return null;
    }

    private static string? FindEnvFile()
    {
        foreach (var startDir in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var current = new DirectoryInfo(startDir);
            while (current is not null)
            {
                var candidate = Path.Combine(current.FullName, ".env");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
                current = current.Parent;
            }
        }

        return null;
    }
}
