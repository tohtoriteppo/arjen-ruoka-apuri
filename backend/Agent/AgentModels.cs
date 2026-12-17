namespace ArjenRuokaApuri.Api.Agent;

public record AgentChatMessage(string Role, string Content);

public record AgentChatRequest(
    string? Message,
    IReadOnlyList<AgentChatMessage>? History = null);

public record AgentChatResponse(
    string RunId,
    string Reply,
    string Mode,
    string Model,
    string StopReason,
    int ModelTurns,
    int ToolCalls,
    IReadOnlyList<string> ToolsUsed,
    IReadOnlyList<int> ReferencedRecipeIds);

public class AgentLoopOptions
{
    public int MaxModelTurns { get; set; } = 4;
    public int MaxToolCalls { get; set; } = 6;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(20);
    public int MaxHistoryTurns { get; set; } = 10;
    public int MaxMessageLength { get; set; } = 1000;
}
