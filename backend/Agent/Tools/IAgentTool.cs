using System.Text.Json;

namespace ArjenRuokaApuri.Api.Agent.Tools;

public record AgentToolResult(bool Ok, string PayloadJson, string? Error = null);

public interface IAgentTool
{
    string Name { get; }
    string Description { get; }
    string ParametersJsonSchema { get; }
    Task<AgentToolResult> ExecuteAsync(JsonElement arguments, CancellationToken ct = default);
}
