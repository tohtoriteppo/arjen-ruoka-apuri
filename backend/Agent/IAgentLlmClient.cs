using System.Text.Json;
using ArjenRuokaApuri.Api.Agent.Tools;

namespace ArjenRuokaApuri.Api.Agent;

public record LlmToolCall(string Name, JsonElement Arguments);

public record LlmToolExecutionRecord(string ToolName, AgentToolResult Result);

public record LlmTurnRequest(
    string UserMessage,
    IReadOnlyList<AgentChatMessage> History,
    IReadOnlyList<IAgentTool> AvailableTools,
    IReadOnlyList<LlmToolExecutionRecord> ToolHistory,
    int TurnNumber,
    string SystemPrompt = "");

public record LlmTurnResponse(
    string? ReplyText,
    IReadOnlyList<LlmToolCall> ToolCalls);

public interface IAgentLlmClient
{
    string Mode { get; }
    string ModelName { get; }
    Task<LlmTurnResponse> GenerateTurnAsync(LlmTurnRequest request, CancellationToken ct = default);
}
