namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Käärii RAG-hakupalvelun DI-käyttöön niin, että sovellus käynnistyy ja F1–F4 toimivat myös ilman API-avainta.
/// Avain ja paikallinen indeksi avataan vasta varsinaisessa hakukutsussa.
/// </summary>
public sealed class ConfiguredRagRetriever(
    string indexDirectory,
    RagOptions options) : IRagRetriever
{
    public Task<IReadOnlyList<RagSearchHit>> SearchAsync(
        string query,
        int? topK = null,
        double? minScore = null,
        string? requiredReader = null,
        CancellationToken ct = default)
    {
        var apiKey = DotEnvLoader.ResolveValue("GEMINI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("GEMINI_API_KEY puuttuu ympäristömuuttujista ja .env-tiedostosta.");
        }

        var store = new SqliteVectorStore(
            indexDirectory,
            options.EmbeddingModel,
            options.Dimensions,
            options.MaxChars,
            options.OverlapChars);
        if (store.Count() == 0)
        {
            throw new InvalidOperationException("RAG-indeksi on tyhjä. Aja ensin indeksointi (rag index).");
        }

        var embedder = new GeminiRagEmbedder(apiKey, options.EmbeddingModel, options.Dimensions);
        var service = new RagRetrievalService(store, embedder, options);
        return service.SearchAsync(query, topK, minScore, requiredReader, ct);
    }
}
