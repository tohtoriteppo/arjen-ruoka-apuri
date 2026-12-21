using ArjenRuokaApuri.Api.Rag;

namespace ArjenRuokaApuri.Tests;

public sealed class RagLifecycleAndEvalTests : IDisposable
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
        var path = Path.Combine(Path.GetTempPath(), $"arjen-rag-lifecycle-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        _tempDirectories.Add(path);
        return path;
    }

    private sealed class FakeRagEmbedder(bool throwOnEmbed = false) : IRagEmbedder
    {
        public string ModelName => "fake-lifecycle-embedder";
        public int Dimensions => 4;

        public Task<IReadOnlyList<float[]>> EmbedDocumentsAsync(
            IReadOnlyList<(string Title, string Text)> items,
            CancellationToken ct = default)
        {
            if (throwOnEmbed)
            {
                throw new InvalidOperationException("Simuloitu HTTP 429 -indeksointivirhe.");
            }

            IReadOnlyList<float[]> vectors = items
                .Select(i => Encode($"{i.Title}\n{i.Text}"))
                .ToList();
            return Task.FromResult(vectors);
        }

        public Task<float[]> EmbedQueryAsync(string query, CancellationToken ct = default)
        {
            if (throwOnEmbed)
            {
                throw new InvalidOperationException("Simuloitu HTTP 429 -kyselyvirhe.");
            }

            return Task.FromResult(Encode(query));
        }

        private static float[] Encode(string input)
        {
            var lower = input.ToLowerInvariant();
            var v = new float[4];
            v[0] = ContainsAny(lower, "säilyy", "jäähdyt", "jääkaap", "uusi ohje", "vanha ohje") ? 1f : 0.05f;
            v[1] = ContainsAny(lower, "ruokakerma", "korvat", "tuorejuusto") ? 1f : 0.05f;
            v[2] = ContainsAny(lower, "eräkokkaus", "ketjut", "annoksen", "poistettava") ? 1f : 0.05f;
            v[3] = ContainsAny(lower, "salainen", "kotitalous-b") ? 1f : 0.05f;
            return RagVectorMath.Normalize(v);
        }

        private static bool ContainsAny(string text, params string[] terms) =>
            terms.Any(term => text.Contains(term, StringComparison.Ordinal));
    }

    private sealed class FakeRagAnswerGenerator(Func<string, string, string> handler) : IRagAnswerGenerator
    {
        public string Mode => "mock";
        public string ModelName => "fake-eval-llm";
        public string? LastUserPrompt { get; private set; }

        public Task<string> GenerateAnswerAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
        {
            LastUserPrompt = userPrompt;
            return Task.FromResult(handler(systemPrompt, userPrompt));
        }
    }

    [Fact]
    public async Task Lifecycle_UpdatedDocumentReplacesOldChunksAndReturnsNewContent()
    {
        var tempDir = CreateTempDirectory();
        var indexDir = Path.Combine(tempDir, "test-index");
        var docPath = Path.Combine(tempDir, "opas.md");
        File.WriteAllText(docPath, "# Opas\n\n## Säilyvyys\n\nVanha ohje: pasta säilyy 1 päivän.");

        var doc = new RagCorpusDocument("opas.md", docPath, "Projekti", "household-2", true);
        var embedder = new FakeRagEmbedder();
        var store = new SqliteVectorStore(indexDir, embedder.ModelName, embedder.Dimensions, maxChars: 800, overlapChars: 200);
        var service = new RagRetrievalService(
            store,
            embedder,
            new RagOptions(MaxChars: 800, OverlapChars: 200, EmbeddingModel: embedder.ModelName, Dimensions: embedder.Dimensions));

        var first = await service.IndexDocumentsAsync([doc]);
        Assert.Equal(1, first.Added);
        Assert.Equal("ok", service.GetIndexStatus().Status);

        File.WriteAllText(docPath, "# Opas\n\n## Säilyvyys\n\nUusi ohje: pasta säilyy 2–3 vuorokautta.");
        var second = await service.IndexDocumentsAsync([doc]);
        Assert.Equal(1, second.Updated);
        Assert.Equal(1, second.TotalChunks);

        var hits = await service.SearchAsync("uusi ohje säilyvyys", topK: 4, minScore: 0.5);
        Assert.Single(hits);
        Assert.Contains("Uusi ohje: pasta säilyy 2–3 vuorokautta.", hits[0].Chunk.Text);
        Assert.DoesNotContain("Vanha ohje", hits[0].Chunk.Text);
    }

    [Fact]
    public async Task Lifecycle_RemovedDocumentNoLongerReturnedInSearch()
    {
        var tempDir = CreateTempDirectory();
        var indexDir = Path.Combine(tempDir, "test-index");
        var keepPath = Path.Combine(tempDir, "pidettava.md");
        var removePath = Path.Combine(tempDir, "poistettava.md");
        File.WriteAllText(keepPath, "# Pidettävä\n\n## Säilyvyys\n\nSäilyy jääkaapissa.");
        File.WriteAllText(removePath, "# Poistettava\n\n## Muu\n\nPoistettava sisältö ketjutus.");

        var keepDoc = new RagCorpusDocument("pidettava.md", keepPath, "Projekti", "household-2", true);
        var removeDoc = new RagCorpusDocument("poistettava.md", removePath, "Projekti", "household-2", true);
        var embedder = new FakeRagEmbedder();
        var store = new SqliteVectorStore(indexDir, embedder.ModelName, embedder.Dimensions);
        var service = new RagRetrievalService(
            store,
            embedder,
            new RagOptions(EmbeddingModel: embedder.ModelName, Dimensions: embedder.Dimensions));

        await service.IndexDocumentsAsync([keepDoc, removeDoc]);
        var afterRemoval = await service.IndexDocumentsAsync([keepDoc]);

        Assert.Equal(1, afterRemoval.Removed);
        Assert.Equal(1, afterRemoval.TotalChunks);

        var hits = await service.SearchAsync("poistettava sisältö", topK: 4, minScore: 0.0);
        Assert.DoesNotContain(hits, h => h.Chunk.Document == "poistettava.md");
    }

    [Fact]
    public void Lifecycle_ChunkerSettingsChangeResetsIndexCleanly()
    {
        var indexDir = CreateTempDirectory();
        var store1 = new SqliteVectorStore(indexDir, "fake-m", dimensions: 4, maxChars: 800, overlapChars: 200);
        store1.UpsertDocument(
            "a.md",
            "hash-a",
            [new RagChunk("a.md#0", "a.md", "Otsikko", "Teksti")],
            [RagVectorMath.Normalize([1f, 0f, 0f, 0f])]);
        Assert.Equal(1, store1.Count());

        var store2 = new SqliteVectorStore(indexDir, "fake-m", dimensions: 4, maxChars: 500, overlapChars: 100);
        Assert.Equal(0, store2.Count());
        var status = store2.GetIndexStatus();
        Assert.Equal(500, status.MaxChars);
        Assert.Equal(100, status.OverlapChars);
    }

    [Fact]
    public async Task Lifecycle_FailedIndexingMarksObservableErrorStateWithoutDeletingExistingData()
    {
        var tempDir = CreateTempDirectory();
        var indexDir = Path.Combine(tempDir, "test-index");
        var doc1Path = Path.Combine(tempDir, "doc1.md");
        var doc2Path = Path.Combine(tempDir, "doc2.md");
        File.WriteAllText(doc1Path, "# Doc 1\n\n## Säilyvyys\n\nSäilyy jääkaapissa.");
        File.WriteAllText(doc2Path, "# Doc 2\n\n## Korvaaminen\n\nRuokakerma korvataan maidolla.");

        var doc1 = new RagCorpusDocument("doc1.md", doc1Path, "Projekti", "household-2", true);
        var doc2 = new RagCorpusDocument("doc2.md", doc2Path, "Projekti", "household-2", true);

        var okEmbedder = new FakeRagEmbedder(throwOnEmbed: false);
        var store = new SqliteVectorStore(indexDir, okEmbedder.ModelName, okEmbedder.Dimensions);
        var okService = new RagRetrievalService(
            store,
            okEmbedder,
            new RagOptions(EmbeddingModel: okEmbedder.ModelName, Dimensions: okEmbedder.Dimensions));

        await okService.IndexDocumentsAsync([doc1, doc2]);
        Assert.Equal(2, store.Count());
        Assert.Equal("ok", okService.GetIndexStatus().Status);

        // Muutetaan doc1 ja poistetaan doc2 samalla kun embedder epäonnistuu
        File.WriteAllText(doc1Path, "# Doc 1\n\n## Säilyvyys\n\nUusi ohje säilyy 3 päivää.");
        var failingService = new RagRetrievalService(
            store,
            new FakeRagEmbedder(throwOnEmbed: true),
            new RagOptions(EmbeddingModel: okEmbedder.ModelName, Dimensions: okEmbedder.Dimensions));

        await Assert.ThrowsAsync<InvalidOperationException>(() => failingService.IndexDocumentsAsync([doc1]));

        var status = failingService.GetIndexStatus();
        Assert.Equal("failed", status.Status);
        Assert.False(string.IsNullOrWhiteSpace(status.LastError));
        // Vanha indeksi ei saa kadota puolittaiseen poistoon ennen embedding-kutsua
        Assert.Equal(2, store.Count());
        Assert.Contains("doc2.md", store.GetDocumentHashes().Keys);
    }

    [Fact]
    public async Task Permissions_UnauthorizedWorkspaceChunkNeverReachesAnswerPrompt()
    {
        var tempDir = CreateTempDirectory();
        var docAPath = Path.Combine(tempDir, "a.md");
        var docBPath = Path.Combine(tempDir, "b.md");
        File.WriteAllText(docAPath, "# Opas A\n\n## Säilyvyys\n\nSallittu ohje jääkaappisäilytys.");
        File.WriteAllText(docBPath, "# Opas B\n\n## Salainen\n\nSalainen kotitalous-b reseptisalaisuus jääkaappisäilytys.");

        var docA = new RagCorpusDocument("a.md", docAPath, "A", "workspace-a", true);
        var docB = new RagCorpusDocument("b.md", docBPath, "B", "workspace-b", true);

        var embedder = new FakeRagEmbedder();
        var store = new SqliteVectorStore(Path.Combine(tempDir, "perm-index"), embedder.ModelName, embedder.Dimensions);
        var retriever = new RagRetrievalService(
            store,
            embedder,
            new RagOptions(EmbeddingModel: embedder.ModelName, Dimensions: embedder.Dimensions));
        await retriever.IndexDocumentsAsync([docA, docB]);

        var generator = new FakeRagAnswerGenerator((_, _) => "Säilyy jääkaapissa [1].");
        var answerService = new RagAnswerService(retriever, generator);

        var response = await answerService.AskAsync(
            "jääkaappisäilytys salainen",
            topK: 4,
            minScore: 0.0,
            requiredReader: "workspace-a");

        Assert.NotNull(generator.LastUserPrompt);
        Assert.Contains("Sallittu ohje", generator.LastUserPrompt);
        Assert.DoesNotContain("reseptisalaisuus", generator.LastUserPrompt);
        Assert.All(response.Sources, s => Assert.Equal("a.md", s.Document));
    }

    [Fact]
    public async Task Evaluation_ComputesHitAtKRecallAtKAndSeparatesUnanswerableQuestions()
    {
        var hitQ1 = new RagSearchHit(
            new RagChunk("s1#1", "sailyvyys-ja-pakastusopas.md", "Opas > Jäähdytys ja jääkaappisäilytys", "2–3 vuorokautta"),
            0.86);
        var hitQ2 = new RagSearchHit(
            new RagChunk("h1#1", "havikki-ja-korvausopas.md", "Opas > Maitotuotteiden ja ruokakerman korvaaminen", "1,5 dl maitoa"),
            0.84);
        var hitQ3a = new RagSearchHit(
            new RagChunk("a1#1", "arkiruoan-suunnitteluopas.md", "Opas > Kahden hengen eräkokkaus", "2+2 annosta"),
            0.81);
        var hitQ3b = new RagSearchHit(
            new RagChunk("a1#2", "arkiruoan-suunnitteluopas.md", "Opas > Perusainesten ketjuttaminen 2–3 päivälle", "3 päivän sisällä"),
            0.82);

        var retriever = new TestRetriever(q =>
        {
            if (q.Contains("pasta- tai kastikeruoka")) return [hitQ1];
            if (q.Contains("2 dl ruokakermaa")) return [hitQ2];
            if (q.Contains("4 annoksen resepti")) return [hitQ3b, hitQ3a];
            if (q.Contains("kilokaloria")) return [hitQ2]; // Liittyvä mutta riittämätön katkelma
            return [];
        });
        var generator = new FakeRagAnswerGenerator((_, _) => RagGroundingRules.NotFoundReply);
        var answerService = new RagAnswerService(retriever, generator);

        var report = await RagEvaluationService.EvaluateAsync(
            retriever,
            RagEvaluationService.DefaultCorpusCases,
            topK: 4,
            minScore: 0.65,
            answerService: answerService);

        Assert.Equal(3, report.HitNumerator);
        Assert.Equal(3, report.HitDenominator);
        Assert.Equal(4, report.RecallNumerator);
        Assert.Equal(4, report.RecallDenominator);
        Assert.Equal(2, report.UnanswerablePassed);
        Assert.Equal(2, report.UnanswerableTotal);
        Assert.True(report.IncludesGenerationCheck);
    }

    private sealed class TestRetriever(Func<string, IReadOnlyList<RagSearchHit>> handler) : IRagRetriever
    {
        public Task<IReadOnlyList<RagSearchHit>> SearchAsync(
            string query,
            int? topK = null,
            double? minScore = null,
            string? requiredReader = null,
            CancellationToken ct = default) =>
            Task.FromResult(handler(query));
    }
}
