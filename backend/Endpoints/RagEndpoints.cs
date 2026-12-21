using ArjenRuokaApuri.Api.Rag;

namespace ArjenRuokaApuri.Api.Endpoints;

public static class RagEndpoints
{
    public static IEndpointRouteBuilder MapRagEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/rag/ask", async (
            RagAskRequest? request,
            IRagAnswerService ragAnswerService,
            CancellationToken ct) =>
        {
            if (request is null)
            {
                return Results.BadRequest(new { error = "Kysymys puuttuu." });
            }

            try
            {
                var response = await ragAnswerService.AskAsync(
                    request.Question ?? string.Empty,
                    request.TopK,
                    request.MinScore,
                    ct: ct);
                return Results.Ok(response);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(
                    new { error = ex.Message },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });

        return app;
    }
}
