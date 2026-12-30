using System.Text.Json;
using ArjenRuokaApuri.Api.Rag;

namespace ArjenRuokaApuri.Api.Agent.Tools;

/// <summary>
/// Lukeva agenttityökalu kotikokkioppaiden RAG-hakuun ja numeroitujen lähdekohtien palauttamiseen.
/// </summary>
public sealed class SearchDocsTool(IRagRetriever retriever, RagOptions? options = null) : IAgentTool
{
    private const int MaxQueryLength = 300;
    private const int DefaultTopK = 4;
    private const int MaxTopK = 8;

    private readonly string _defaultReader = options?.DefaultReader ?? new RagOptions().DefaultReader;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly string SchemaJson = JsonSerializer.Serialize(new
    {
        type = "object",
        required = new[] { "query" },
        additionalProperties = false,
        properties = new
        {
            query = new
            {
                type = "string",
                minLength = 1,
                maxLength = MaxQueryLength,
                description = "Suomenkielinen kysymys tai hakulause säilyvyydestä, pakastamisesta, hävikistä, ainesten korvaamisesta tai arkiruoan suunnittelusta."
            },
            topK = new
            {
                type = "integer",
                minimum = 1,
                maximum = MaxTopK,
                description = "Valinnainen palautettavien lähdekatkelmien enimmäismäärä (1–8, oletus 4)."
            }
        }
    });

    public string Name => "search_docs";

    public string Description =>
        "Hakee hyväksytyistä kotikokkioppaista numeroidut lähdekatkelmat ruoan säilyvyydestä, " +
        "pakastamisesta, hävikin vähentämisestä, ainesten korvaamisesta ja arkiruoan suunnittelusta. " +
        "Vain lukeva työkalu — ei muuta tietokantaa eikä lähdetiedostoja.";

    public string ParametersJsonSchema => SchemaJson;

    public async Task<AgentToolResult> ExecuteAsync(JsonElement arguments, CancellationToken ct = default)
    {
        if (!TryParseArguments(arguments, out var query, out var topK, out var validationError))
        {
            return Failure(validationError!);
        }

        IReadOnlyList<RagSearchHit> hits;
        try
        {
            hits = await retriever.SearchAsync(query, topK, requiredReader: _defaultReader, ct: ct);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }

        if (hits.Count == 0)
        {
            var emptyPayload = JsonSerializer.Serialize(new
            {
                ok = true,
                supported = false,
                count = 0,
                sources = Array.Empty<object>(),
                message = "Hyväksytyistä kotikokkioppaista ei löytynyt riittävän osuvaa lähdekohtaa."
            }, JsonOptions);
            return new AgentToolResult(true, emptyPayload);
        }

        var sources = hits.Select((hit, index) => new
        {
            number = index + 1,
            chunkId = hit.Chunk.ChunkId,
            document = hit.Chunk.Document,
            title = hit.Chunk.Title,
            score = Math.Round(hit.Score, 4),
            text = hit.Chunk.Text
        }).ToList();

        var payload = JsonSerializer.Serialize(new
        {
            ok = true,
            supported = true,
            count = sources.Count,
            sources
        }, JsonOptions);
        return new AgentToolResult(true, payload);
    }

    private static bool TryParseArguments(
        JsonElement arguments,
        out string query,
        out int topK,
        out string? error)
    {
        query = string.Empty;
        topK = DefaultTopK;
        error = null;

        if (arguments.ValueKind != JsonValueKind.Object)
        {
            error = "Työkalun argumenttien on oltava JSON-objekti.";
            return false;
        }

        foreach (var prop in arguments.EnumerateObject())
        {
            if (!string.Equals(prop.Name, "query", StringComparison.Ordinal) &&
                !string.Equals(prop.Name, "topK", StringComparison.Ordinal))
            {
                error = $"Tuntematon kenttä '{prop.Name}'. Sallitut kentät ovat 'query' ja valinnainen 'topK'.";
                return false;
            }
        }

        if (!arguments.TryGetProperty("query", out var queryElement) ||
            queryElement.ValueKind != JsonValueKind.String)
        {
            error = "Kenttä 'query' on pakollinen merkkijono.";
            return false;
        }

        var rawQuery = queryElement.GetString()?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rawQuery))
        {
            error = "Kenttä 'query' ei saa olla tyhjä.";
            return false;
        }

        if (rawQuery.Length > MaxQueryLength)
        {
            error = $"Kenttä 'query' saa olla enintään {MaxQueryLength} merkkiä.";
            return false;
        }

        if (arguments.TryGetProperty("topK", out var topKElement))
        {
            if (topKElement.ValueKind != JsonValueKind.Number ||
                !topKElement.TryGetInt32(out var parsedTopK) ||
                parsedTopK < 1 ||
                parsedTopK > MaxTopK)
            {
                error = $"Kentän 'topK' on oltava kokonaisluku välillä 1–{MaxTopK}.";
                return false;
            }

            topK = parsedTopK;
        }

        query = rawQuery;
        return true;
    }

    private static AgentToolResult Failure(string error)
    {
        var payload = JsonSerializer.Serialize(new { ok = false, error }, JsonOptions);
        return new AgentToolResult(false, payload, error);
    }
}
