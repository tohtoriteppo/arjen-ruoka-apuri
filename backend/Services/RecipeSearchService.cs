using ArjenRuokaApuri.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Api.Services;

/// <summary>
/// HTTP-riippumaton palvelu reseptien hakemiseen raaka-aineiden perusteella.
/// </summary>
public class RecipeSearchService(AppDbContext dbContext) : IRecipeSearchService
{
    public async Task<IReadOnlyList<RecipeMatchResult>> SearchByIngredientsAsync(
        IReadOnlyList<string> ingredients,
        CancellationToken ct = default)
    {
        var cleanedTerms = CleanIngredients(ingredients);
        if (cleanedTerms.Count == 0)
        {
            throw new ArgumentException("Anna vähintään yksi raaka-aine.", nameof(ingredients));
        }

        var recipes = await dbContext.Recipes
            .AsNoTracking()
            .Include(r => r.Ingredients)
            .ToListAsync(ct);

        var matches = new List<RecipeMatchResult>();

        foreach (var recipe in recipes)
        {
            var matched = new List<string>();
            var missing = new List<string>();

            foreach (var ingredient in recipe.Ingredients)
            {
                var isMatched = cleanedTerms.Any(term =>
                    ingredient.Name.Contains(term, StringComparison.OrdinalIgnoreCase));

                if (isMatched)
                {
                    matched.Add(ingredient.Name);
                }
                else
                {
                    missing.Add(ingredient.Name);
                }
            }

            if (matched.Count == 0)
            {
                continue;
            }

            matches.Add(new RecipeMatchResult(
                recipe.Id,
                recipe.Title,
                recipe.PrepMinutes,
                recipe.DefaultServings,
                recipe.PriceTier,
                recipe.Instructions,
                matched.Count,
                recipe.Ingredients.Count,
                matched,
                missing));
        }

        return matches
            .OrderByDescending(m => m.MatchedCount)
            .ThenBy(m => m.MissingIngredients.Count)
            .ThenBy(m => GetPriceTierRank(m.PriceTier))
            .ThenBy(m => m.PrepMinutes)
            .ThenBy(m => m.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<string> CleanIngredients(IReadOnlyList<string>? ingredients)
    {
        if (ingredients is null || ingredients.Count == 0)
        {
            return [];
        }

        return ingredients
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Select(i => i.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static int GetPriceTierRank(string priceTier) =>
        priceTier switch
        {
            "Edullinen" => 0,
            "Keskihintainen" => 1,
            _ => 2
        };
}
