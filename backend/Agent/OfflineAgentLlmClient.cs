using System.Text.Json;

namespace ArjenRuokaApuri.Api.Agent;

/// <summary>
/// Sääntöpohjainen 0 euron offline-sovitin, jota käytetään kun kielimallia ei ole kytketty.
/// </summary>
public class OfflineAgentLlmClient : IAgentLlmClient
{
    public string Mode => "offline";
    public string ModelName => "none";

    public Task<LlmTurnResponse> GenerateTurnAsync(LlmTurnRequest request, CancellationToken ct = default)
    {
        if (request.TurnNumber == 1)
        {
            var lower = request.UserMessage.ToLowerInvariant();
            if (lower.Contains("tallennet") || lower.Contains("omat ateriat") || lower.Contains("suosik"))
            {
                using var argsDoc = JsonDocument.Parse("""{ "limit": 20 }""");
                return Task.FromResult(new LlmTurnResponse(
                    null,
                    [new LlmToolCall("list_saved_meals", argsDoc.RootElement.Clone())]));
            }

            var ingredients = ExtractCandidateTerms(request.UserMessage);
            var argsJson = JsonSerializer.Serialize(new { ingredients });
            using var searchDoc = JsonDocument.Parse(argsJson);
            return Task.FromResult(new LlmTurnResponse(
                null,
                [new LlmToolCall("search_recipes", searchDoc.RootElement.Clone())]));
        }

        var lastRecord = request.ToolHistory.LastOrDefault();
        if (lastRecord is null)
        {
            return Task.FromResult(new LlmTurnResponse(
                "Offline-tilassa ei saatu työkalutulosta. Syötä raaka-aineet pilkulla eroteltuna.",
                []));
        }

        var reply = FormatOfflineReply(lastRecord);
        return Task.FromResult(new LlmTurnResponse(reply, []));
    }

    private static List<string> ExtractCandidateTerms(string message)
    {
        var separators = message.Contains(',')
            ? new[] { ',' }
            : new[] { ' ', ';', '\n', '\r', '\t' };

        return message
            .Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(term => term.Trim('.', '!', '?', ':', '"', '\''))
            .Where(term => term.Length >= 2)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .ToList();
    }

    private static string FormatOfflineReply(LlmToolExecutionRecord record)
    {
        if (!record.Result.Ok)
        {
            return record.Result.Error ?? "Offline-haku epäonnistui.";
        }

        using var doc = JsonDocument.Parse(record.Result.PayloadJson);
        var root = doc.RootElement;

        if (record.ToolName == "list_saved_meals")
        {
            var count = root.GetProperty("count").GetInt32();
            if (count == 0)
            {
                return "Offline-tila (ei kielimallia): Sinulla ei ole vielä tallennettuja aterioita.";
            }

            var titles = root.GetProperty("meals")
                .EnumerateArray()
                .Take(5)
                .Select(m => $"- {m.GetProperty("title").GetString()} ({m.GetProperty("servings").GetInt32()} annosta)");
            return "Offline-tila (ei kielimallia): Tallennetut ateriasi:\n" + string.Join("\n", titles);
        }

        var recipeCount = root.GetProperty("count").GetInt32();
        if (recipeCount == 0)
        {
            return "Offline-tila (ei kielimallia): Annetuilla sanoilla ei löytynyt reseptejä tietokannasta. Kokeile perusmuotoisia raaka-aineita pilkulla eroteltuna (esim. kana, pasta, kerma).";
        }

        var topRecipes = root.GetProperty("recipes")
            .EnumerateArray()
            .Take(3)
            .Select(r =>
            {
                var title = r.GetProperty("title").GetString();
                var matched = r.GetProperty("matchedCount").GetInt32();
                var total = r.GetProperty("totalIngredientCount").GetInt32();
                var prep = r.GetProperty("prepMinutes").GetInt32();
                return $"- {title} ({matched}/{total} ainesta, {prep} min)";
            });

        return "Offline-tila (ei kielimallia): Löysin tietokannasta nämä reseptit:\n" + string.Join("\n", topRecipes);
    }
}
