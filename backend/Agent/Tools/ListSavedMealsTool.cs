using System.Text.Json;
using ArjenRuokaApuri.Api.Services;

namespace ArjenRuokaApuri.Api.Agent.Tools;

/// <summary>
/// Lukeva agenttityökalu käyttäjän tallentamien aterioiden hakemiseen.
/// </summary>
public class ListSavedMealsTool(ISavedMealService savedMealService) : IAgentTool
{
    private const int DefaultLimit = 20;
    private const int MinLimit = 1;
    private const int MaxLimit = 50;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly string SchemaJson = JsonSerializer.Serialize(new
    {
        type = "object",
        additionalProperties = false,
        properties = new
        {
            limit = new
            {
                type = "integer",
                minimum = MinLimit,
                maximum = MaxLimit,
                description = "Enimmäismäärä palautettavia aterioita (1–50, oletus 20)."
            }
        }
    });

    public string Name => "list_saved_meals";

    public string Description =>
        "Hakee käyttäjän paikalliseen tietokantaan tallentamat omat ateriat uusin ensin. " +
        "Hyödyllinen toistojen välttämiseen ja aiempien suosikkien tarkistamiseen. " +
        "Vain lukeva työkalu — ei muuta tietokantaa.";

    public string ParametersJsonSchema => SchemaJson;

    public async Task<AgentToolResult> ExecuteAsync(JsonElement arguments, CancellationToken ct = default)
    {
        if (!TryParseLimit(arguments, out var limit, out var validationError))
        {
            return Failure(validationError!);
        }

        var allMeals = await savedMealService.GetAllAsync(ct);
        var limited = allMeals.Take(limit).ToList();

        if (limited.Count == 0)
        {
            var emptyPayload = JsonSerializer.Serialize(new
            {
                ok = true,
                count = 0,
                meals = limited,
                message = "Käyttäjällä ei ole vielä tallennettuja aterioita."
            }, JsonOptions);
            return new AgentToolResult(true, emptyPayload);
        }

        var payload = JsonSerializer.Serialize(new
        {
            ok = true,
            count = limited.Count,
            meals = limited
        }, JsonOptions);
        return new AgentToolResult(true, payload);
    }

    private static bool TryParseLimit(
        JsonElement arguments,
        out int limit,
        out string? error)
    {
        limit = DefaultLimit;
        error = null;

        if (arguments.ValueKind != JsonValueKind.Object)
        {
            error = "Työkalun argumenttien tulee olla JSON-objekti.";
            return false;
        }

        foreach (var property in arguments.EnumerateObject())
        {
            if (!string.Equals(property.Name, "limit", StringComparison.Ordinal))
            {
                error = "Tuntematon argumentti: vain valinnainen kenttä 'limit' on sallittu.";
                return false;
            }

            if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out var parsed))
            {
                error = "Kentän 'limit' tulee olla kokonaisluku väliltä 1–50.";
                return false;
            }

            if (parsed is < MinLimit or > MaxLimit)
            {
                error = $"Kentän 'limit' tulee olla väliltä {MinLimit}–{MaxLimit}.";
                return false;
            }

            limit = parsed;
        }

        return true;
    }

    private static AgentToolResult Failure(string error)
    {
        var payload = JsonSerializer.Serialize(new { ok = false, error }, JsonOptions);
        return new AgentToolResult(false, payload, error);
    }
}
