using ArjenRuokaApuri.Api.Services;

namespace ArjenRuokaApuri.Api.Endpoints;

public sealed record ProposeDeleteMealRequest(int MealId);
public sealed record ProposeMockShareRequest(string? Recipient, string? Summary);
public sealed record ApprovePendingActionRequest(string? ExpectedContentHash);

public static class PendingActionEndpoints
{
    public static IEndpointRouteBuilder MapPendingActionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/pending-actions", async (IPendingActionService service, CancellationToken ct) =>
        {
            var items = await service.GetAllAsync(ct);
            return Results.Ok(items);
        });

        app.MapGet("/api/pending-actions/{id}", async (string id, IPendingActionService service, CancellationToken ct) =>
        {
            var item = await service.GetByIdAsync(id, ct);
            return item is null ? Results.NotFound() : Results.Ok(item);
        });

        app.MapPost("/api/pending-actions/delete-meal", async (
            ProposeDeleteMealRequest? request,
            IPendingActionService service,
            CancellationToken ct) =>
        {
            if (request is null || request.MealId <= 0)
            {
                return Results.BadRequest(new { error = "Virheellinen ateriatunniste." });
            }

            var result = await service.ProposeDeleteMealAsync(request.MealId, ct);
            return ToHttpResult(result, createdLocation: result.Action is null ? null : $"/api/pending-actions/{result.Action.Id}");
        });

        app.MapPost("/api/pending-actions/mock-share", async (
            ProposeMockShareRequest? request,
            IPendingActionService service,
            CancellationToken ct) =>
        {
            if (request is null)
            {
                return Results.BadRequest(new { error = "Jakopyynnön tiedot puuttuvat." });
            }

            var result = await service.ProposeMockShareAsync(request.Recipient ?? string.Empty, request.Summary ?? string.Empty, ct);
            return ToHttpResult(result, createdLocation: result.Action is null ? null : $"/api/pending-actions/{result.Action.Id}");
        });

        app.MapPost("/api/pending-actions/{id}/approve", async (
            string id,
            ApprovePendingActionRequest? request,
            IPendingActionService service,
            CancellationToken ct) =>
        {
            if (request is null || string.IsNullOrWhiteSpace(request.ExpectedContentHash))
            {
                return Results.BadRequest(new { error = "expectedContentHash on pakollinen." });
            }

            var result = await service.ApproveAsync(id, request.ExpectedContentHash, ct);
            return ToHttpResult(result);
        });

        app.MapPost("/api/pending-actions/{id}/reject", async (
            string id,
            IPendingActionService service,
            CancellationToken ct) =>
        {
            var result = await service.RejectAsync(id, ct);
            return ToHttpResult(result);
        });

        app.MapPost("/api/pending-actions/{id}/reconcile", async (
            string id,
            IPendingActionService service,
            CancellationToken ct) =>
        {
            var result = await service.ReconcileAsync(id, ct);
            return ToHttpResult(result);
        });

        return app;
    }

    private static IResult ToHttpResult(PendingActionResult result, string? createdLocation = null)
    {
        if (result.StatusCode == 201 && result.Action is not null && createdLocation is not null)
        {
            return Results.Created(createdLocation, result.Action);
        }

        if (result.StatusCode == 200 && result.Action is not null)
        {
            return Results.Ok(result.Action);
        }

        return Results.Json(
            new { errorCode = result.ErrorCode, error = result.ErrorMessage, action = result.Action },
            statusCode: result.StatusCode);
    }
}
