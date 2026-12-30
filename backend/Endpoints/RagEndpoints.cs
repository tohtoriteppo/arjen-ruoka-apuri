using ArjenRuokaApuri.Api.Rag;
using ArjenRuokaApuri.Api.Services;

namespace ArjenRuokaApuri.Api.Endpoints;

public static class RagEndpoints
{
    public static IEndpointRouteBuilder MapRagEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/rag/ask", async (
            RagAskRequest? request,
            IRagAnswerService ragAnswerService,
            RagOptions ragOptions,
            IOperatorDailyQuota dailyQuota,
            OperatorQuotaOptions quotaOptions,
            CancellationToken ct) =>
        {
            if (request is null)
            {
                return Results.BadRequest(new { error = "Kysymys puuttuu." });
            }

            if (!dailyQuota.TryConsume("rag", quotaOptions.MaxDailyRagCalls))
            {
                return Results.Json(
                    new { error = "Päivittäinen RAG-kutsuraja täyttyi. Yritä uudelleen huomenna." },
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            try
            {
                var response = await ragAnswerService.AskAsync(
                    request.Question ?? string.Empty,
                    request.TopK,
                    request.MinScore,
                    requiredReader: ragOptions.DefaultReader,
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
