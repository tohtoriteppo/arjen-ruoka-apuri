namespace ArjenRuokaApuri.Api.Agent;

public interface IMealAssistantAgent
{
    Task<AgentChatResponse> ChatAsync(AgentChatRequest request, CancellationToken ct = default);
}
