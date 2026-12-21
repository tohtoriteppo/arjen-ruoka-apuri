using System.Globalization;

namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Paikallinen komentorivikäyttöliittymä RAG-pilkkomiseen, indeksointiin ja top-k-hakuun.
/// </summary>
public static class RagCliRunner
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        var subcommand = args[0].ToLowerInvariant();
        var options = ParseOptions(args[1..], out var positional);

        var corpusPath = ResolveRepoRelativePath(options.GetValueOrDefault("corpus", "docs/corpus.md"), mustExist: true);
        var indexDir = ResolveRepoRelativePath(options.GetValueOrDefault("index-dir", "backend/Data/rag-index"), mustExist: false);

        var maxChars = int.TryParse(options.GetValueOrDefault("max-chars"), out var parsedMax) ? parsedMax : 800;
        var overlap = int.TryParse(options.GetValueOrDefault("overlap"), out var parsedOverlap) ? parsedOverlap : 200;
        var topK = int.TryParse(options.GetValueOrDefault("top-k"), out var parsedTopK) ? parsedTopK : 4;
        var minScore = double.TryParse(
            options.GetValueOrDefault("min-score"),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var parsedMinScore)
            ? parsedMinScore
            : 0.65;

        var modelName = DotEnvLoader.ResolveValue("GEMINI_EMBEDDING_MODEL") ?? "gemini-embedding-2-preview";
        var ragOptions = new RagOptions(
            MaxChars: maxChars,
            OverlapChars: overlap,
            TopK: topK,
            MinScore: minScore,
            EmbeddingModel: modelName,
            Dimensions: 768);

        switch (subcommand)
        {
            case "chunks":
            {
                var docs = CorpusCatalogLoader.LoadFromCorpusFile(corpusPath);
                var totalChunks = 0;
                foreach (var doc in docs)
                {
                    var text = await File.ReadAllTextAsync(doc.FilePath);
                    var chunks = MarkdownChunker.ChunkMarkdown(
                        doc.Document,
                        text,
                        ragOptions.MaxChars,
                        ragOptions.OverlapChars,
                        doc.Owner,
                        doc.Readers);
                    totalChunks += chunks.Count;
                    foreach (var chunk in chunks)
                    {
                        Console.WriteLine($"[{chunk.ChunkId}] {chunk.Text.Length} merkkiä — {chunk.Title}");
                        Console.WriteLine($"  Lähde: {chunk.Document} | Omistaja: {chunk.Owner} | Lukuoikeus: {chunk.Readers}");
                        Console.WriteLine($"  Teksti: {chunk.Text}");
                        Console.WriteLine();
                    }
                }

                Console.WriteLine($"Yhteensä {docs.Count} dokumenttia, {totalChunks} katkelmaa (0 EUR, ei API-kutsuja).");
                return 0;
            }

            case "index":
            {
                var apiKey = DotEnvLoader.ResolveValue("GEMINI_API_KEY");
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    Console.Error.WriteLine("Virhe: GEMINI_API_KEY puuttuu ympäristömuuttujista ja .env-tiedostosta.");
                    return 1;
                }

                var docs = CorpusCatalogLoader.LoadFromCorpusFile(corpusPath);
                var store = new SqliteVectorStore(indexDir, ragOptions.EmbeddingModel, ragOptions.Dimensions, ragOptions.MaxChars, ragOptions.OverlapChars);
                var embedder = new GeminiRagEmbedder(apiKey, ragOptions.EmbeddingModel, ragOptions.Dimensions);
                var service = new RagRetrievalService(store, embedder, ragOptions);

                var stats = await service.IndexDocumentsAsync(docs, requireExternalEmbeddingPermission: true);
                var status = service.GetIndexStatus();
                Console.WriteLine(
                    $"Indeksointi valmis ({ragOptions.EmbeddingModel}, tila={status.Status}): +{stats.Added} lisätty, ~{stats.Updated} päivitetty, -{stats.Removed} poistettu, ={stats.Unchanged} ennallaan (yhteensä {stats.TotalChunks} katkelmaa hakemistossa {indexDir}).");
                return 0;
            }

            case "search":
            {
                if (positional.Count == 0 || string.IsNullOrWhiteSpace(positional[0]))
                {
                    Console.Error.WriteLine("Virhe: anna hakukysymys argumenttina, esim. rag search \"kysymys\".");
                    return 1;
                }

                var apiKey = DotEnvLoader.ResolveValue("GEMINI_API_KEY");
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    Console.Error.WriteLine("Virhe: GEMINI_API_KEY puuttuu ympäristömuuttujista ja .env-tiedostosta.");
                    return 1;
                }

                var query = string.Join(' ', positional);
                var store = new SqliteVectorStore(indexDir, ragOptions.EmbeddingModel, ragOptions.Dimensions, ragOptions.MaxChars, ragOptions.OverlapChars);
                var embedder = new GeminiRagEmbedder(apiKey, ragOptions.EmbeddingModel, ragOptions.Dimensions);
                var service = new RagRetrievalService(store, embedder, ragOptions);

                var hits = await service.SearchAsync(query, ragOptions.TopK, ragOptions.MinScore);
                if (hits.Count == 0)
                {
                    Console.WriteLine($"Ei osumia (min_score={ragOptions.MinScore.ToString("F3", CultureInfo.InvariantCulture)}, top_k={ragOptions.TopK}).");
                    return 0;
                }

                for (var i = 0; i < hits.Count; i++)
                {
                    var hit = hits[i];
                    Console.WriteLine($"[{i + 1}] score={hit.Score.ToString("F4", CultureInfo.InvariantCulture)} | {hit.Chunk.ChunkId} | {hit.Chunk.Document} — {hit.Chunk.Title}");
                    Console.WriteLine($"    Omistaja: {hit.Chunk.Owner} | Lukuoikeus: {hit.Chunk.Readers}");
                    Console.WriteLine($"    Teksti: {hit.Chunk.Text}");
                    Console.WriteLine();
                }

                return 0;
            }

            case "ask":
            {
                if (positional.Count == 0 || string.IsNullOrWhiteSpace(positional[0]))
                {
                    Console.Error.WriteLine("Virhe: anna kysymys argumenttina, esim. rag ask \"kysymys\".");
                    return 1;
                }

                var apiKey = DotEnvLoader.ResolveValue("GEMINI_API_KEY");
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    Console.Error.WriteLine("Virhe: GEMINI_API_KEY puuttuu ympäristömuuttujista ja .env-tiedostosta.");
                    return 1;
                }

                var query = string.Join(' ', positional);
                var generationModel = DotEnvLoader.ResolveValue("GEMINI_GENERATION_MODEL") ?? "gemini-3.5-flash-lite";
                var store = new SqliteVectorStore(indexDir, ragOptions.EmbeddingModel, ragOptions.Dimensions, ragOptions.MaxChars, ragOptions.OverlapChars);
                var embedder = new GeminiRagEmbedder(apiKey, ragOptions.EmbeddingModel, ragOptions.Dimensions);
                var retriever = new RagRetrievalService(store, embedder, ragOptions);
                var generator = new GeminiRagAnswerGenerator(apiKey, generationModel);
                var answerService = new RagAnswerService(retriever, generator);

                var response = await answerService.AskAsync(query, ragOptions.TopK, ragOptions.MinScore);
                Console.WriteLine($"Kysymys: {response.Question}");
                Console.WriteLine($"Vastaus ({response.Model}): {response.Answer}");
                Console.WriteLine($"Perustettu lähteisiin: {(response.Grounded ? "kyllä" : "ei")}");
                if (response.InvalidCitations.Count > 0)
                {
                    Console.WriteLine($"Virheelliset viitenumerot: {string.Join(", ", response.InvalidCitations)}");
                }

                if (response.Sources.Count > 0)
                {
                    Console.WriteLine("Lähteet:");
                    foreach (var source in response.Sources)
                    {
                        var marker = source.Cited ? "*" : " ";
                        Console.WriteLine($"  {marker}[{source.Number}] score={source.Score.ToString("F4", CultureInfo.InvariantCulture)} | {source.ChunkId} | {source.Document} — {source.Title}");
                        Console.WriteLine($"       {source.Text}");
                    }
                }

                return 0;
            }

            case "eval":
            {
                var apiKey = DotEnvLoader.ResolveValue("GEMINI_API_KEY");
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    Console.Error.WriteLine("Virhe: GEMINI_API_KEY puuttuu ympäristömuuttujista ja .env-tiedostosta.");
                    return 1;
                }

                var retrievalOnly = args.Any(a => string.Equals(a, "--retrieval-only", StringComparison.OrdinalIgnoreCase));
                var generationModel = DotEnvLoader.ResolveValue("GEMINI_GENERATION_MODEL") ?? "gemini-3.5-flash-lite";
                var store = new SqliteVectorStore(indexDir, ragOptions.EmbeddingModel, ragOptions.Dimensions, ragOptions.MaxChars, ragOptions.OverlapChars);
                var embedder = new GeminiRagEmbedder(apiKey, ragOptions.EmbeddingModel, ragOptions.Dimensions);
                var retriever = new RagRetrievalService(store, embedder, ragOptions);
                IRagAnswerService? answerService = retrievalOnly
                    ? null
                    : new RagAnswerService(retriever, new GeminiRagAnswerGenerator(apiKey, generationModel));

                var report = await RagEvaluationService.EvaluateAsync(
                    retriever,
                    RagEvaluationService.DefaultCorpusCases,
                    ragOptions.TopK,
                    ragOptions.MinScore,
                    answerService);

                Console.WriteLine($"Arviointi (top_k={report.TopK}, min_score={report.MinScore.ToString("F2", CultureInfo.InvariantCulture)}, generointi={(report.IncludesGenerationCheck ? generationModel : "ohitettu")}):");
                Console.WriteLine($"  hit@{report.TopK}: {report.HitNumerator}/{report.HitDenominator}");
                Console.WriteLine($"  recall@{report.TopK}: {report.RecallNumerator}/{report.RecallDenominator}");
                Console.WriteLine(report.IncludesGenerationCheck
                    ? $"  vastaamattomat (Q4–Q5 kieltäytyminen): {report.UnanswerablePassed}/{report.UnanswerableTotal}"
                    : $"  vastaamattomat (Q4–Q5): vain haku tarkistettu ({report.UnanswerableTotal} kpl)");

                foreach (var item in report.Results)
                {
                    var scoreText = item.TopScore.HasValue
                        ? item.TopScore.Value.ToString("F4", CultureInfo.InvariantCulture)
                        : "—";
                    if (item.Answerable)
                    {
                        Console.WriteLine($"  {item.Id}: hit={(item.Hit ? "kyllä" : "ei")} ({item.FoundExpectedCount}/{item.ExpectedCount} odotettua), top={scoreText} ({item.TopChunkId ?? "—"})");
                    }
                    else
                    {
                        var refusalText = item.RefusedCorrectly.HasValue
                            ? (item.RefusedCorrectly.Value ? "kieltäytyi" : "EI kieltäytynyt")
                            : "ei generointitarkistusta";
                        Console.WriteLine($"  {item.Id}: vastaamaton | osumia={item.RetrievedCount}, top={scoreText} ({item.TopChunkId ?? "—"}) | {refusalText}");
                    }
                }

                return 0;
            }

            default:
                PrintUsage();
                return 1;
        }
    }

    private static Dictionary<string, string> ParseOptions(string[] args, out List<string> positional)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        positional = [];

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg.StartsWith("--", StringComparison.Ordinal) && i + 1 < args.Length)
            {
                map[arg[2..]] = args[++i];
            }
            else
            {
                positional.Add(arg);
            }
        }

        return map;
    }

    private static string ResolveRepoRelativePath(string path, bool mustExist)
    {
        if (Path.IsPathRooted(path))
        {
            return path;
        }

        var fromCwd = Path.GetFullPath(path);
        if (mustExist && File.Exists(fromCwd))
        {
            return fromCwd;
        }

        var repoRoot = FindRepoRoot();
        if (repoRoot is not null)
        {
            return Path.GetFullPath(Path.Combine(repoRoot, path));
        }

        return fromCwd;
    }

    private static string? FindRepoRoot()
    {
        foreach (var startDir in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var current = new DirectoryInfo(startDir);
            while (current is not null)
            {
                if (File.Exists(Path.Combine(current.FullName, "docs", "corpus.md")))
                {
                    return current.FullName;
                }
                current = current.Parent;
            }
        }

        return null;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Käyttö:");
        Console.WriteLine("  rag chunks [--corpus docs/corpus.md] [--max-chars 800] [--overlap 200]");
        Console.WriteLine("  rag index [--corpus docs/corpus.md] [--index-dir backend/Data/rag-index]");
        Console.WriteLine("  rag search \"<kysymys>\" [--index-dir backend/Data/rag-index] [--top-k 4] [--min-score 0.65]");
        Console.WriteLine("  rag ask \"<kysymys>\" [--index-dir backend/Data/rag-index] [--top-k 4] [--min-score 0.65]");
        Console.WriteLine("  rag eval [--index-dir backend/Data/rag-index] [--top-k 4] [--min-score 0.65] [--retrieval-only]");
    }
}
