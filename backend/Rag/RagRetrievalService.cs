using System.Security.Cryptography;

namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Hallinnoi lähdedokumenttien pilkkomista, indeksointia ja top-k-hakua ilman vastauksen generointia.
/// </summary>
public sealed class RagRetrievalService : IRagRetriever
{
    private readonly SqliteVectorStore _store;
    private readonly IRagEmbedder _embedder;

    public RagRetrievalService(
        SqliteVectorStore store,
        IRagEmbedder embedder,
        RagOptions? options = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
        Options = options ?? new RagOptions();

        if (!string.Equals(_store.EmbeddingModel, _embedder.ModelName, StringComparison.Ordinal) ||
            _store.Dimensions != _embedder.Dimensions)
        {
            throw new InvalidOperationException(
                $"Vektorivaraston ja embedderin asetukset eivät täsmää ({_store.EmbeddingModel}/{_store.Dimensions} vs. {_embedder.ModelName}/{_embedder.Dimensions}).");
        }
    }

    public RagOptions Options { get; }

    public RagIndexStatus GetIndexStatus() => _store.GetIndexStatus();

    public IReadOnlyList<RagChunk> PreviewChunks(IReadOnlyList<RagCorpusDocument> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);

        var chunks = new List<RagChunk>();
        foreach (var doc in documents)
        {
            var text = File.ReadAllText(doc.FilePath);
            chunks.AddRange(MarkdownChunker.ChunkMarkdown(
                doc.Document,
                text,
                Options.MaxChars,
                Options.OverlapChars,
                doc.Owner,
                doc.Readers));
        }

        return chunks;
    }

    public async Task<RagIndexStats> IndexDocumentsAsync(
        IReadOnlyList<RagCorpusDocument> documents,
        bool requireExternalEmbeddingPermission = true,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(documents);

        try
        {
            if (requireExternalEmbeddingPermission)
            {
                var forbidden = documents.FirstOrDefault(d => !d.AllowExternalEmbedding);
                if (forbidden is not null)
                {
                    throw new InvalidOperationException(
                        $"Dokumentilla '{forbidden.Document}' ei ole lupaa ulkoiseen embedding-palveluun.");
                }
            }

            var existingHashes = _store.GetDocumentHashes();
            var activeDocumentNames = documents.Select(d => d.Document).ToHashSet(StringComparer.Ordinal);
            var staleDocuments = existingHashes.Keys
                .Where(name => !activeDocumentNames.Contains(name))
                .ToList();

            var unchanged = 0;
            var pendingDocuments = new List<(RagCorpusDocument Doc, string Sha256, IReadOnlyList<RagChunk> Chunks, bool IsUpdate)>();

            foreach (var doc in documents)
            {
                var bytes = await File.ReadAllBytesAsync(doc.FilePath, ct);
                var sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));

                if (existingHashes.TryGetValue(doc.Document, out var previousHash) &&
                    string.Equals(previousHash, sha256, StringComparison.Ordinal))
                {
                    unchanged++;
                    continue;
                }

                var content = await File.ReadAllTextAsync(doc.FilePath, ct);
                var chunks = MarkdownChunker.ChunkMarkdown(
                    doc.Document,
                    content,
                    Options.MaxChars,
                    Options.OverlapChars,
                    doc.Owner,
                    doc.Readers);

                pendingDocuments.Add((doc, sha256, chunks, previousHash is not null));
            }

            // Upotetaan uudet/muuttuneet katkelmat ensin, jotta epäonnistunut API-kutsu ei poista vanhoja dokumentteja puoliksi.
            var allItems = pendingDocuments
                .SelectMany(p => p.Chunks)
                .Select(c => (c.Title, c.Text))
                .ToList();

            var allVectors = allItems.Count == 0
                ? []
                : await _embedder.EmbedDocumentsAsync(allItems, ct);

            var removed = 0;
            foreach (var staleDocument in staleDocuments)
            {
                _store.RemoveDocument(staleDocument);
                removed++;
            }

            var added = 0;
            var updated = 0;
            var offset = 0;
            foreach (var (doc, sha256, chunks, isUpdate) in pendingDocuments)
            {
                var docVectors = allVectors.Skip(offset).Take(chunks.Count).ToList();
                offset += chunks.Count;

                _store.UpsertDocument(doc.Document, sha256, chunks, docVectors);

                if (isUpdate)
                {
                    updated++;
                }
                else
                {
                    added++;
                }
            }

            _store.RecordIndexSuccess(DateTime.UtcNow);
            return new RagIndexStats(added, updated, removed, unchanged, _store.Count());
        }
        catch (Exception ex)
        {
            _store.RecordIndexFailure(ex.Message, DateTime.UtcNow);
            throw;
        }
    }

    public async Task<IReadOnlyList<RagSearchHit>> SearchAsync(
        string query,
        int? topK = null,
        double? minScore = null,
        string? requiredReader = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException("Hakukysymys ei saa olla tyhjä.", nameof(query));
        }

        var queryVector = await _embedder.EmbedQueryAsync(query.Trim(), ct);
        return _store.Search(
            queryVector,
            topK ?? Options.TopK,
            minScore ?? Options.MinScore,
            requiredReader);
    }
}
