using ArjenRuokaApuri.Api.Agent;
using ArjenRuokaApuri.Api.Services;

namespace ArjenRuokaApuri.Api.Endpoints;

public static class AgentEndpoints
{
    public static IEndpointRouteBuilder MapAgentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/agent/chat", async (
            AgentChatRequest? request,
            IMealAssistantAgent agent,
            IOperatorDailyQuota dailyQuota,
            OperatorQuotaOptions quotaOptions,
            CancellationToken ct) =>
        {
            if (request is null)
            {
                return Results.BadRequest(new { error = "Viesti puuttuu." });
            }

            if (!dailyQuota.TryConsume("agent", quotaOptions.MaxDailyAgentCalls))
            {
                return Results.Json(
                    new { error = "Päivittäinen agenttikutsuraja täyttyi. Yritä uudelleen huomenna." },
                    statusCode: StatusCodes.Status429TooManyRequests);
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
