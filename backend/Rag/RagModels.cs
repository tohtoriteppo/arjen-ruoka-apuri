namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Yksittäinen indeksoitava ja viitattava tekstikatkelma lähdedokumentista.
/// </summary>
public sealed record RagChunk(
    string ChunkId,
    string Document,
    string Title,
    string Text,
    string Owner = "Arjen ruoka-apuri -harjoitusprojekti",
    string Readers = "Paikalliset käyttäjät (2 hengen kotitalous)");

/// <summary>
/// Yksittäinen vektorihaun palauttama osuma ja kosinisamankaltaisuuspiste.
/// </summary>
public sealed record RagSearchHit(
    RagChunk Chunk,
    double Score);

/// <summary>
/// Hyväksyttyyn lähdeaineistoluetteloon (docs/corpus.md) kirjattu lähdedokumentti.
/// </summary>
public sealed record RagCorpusDocument(
    string Document,
    string FilePath,
    string Owner,
    string Readers,
    bool AllowExternalEmbedding);

/// <summary>
/// Indeksointiajon muutosyhteenveto.
/// </summary>
public sealed record RagIndexStats(
    int Added,
    int Updated,
    int Removed,
    int Unchanged,
    int TotalChunks);

/// <summary>
/// Indeksin tallennettu metatieto ja viimeisimmän indeksointiajon tila.
/// </summary>
public sealed record RagIndexStatus(
    string Status,
    string? LastError,
    DateTime? LastIndexedAtUtc,
    string EmbeddingModel,
    int Dimensions,
    int MaxChars,
    int OverlapChars,
    int TotalChunks);

/// <summary>
/// RAG-pilkkomisen, embeddingin ja vektorihaun asetukset.
/// </summary>
public sealed record RagOptions(
    int MaxChars = 800,
    int OverlapChars = 200,
    int TopK = 4,
    double MinScore = 0.65,
    string EmbeddingModel = "gemini-embedding-2-preview",
    int Dimensions = 768,
    string DefaultReader = "Paikalliset käyttäjät (2 hengen kotitalous)");
