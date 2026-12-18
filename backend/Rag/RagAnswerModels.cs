namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Vastausvaiheessa numeroitu ja viittausmerkinnällä varustettu lähdekatkelma.
/// </summary>
public sealed record RagCitedSource(
    int Number,
    string ChunkId,
    string Document,
    string Title,
    double Score,
    string Text,
    bool Cited);

/// <summary>
/// Lähdeviitteisiin perustuvan RAG-kyselyn vastausrakenne.
/// </summary>
public sealed record RagAnswerResponse(
    string Question,
    string Answer,
    bool Grounded,
    string Mode,
    string Model,
    IReadOnlyList<RagCitedSource> Sources,
    IReadOnlyList<int> InvalidCitations);

/// <summary>
/// HTTP-pyynnön malli reitille POST /api/rag/ask.
/// </summary>
public sealed record RagAskRequest(
    string? Question,
    int? TopK = null,
    double? MinScore = null);
