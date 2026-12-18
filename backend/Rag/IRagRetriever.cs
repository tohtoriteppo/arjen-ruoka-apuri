namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Hakee kysymystä vastaavat lähdekatkelmat vektorivarastosta.
/// </summary>
public interface IRagRetriever
{
    Task<IReadOnlyList<RagSearchHit>> SearchAsync(
        string query,
        int? topK = null,
        double? minScore = null,
        string? requiredReader = null,
        CancellationToken ct = default);
}
