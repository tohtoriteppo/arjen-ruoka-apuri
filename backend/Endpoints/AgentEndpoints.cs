using ArjenRuokaApuri.Api.Agent;

namespace ArjenRuokaApuri.Api.Endpoints;

public static class AgentEndpoints
{
    public static IEndpointRouteBuilder MapAgentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/agent/chat", async (
            AgentChatRequest? request,
            IMealAssistantAgent agent,
            CancellationToken ct) =>
        {
            if (request is null)
            {
                return Results.BadRequest(new { error = "Viesti puuttuu." });
            }

            try
            {
                var response = await agent.ChatAsync(request, ct);
                return Results.Ok(response);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        return app;
    }
}
