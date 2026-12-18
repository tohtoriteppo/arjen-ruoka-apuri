namespace ArjenRuokaApuri.Api.Agent.Skills;

public record LoadedAgentSkill(string Name, string FileName, string Content);

public interface IAgentSkillLoader
{
    IReadOnlyList<LoadedAgentSkill> LoadSkills();
}
