using ArjenRuokaApuri.Api.Services;

namespace ArjenRuokaApuri.Api.Endpoints;

public record RecipeSearchRequest(IReadOnlyList<string>? Ingredients);
public record RecipeSearchResponse(IReadOnlyList<RecipeMatchResult> Results);

public static class RecipeEndpoints
{
    public static IEndpointRouteBuilder MapRecipeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/recipes/search", async (
            RecipeSearchRequest? request,
            IRecipeSearchService searchService,
            CancellationToken ct) =>
        {
            if (request?.Ingredients is null)
            {
                return Results.BadRequest(new { error = "Anna vähintään yksi raaka-aine." });
            }

            try
            {
                var results = await searchService.SearchByIngredientsAsync(request.Ingredients, ct);
                return Results.Ok(new RecipeSearchResponse(results));
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        return app;
    }
}
