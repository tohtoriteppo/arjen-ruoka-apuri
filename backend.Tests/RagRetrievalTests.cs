using ArjenRuokaApuri.Api.Rag;

namespace ArjenRuokaApuri.Tests;

public sealed class RagRetrievalTests : IDisposable
{
    private readonly List<string> _tempDirectories = [];

    public void Dispose()
    {
        foreach (var dir in _tempDirectories)
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    private string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"arjen-rag-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        _tempDirectories.Add(path);
        return path;
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "docs", "corpus.md")))
            {
                return current.FullName;
            }
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Projektin juurihakemistoa (docs/corpus.md) ei löytynyt.");
    }

    private sealed class FakeRagEmbedder : IRagEmbedder
    {
        private readonly bool _throwOnEmbed;

        public FakeRagEmbedder(
            string modelName = "fake-embedder",
            int dimensions = 4,
            bool throwOnEmbed = false)
        {
            ModelName = modelName;
            Dimensions = dimensions;
            _throwOnEmbed = throwOnEmbed;
        }

        public string ModelName { get; }
        public int Dimensions { get; }
        public int DocumentCalls { get; private set; }
        public int QueryCalls { get; private set; }

        public Task<IReadOnlyList<float[]>> EmbedDocumentsAsync(
            IReadOnlyList<(string Title, string Text)> items,
            CancellationToken ct = default)
        {
            if (_throwOnEmbed)
            {
                throw new InvalidOperationException("Simuloitu embedding-virhe (429).");
            }

            DocumentCalls++;
            IReadOnlyList<float[]> vectors = items
                .Select(item => Encode($"{item.Title}\n{item.Text}"))
                .ToList();
            return Task.FromResult(vectors);
        }

        public Task<float[]> EmbedQueryAsync(string query, CancellationToken ct = default)
        {
            if (_throwOnEmbed)
            {
                throw new InvalidOperationException("Simuloitu embedding-virhe (429).");
            }

            QueryCalls++;
            return Task.FromResult(Encode(query));
        }

        private float[] Encode(string input)
        {
            var lower = input.ToLowerInvariant();
            var vector = new float[Dimensions];
            // Eri aihesuuntia deterministisesti testivektoriavaruuteen
            vector[0] = ContainsAny(lower, "jääkaap", "jäähdyt", "säilyy", "pakast", "sulat") ? 1f : 0.05f;
            vector[1] = ContainsAny(lower, "ruokakerma", "korvat", "tuorejuusto", "sipuli", "yrtit") ? 1f : 0.05f;
            vector[2] = ContainsAny(lower, "eräkokkaus", "annoksen", "ketjut", "suunnittel", "25 min") ? 1f : 0.05f;
            if (Dimensions > 3)
            {
                vector[3] = 0.05f;
            }
            return RagVectorMath.Normalize(vector);
        }

        private static bool ContainsAny(string text, params string[] terms) =>
            terms.Any(term => text.Contains(term, StringComparison.Ordinal));
    }

    [Fact]
    public void MarkdownChunker_PreservesHeadingPathsIdsOriginalTextAndMetadata()
    {
        const string markdown = """
            # Pääotsikko

            Johdantokappale ennen alaotsikoita.

            ## Säilyvyys

            Kypsennetty pasta säilyy 2–3 vuorokautta.

            ### Tarkennus

            Jäähdytä ruoka ensin.
            """;

        var chunks = MarkdownChunker.ChunkMarkdown(
            "testiopas.md",
            markdown,
            maxChars: 800,
            overlapChars: 200,
            owner: "Testiomistaja",
            readers: "household-2");

        Assert.Equal(3, chunks.Count);
        Assert.Equal("testiopas.md#0", chunks[0].ChunkId);
        Assert.Equal("testiopas.md", chunks[0].Document);
        Assert.Equal("Pääotsikko", chunks[0].Title);
        Assert.Equal("Johdantokappale ennen alaotsikoita.", chunks[0].Text);
        Assert.Equal("Testiomistaja", chunks[0].Owner);
        Assert.Equal("household-2", chunks[0].Readers);

        Assert.Equal("testiopas.md#1", chunks[1].ChunkId);
        Assert.Equal("Pääotsikko > Säilyvyys", chunks[1].Title);
        Assert.Equal("Kypsennetty pasta säilyy 2–3 vuorokautta.", chunks[1].Text);

        Assert.Equal("testiopas.md#2", chunks[2].ChunkId);
        Assert.Equal("Pääotsikko > Säilyvyys > Tarkennus", chunks[2].Title);
        Assert.Equal("Jäähdytä ruoka ensin.", chunks[2].Text);
    }

    [Fact]
    public void MarkdownChunker_AppliesOverlapSplitsOversizedParagraphsAndValidatesBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MarkdownChunker.ChunkMarkdown("a.md", "teksti", maxChars: 200, overlapChars: 200));

        const string markdown = """
            # Opas

            ## Osio

            Ensimmäinen lyhyt kappale.

            Toinen kappale on keskipitkä.

            Kolmas kappale ei mahdu samaan osaan enää.
            """;

        var chunks = MarkdownChunker.ChunkMarkdown(
            "overlap.md",
            markdown,
            maxChars: 75,
            overlapChars: 40);

        Assert.True(chunks.Count >= 2);
        Assert.Contains("Toinen kappale on keskipitkä.", chunks[0].Text);
        Assert.StartsWith("Toinen kappale on keskipitkä.", chunks[1].Text);

        const string oversized = """
            # Opas

            ## Pitkä

            Ensimmäinen virke tässä kappaleessa. Toinen virke tässä kappaleessa. Kolmas virke tässä kappaleessa.
            """;

        var splitChunks = MarkdownChunker.ChunkMarkdown("long.md", oversized, maxChars: 45, overlapChars: 10);
        Assert.True(splitChunks.Count >= 2);
        Assert.All(splitChunks, chunk => Assert.True(chunk.Text.Length <= 45));
    }

    [Fact]
    public void MarkdownChunker_RealKnowledgeGuidesProduceTwelveChunksContainingCorpusQuotes()
    {
        var repoRoot = FindRepoRoot();
        var docs = CorpusCatalogLoader.LoadFromCorpusFile(Path.Combine(repoRoot, "docs", "corpus.md"));
        var allChunks = docs
            .SelectMany(doc => MarkdownChunker.ChunkMarkdown(
                doc.Document,
                File.ReadAllText(doc.FilePath),
                maxChars: 800,
                overlapChars: 200,
                owner: doc.Owner,
                readers: doc.Readers))
            .ToList();

        Assert.Equal(12, allChunks.Count);
        Assert.Contains(allChunks, c =>
            c.Document == "sailyvyys-ja-pakastusopas.md" &&
            c.Title == "Kotikokin säilyvyys- ja pakastusopas > Jäähdytys ja jääkaappisäilytys" &&
            c.Text.Contains("Kypsennetty pasta-, riisi- ja kastikeruoka säilyy jääkaapissa +2–+5 °C:ssa tyypillisesti 2–3 vuorokautta."));
        Assert.Contains(allChunks, c =>
            c.Document == "havikki-ja-korvausopas.md" &&
            c.Text.Contains("2 dl ruokakermaa voi korvata arkikastikkeessa 1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja tai 150 g:lla tuorejuustoa ja tilkalla pastan keitinvettä."));
        Assert.Contains(allChunks, c =>
            c.Document == "arkiruoan-suunnitteluopas.md" &&
            c.Text.Contains("Avattu ruokakerma- tai tomaattimurskapurkki ja sipulipussi kannattaa suunnitella kahteen peräkkäiseen arkiruokaan 3 päivän sisällä"));
    }

    [Fact]
    public void CorpusCatalogLoader_LoadsRealCorpusAndRejectsMissingSourceFiles()
    {
        var repoRoot = FindRepoRoot();
        var docs = CorpusCatalogLoader.LoadFromCorpusFile(Path.Combine(repoRoot, "docs", "corpus.md"));

        Assert.Equal(3, docs.Count);
        Assert.All(docs, doc =>
        {
            Assert.True(File.Exists(doc.FilePath));
            Assert.True(doc.AllowExternalEmbedding);
            Assert.False(string.IsNullOrWhiteSpace(doc.Owner));
            Assert.False(string.IsNullOrWhiteSpace(doc.Readers));
        });

        var tempDir = CreateTempDirectory();
        var badCorpus = Path.Combine(tempDir, "corpus.md");
        File.WriteAllText(badCorpus, """
            | Lähde | Paikallinen tiedostopolku | Omistaja | Saako lähettää mallipalveluun | Päivitystiheys | Lukuoikeus |
            | --- | --- | --- | --- | --- | --- |
            | Puuttuva | [puuttuva.md](./knowledge/puuttuva.md) | Projekti | Kyllä | Harvoin | Paikallinen |
            """);

        Assert.Throws<FileNotFoundException>(() => CorpusCatalogLoader.LoadFromCorpusFile(badCorpus));
    }

    [Fact]
    public void SqliteVectorStore_StoresSearchesFiltersAndResetsOnModelChange()
    {
        var indexDir = CreateTempDirectory();
        var store = new SqliteVectorStore(indexDir, "fake-v1", dimensions: 4);

        var chunkA = new RagChunk("a.md#0", "a.md", "A > Otsikko", "Alkuperäinen teksti A", "Omistaja", "household-2");
        var chunkB = new RagChunk("b.md#0", "b.md", "B > Otsikko", "Alkuperäinen teksti B", "Omistaja", "admin-only");

        store.UpsertDocument("a.md", "hash-a", [chunkA], [RagVectorMath.Normalize([1f, 0f, 0f, 0f])]);
        store.UpsertDocument("b.md", "hash-b", [chunkB], [RagVectorMath.Normalize([0.7f, 0.7f, 0f, 0f])]);

        Assert.Equal(2, store.Count());
        var hashes = store.GetDocumentHashes();
        Assert.Equal("hash-a", hashes["a.md"]);

        var hits = store.Search(RagVectorMath.Normalize([1f, 0f, 0f, 0f]), topK: 4, minScore: 0.5);
        Assert.Equal(2, hits.Count);
        Assert.Equal("a.md#0", hits[0].Chunk.ChunkId);
        Assert.Equal("Alkuperäinen teksti A", hits[0].Chunk.Text);
        Assert.True(hits[0].Score > hits[1].Score);

        var restrictedHits = store.Search(
            RagVectorMath.Normalize([1f, 0f, 0f, 0f]),
            topK: 4,
            minScore: 0.5,
            requiredReader: "household-2");
        Assert.Single(restrictedHits);
        Assert.Equal("a.md#0", restrictedHits[0].Chunk.ChunkId);

        // Mallin vaihtuminen rakentaa kokoelman tyhjästä, jotta eri mallien vektoreita ei sekoiteta
        var storeV2 = new SqliteVectorStore(indexDir, "fake-v2", dimensions: 4);
        Assert.Equal(0, storeV2.Count());
    }

    [Fact]
    public async Task RagRetrievalService_HandlesIncrementalIndexingRemovalPermissionsAndFailures()
    {
        var tempDir = CreateTempDirectory();
        var indexDir = Path.Combine(tempDir, "index");
        var doc1Path = Path.Combine(tempDir, "opas1.md");
        var doc2Path = Path.Combine(tempDir, "opas2.md");

        File.WriteAllText(doc1Path, "# Opas 1\n\n## Pakastus\n\nPakastettava ruoka jaetaan rasioihin.");
        File.WriteAllText(doc2Path, "# Opas 2\n\n## Korvaaminen\n\n2 dl ruokakermaa korvataan maidolla.");

        var doc1 = new RagCorpusDocument("opas1.md", doc1Path, "Projekti", "household-2", AllowExternalEmbedding: true);
        var doc2 = new RagCorpusDocument("opas2.md", doc2Path, "Projekti", "household-2", AllowExternalEmbedding: true);

        var embedder = new FakeRagEmbedder();
        var store = new SqliteVectorStore(indexDir, embedder.ModelName, embedder.Dimensions);
        var service = new RagRetrievalService(store, embedder, new RagOptions(EmbeddingModel: embedder.ModelName, Dimensions: embedder.Dimensions));

        var first = await service.IndexDocumentsAsync([doc1, doc2]);
        Assert.Equal(new RagIndexStats(Added: 2, Updated: 0, Removed: 0, Unchanged: 0, TotalChunks: 2), first);

        var second = await service.IndexDocumentsAsync([doc1, doc2]);
        Assert.Equal(new RagIndexStats(Added: 0, Updated: 0, Removed: 0, Unchanged: 2, TotalChunks: 2), second);
        Assert.Equal(1, embedder.DocumentCalls);

        File.WriteAllText(doc1Path, "# Opas 1\n\n## Pakastus\n\nPakastettava ruoka jäähdytetään ennen pakastusta.");
        var third = await service.IndexDocumentsAsync([doc1]);
        Assert.Equal(new RagIndexStats(Added: 0, Updated: 1, Removed: 1, Unchanged: 0, TotalChunks: 1), third);

        var forbiddenDoc = doc2 with { AllowExternalEmbedding = false };
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.IndexDocumentsAsync([forbiddenDoc]));

        var failingEmbedder = new FakeRagEmbedder(throwOnEmbed: true);
        var failingService = new RagRetrievalService(
            new SqliteVectorStore(Path.Combine(tempDir, "fail-index"), failingEmbedder.ModelName, failingEmbedder.Dimensions),
            failingEmbedder,
            new RagOptions(EmbeddingModel: failingEmbedder.ModelName, Dimensions: failingEmbedder.Dimensions));
        await Assert.ThrowsAsync<InvalidOperationException>(() => failingService.IndexDocumentsAsync([doc1]));
    }

    [Fact]
    public async Task RagRetrievalService_SearchesRealKnowledgeGuidesWithFakeEmbedderAndRejectsEmptyQuery()
    {
        var repoRoot = FindRepoRoot();
        var docs = CorpusCatalogLoader.LoadFromCorpusFile(Path.Combine(repoRoot, "docs", "corpus.md"));
        var indexDir = CreateTempDirectory();
        var embedder = new FakeRagEmbedder();
        var store = new SqliteVectorStore(indexDir, embedder.ModelName, embedder.Dimensions);
        var service = new RagRetrievalService(
            store,
            embedder,
            new RagOptions(TopK: 4, MinScore: 0.60, EmbeddingModel: embedder.ModelName, Dimensions: embedder.Dimensions));

        await service.IndexDocumentsAsync(docs);

        await Assert.ThrowsAsync<ArgumentException>(() => service.SearchAsync("   "));

        var hits = await service.SearchAsync("Millä voin korvata ruokakermaa kastikkeessa?");
        Assert.NotEmpty(hits);
        Assert.Equal("havikki-ja-korvausopas.md", hits[0].Chunk.Document);
        Assert.Equal("Kotikokin hävikki- ja korvausopas > Maitotuotteiden ja ruokakerman korvaaminen", hits[0].Chunk.Title);
        Assert.False(string.IsNullOrWhiteSpace(hits[0].Chunk.ChunkId));
        Assert.True(hits[0].Score >= 0.60);
        Assert.Contains("2 dl ruokakermaa voi korvata", hits[0].Chunk.Text);
    }

    [Fact]
    public void DotEnvLoader_ReadsKeyIgnoringCommentsAndQuotesAndPrefersProcessEnv()
    {
        var tempDir = CreateTempDirectory();
        var envPath = Path.Combine(tempDir, ".env");
        File.WriteAllText(envPath, """
            # Kommenttirivi
            GEMINI_API_KEY="from-file-key"
            OTHER_KEY='single-quoted'
            """);

        var original = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        try
        {
            Environment.SetEnvironmentVariable("GEMINI_API_KEY", null);
            Assert.Equal("from-file-key", DotEnvLoader.ResolveValue("GEMINI_API_KEY", envPath));
            Assert.Equal("single-quoted", DotEnvLoader.ResolveValue("OTHER_KEY", envPath));

            Environment.SetEnvironmentVariable("GEMINI_API_KEY", "from-env-key");
            Assert.Equal("from-env-key", DotEnvLoader.ResolveValue("GEMINI_API_KEY", envPath));
        }
        finally
        {
            Environment.SetEnvironmentVariable("GEMINI_API_KEY", original);
        }
    }
}
