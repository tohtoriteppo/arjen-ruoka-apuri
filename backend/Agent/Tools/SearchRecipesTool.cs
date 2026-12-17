using System.Text.Json;
using ArjenRuokaApuri.Api.Services;

namespace ArjenRuokaApuri.Api.Agent.Tools;

/// <summary>
/// Lukeva agenttityökalu arkireseptien hakemiseen kaapista löytyvillä raaka-aineilla.
/// </summary>
public class SearchRecipesTool(IRecipeSearchService recipeSearchService) : IAgentTool
{
    private const int MaxIngredients = 20;
    private const int MaxIngredientLength = 60;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly string SchemaJson = JsonSerializer.Serialize(new
    {
        type = "object",
        required = new[] { "ingredients" },
        additionalProperties = false,
        properties = new
        {
            ingredients = new
            {
                type = "array",
                minItems = 1,
                maxItems = MaxIngredients,
                items = new
                {
                    type = "string",
                    minLength = 1,
                    maxLength = MaxIngredientLength
                },
                description = "Lista kaapista löytyvistä raaka-aineista perusmuodossa."
            }
        }
    });

    public string Name => "search_recipes";

    public string Description =>
        "Hakee paikallisesta reseptitietokannasta arkireseptejä annettujen raaka-aineiden perusmuotoisilla " +
        "suomenkielisillä nimillä (esim. \"kana\", \"peruna\", \"ruokakerma\"). Palauttaa parhaiten osuvat " +
        "reseptit ensin (osumatarkkuus, puuttuvat ainekset, valmistusaika, hintataso ja ohje). " +
        "Vain lukeva työkalu — ei muuta tietokantaa.";

    public string ParametersJsonSchema => SchemaJson;

    public async Task<AgentToolResult> ExecuteAsync(JsonElement arguments, CancellationToken ct = default)
    {
        if (!TryParseIngredients(arguments, out var ingredients, out var validationError))
        {
            return Failure(validationError!);
        }

        IReadOnlyList<RecipeMatchResult> results;
        try
        {
            results = await recipeSearchService.SearchByIngredientsAsync(ingredients, ct);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }

        if (results.Count == 0)
        {
            var emptyPayload = JsonSerializer.Serialize(new
            {
                ok = true,
                count = 0,
                recipes = results,
                message = "Annetuilla raaka-aineilla ei löytynyt reseptejä tietokannasta."
            }, JsonOptions);
            return new AgentToolResult(true, emptyPayload);
        }

        var payload = JsonSerializer.Serialize(new
        {
            ok = true,
            count = results.Count,
            recipes = results
        }, JsonOptions);
        return new AgentToolResult(true, payload);
    }

    private static bool TryParseIngredients(
        JsonElement arguments,
        out List<string> ingredients,
        out string? error)
    {
        ingredients = [];
        error = null;

        if (arguments.ValueKind != JsonValueKind.Object)
        {
            error = "Työkalun argumenttien tulee olla JSON-objekti.";
            return false;
        }

        JsonElement? ingredientsProperty = null;
        foreach (var property in arguments.EnumerateObject())
        {
            if (!string.Equals(property.Name, "ingredients", StringComparison.Ordinal))
            {
                error = "Tuntematon argumentti: vain kenttä 'ingredients' on sallittu.";
                return false;
            }
            ingredientsProperty = property.Value;
        }

        if (ingredientsProperty is null || ingredientsProperty.Value.ValueKind != JsonValueKind.Array)
        {
            error = "Kentän 'ingredients' tulee olla raaka-aineiden merkkijonolista.";
            return false;
        }

        var rawCount = ingredientsProperty.Value.GetArrayLength();
        if (rawCount == 0)
        {
            error = "Anna vähintään yksi raaka-aine.";
            return false;
        }

        if (rawCount > MaxIngredients)
        {
            error = $"Voit hakea enintään {MaxIngredients} raaka-aineella kerrallaan.";
            return false;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in ingredientsProperty.Value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                error = "Kaikkien raaka-aineiden tulee olla merkkijonoja.";
                return false;
            }

            var trimmed = item.GetString()?.Trim() ?? string.Empty;
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed.Length > MaxIngredientLength)
            {
                error = $"Yksittäinen raaka-aine saa olla enintään {MaxIngredientLength} merkkiä.";
                return false;
            }

            if (seen.Add(trimmed))
            {
                ingredients.Add(trimmed);
            }
        }

        if (ingredients.Count == 0)
        {
            error = "Anna vähintään yksi raaka-aine.";
            return false;
        }

        return true;
    }

    private static AgentToolResult Failure(string error)
    {
        var payload = JsonSerializer.Serialize(new { ok = false, error }, JsonOptions);
        return new AgentToolResult(false, payload, error);
    }
}
