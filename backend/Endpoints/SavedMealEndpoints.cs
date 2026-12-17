using ArjenRuokaApuri.Api.Services;

namespace ArjenRuokaApuri.Api.Endpoints;

public static class SavedMealEndpoints
{
    public static IEndpointRouteBuilder MapSavedMealEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/meals", async (ISavedMealService service, CancellationToken ct) =>
        {
            var meals = await service.GetAllAsync(ct);
            return Results.Ok(meals);
        });

        app.MapGet("/api/meals/{id:int}", async (int id, ISavedMealService service, CancellationToken ct) =>
        {
            var meal = await service.GetByIdAsync(id, ct);
            return meal is null ? Results.NotFound() : Results.Ok(meal);
        });

        app.MapPost("/api/meals", async (SaveMealRequest? request, ISavedMealService service, CancellationToken ct) =>
        {
            if (request is null)
            {
                return Results.BadRequest(new { error = "Aterian tiedot puuttuvat." });
            }

            try
            {
                var created = await service.CreateAsync(request, ct);
                return Results.Created($"/api/meals/{created.Id}", created);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        app.MapPut("/api/meals/{id:int}", async (int id, SaveMealRequest? request, ISavedMealService service, CancellationToken ct) =>
        {
            if (request is null)
            {
                return Results.BadRequest(new { error = "Aterian tiedot puuttuvat." });
            }

            try
            {
                var updated = await service.UpdateAsync(id, request, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        app.MapDelete("/api/meals/{id:int}", async (int id, ISavedMealService service, CancellationToken ct) =>
        {
            var deleted = await service.DeleteAsync(id, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        return app;
    }
}
