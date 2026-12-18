namespace ArjenRuokaApuri.Api.Agent.Skills;

/// <summary>
/// Lataa sovellusagentin Markdown-muotoiset runtime-Skillit annetusta kansiosta.
/// </summary>
public class AgentSkillLoader(string skillsDirectory) : IAgentSkillLoader
{
    public IReadOnlyList<LoadedAgentSkill> LoadSkills()
    {
        if (string.IsNullOrWhiteSpace(skillsDirectory) || !Directory.Exists(skillsDirectory))
        {
            return [];
        }

        var files = Directory.GetFiles(skillsDirectory, "*.md")
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);

        var loaded = new List<LoadedAgentSkill>();
        foreach (var filePath in files)
        {
            var content = File.ReadAllText(filePath).Trim();
            if (string.IsNullOrWhiteSpace(content))
            {
                continue;
            }

            var fileName = Path.GetFileName(filePath);
            var fallbackName = Path.GetFileNameWithoutExtension(filePath);
            var skillName = ExtractNameFromFrontmatter(content) ?? fallbackName;
            loaded.Add(new LoadedAgentSkill(skillName, fileName, content));
        }

        return loaded;
    }

    private static string? ExtractNameFromFrontmatter(string content)
    {
        using var reader = new StringReader(content);
        var firstLine = reader.ReadLine()?.Trim();
        if (!string.Equals(firstLine, "---", StringComparison.Ordinal))
        {
            return null;
        }

        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();
            if (string.Equals(trimmed, "---", StringComparison.Ordinal))
            {
                break;
            }

            if (trimmed.StartsWith("name:", StringComparison.OrdinalIgnoreCase))
            {
                var value = trimmed["name:".Length..].Trim().Trim('"', '\'');
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }

        return null;
    }
}
