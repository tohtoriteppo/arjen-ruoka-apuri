namespace ArjenRuokaApuri.Api.Services;

public record RecipeMatchResult(
    int RecipeId,
    string Title,
    int PrepMinutes,
    int DefaultServings,
    string PriceTier,
    string Instructions,
    int MatchedCount,
    int TotalIngredientCount,
    IReadOnlyList<string> MatchedIngredients,
    IReadOnlyList<string> MissingIngredients);

public interface IRecipeSearchService
{
    Task<IReadOnlyList<RecipeMatchResult>> SearchByIngredientsAsync(
        IReadOnlyList<string> ingredients,
        CancellationToken ct = default);
}
