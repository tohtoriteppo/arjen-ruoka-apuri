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

            case "eval-run":
            {
                var casesPath = ResolveRepoRelativePath(options.GetValueOrDefault("cases", "evals/cases.jsonl"), mustExist: true);
                var outputDir = ResolveRepoRelativePath(options.GetValueOrDefault("output-dir", "evals/results"), mustExist: false);
                var split = options.GetValueOrDefault("split", "development");
                var mode = options.GetValueOrDefault("mode", "mock").ToLowerInvariant();
                var repeats = int.TryParse(options.GetValueOrDefault("repeats"), out var parsedRepeats) ? parsedRepeats : 1;
                int? limit = int.TryParse(options.GetValueOrDefault("limit"), out var parsedLimit) ? parsedLimit : null;
                var promptVersion = options.GetValueOrDefault("prompt-version", "rag-prompt-v1");
                var caseSetVersion = options.GetValueOrDefault("case-set-version", "evals-v1");
                var gitRevision = options.GetValueOrDefault("git-revision", TryGetGitRevision());
                var generationModel = options.GetValueOrDefault("model")
                    ?? DotEnvLoader.ResolveValue("GEMINI_GENERATION_MODEL")
                    ?? "gemini-3.5-flash-lite";

                IRagEmbedder embedder;
                IRagAnswerGenerator generator;
                var requireExternalPermission = false;

                if (mode == "live")
                {
                    var apiKey = DotEnvLoader.ResolveValue("GEMINI_API_KEY");
                    if (string.IsNullOrWhiteSpace(apiKey))
                    {
                        Console.Error.WriteLine("Virhe: GEMINI_API_KEY puuttuu ympäristömuuttujista ja .env-tiedostosta.");
                        return 1;
                    }

                    embedder = new GeminiRagEmbedder(apiKey, ragOptions.EmbeddingModel, ragOptions.Dimensions);
                    generator = new GeminiRagAnswerGenerator(apiKey, generationModel);
                    requireExternalPermission = true;
                }
                else if (mode == "mock")
                {
                    embedder = new DeterministicMockRagEmbedder(ragOptions.Dimensions);
                    generator = new DeterministicMockRagGenerator();
                }
                else
                {
                    Console.Error.WriteLine($"Virhe: tuntematon --mode '{mode}' (sallitut: mock, live).");
                    return 1;
                }

                var runOptions = new EvalRunOptions(
                    CasesPath: casesPath,
                    OutputDirectory: outputDir,
                    Split: split,
                    Limit: limit,
                    Repeats: repeats,
                    Mode: mode,
                    PromptVersion: promptVersion,
                    CaseSetVersion: caseSetVersion,
                    GitRevision: gitRevision,
                    TopK: ragOptions.TopK,
                    MinScore: ragOptions.MinScore,
                    MaxChars: ragOptions.MaxChars,
                    OverlapChars: ragOptions.OverlapChars,
                    Dimensions: ragOptions.Dimensions,
                    RequireExternalPermission: requireExternalPermission);

                var summary = await RagEvalHarness.RunAsync(
                    runOptions,
                    embedder,
                    generator,
                    p => ResolveRepoRelativePath(p, mustExist: true));

                Console.WriteLine($"Eval-ajo valmis ({summary.RunId}, mode={summary.Mode}, model={summary.Model}, split={summary.Split}):");
                Console.WriteLine($"  Tiedosto: {summary.OutputPath}");
                Console.WriteLine($"  passed={summary.PassedCount}, failed={summary.FailedCount}, error={summary.ErrorCount}, ungraded={summary.UngradedCount}, not_run={summary.NotRunCount}, blocking_failed={summary.BlockingFailedCount}");
                foreach (var record in summary.Records)
                {
                    Console.WriteLine($"  {record.CaseId} (toisto {record.Repeat}): {record.Status} | grounded={record.Grounded?.ToString() ?? "—"} | gen={record.GeneratorCalls} | {record.LatencyMs} ms");
                    foreach (var failure in record.Failures)
                    {
                        Console.WriteLine($"    - {failure}");
                    }
                }

                return 0;
            }

            case "eval-init-labels":
            {
                if (!options.TryGetValue("run", out var runArg) || string.IsNullOrWhiteSpace(runArg))
                {
                    Console.Error.WriteLine("Virhe: anna --run <run.jsonl>.");
                    return 1;
                }

                var runPath = ResolveRepoRelativePath(runArg, mustExist: true);
                var labelsPath = ResolveRepoRelativePath(options.GetValueOrDefault("output", "evals/human-labels.jsonl"), mustExist: false);
                var rows = RagEvalGrader.SyncHumanLabelsFile(runPath, labelsPath);
                Console.WriteLine($"Ihmisarviotiedosto päivitetty: {labelsPath} ({rows.Count} riviä; olemassa olevat merkinnät säilytetty).");
                return 0;
            }

            case "eval-judge":
            {
                if (!options.TryGetValue("run", out var runArg) || string.IsNullOrWhiteSpace(runArg))
                {
                    Console.Error.WriteLine("Virhe: anna --run <run.jsonl>.");
                    return 1;
                }

                var runPath = ResolveRepoRelativePath(runArg, mustExist: true);
                var casesPath = options.TryGetValue("cases", out var casesArg)
                    ? ResolveRepoRelativePath(casesArg, mustExist: true)
                    : ResolveRepoRelativePath("evals/cases.jsonl", mustExist: false);
                var outputPath = options.TryGetValue("output", out var outArg)
                    ? ResolveRepoRelativePath(outArg, mustExist: false)
                    : null;
                var mode = options.GetValueOrDefault("mode", "mock").ToLowerInvariant();
                var judgeModelName = options.GetValueOrDefault("model")
                    ?? DotEnvLoader.ResolveValue("GEMINI_GENERATION_MODEL")
                    ?? "gemini-3.5-flash-lite";

                IRagAnswerGenerator judgeGenerator;
                if (mode == "live")
                {
                    var apiKey = DotEnvLoader.ResolveValue("GEMINI_API_KEY");
                    if (string.IsNullOrWhiteSpace(apiKey))
                    {
                        Console.Error.WriteLine("Virhe: GEMINI_API_KEY puuttuu ympäristömuuttujista ja .env-tiedostosta.");
                        return 1;
                    }

                    judgeGenerator = new GeminiRagAnswerGenerator(apiKey, judgeModelName);
                }
                else if (mode == "mock")
                {
                    judgeGenerator = new DeterministicMockJudgeGenerator();
                }
                else
                {
                    Console.Error.WriteLine($"Virhe: tuntematon --mode '{mode}' (sallitut: mock, live).");
                    return 1;
                }

                var summary = await RagEvalGrader.JudgeRunAsync(runPath, casesPath, judgeGenerator, outputPath);
                Console.WriteLine($"AI-arviointi valmis ({summary.RunId}, mode={mode}, model={summary.Model}):");
                Console.WriteLine($"  Tiedosto: {summary.OutputPath}");
                Console.WriteLine($"  graded={summary.GradedCount}, grader_error={summary.GraderErrorCount} (yhteensä {summary.TotalRecords})");
                foreach (var j in summary.Records)
                {
                    Console.WriteLine($"  {j.CaseId} (toisto {j.Repeat}): {j.Status} | overall_pass={j.OverallPass?.ToString() ?? "—"} | {j.LatencyMs} ms");
                    if (!string.IsNullOrWhiteSpace(j.Error))
                    {
                        Console.WriteLine($"    - {j.Error}");
                    }
                }

                return 0;
            }

            case "eval-compare-labels":
            {
                if (!options.TryGetValue("judgements", out var judgementsArg) || string.IsNullOrWhiteSpace(judgementsArg))
                {
                    Console.Error.WriteLine("Virhe: anna --judgements <judgements.jsonl>.");
                    return 1;
                }

                var labelsPath = ResolveRepoRelativePath(options.GetValueOrDefault("labels", "evals/human-labels.jsonl"), mustExist: true);
                var judgementsPath = ResolveRepoRelativePath(judgementsArg, mustExist: true);
                var report = RagEvalGrader.CompareHumanAndJudge(labelsPath, judgementsPath);

                Console.WriteLine($"Ihmisen ja AI-arvioijan vertailu:");
                Console.WriteLine($"  Yhtäpitävyys: {report.AgreedCount}/{report.ComparedCount}");
                Console.WriteLine($"  Erimielisyydet: {report.DisagreementCount}");
                Console.WriteLine($"  Malli hyväksyi, ihminen hylkäsi: {report.JudgePassedHumanRejected.Count}");
                Console.WriteLine($"  Puuttuva ihmisarvio: {report.MissingHumanCount}, puuttuva malliarvio: {report.MissingJudgeCount}, arvioijan virheet: {report.GraderErrorCount}");
                foreach (var diff in report.Disagreements)
                {
                    Console.WriteLine($"  - {diff.CaseId} (toisto {diff.Repeat}): ihminen={diff.HumanPass}, malli={diff.JudgePass} | {diff.HumanNotes}");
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

    private static string TryGetGitRevision()
    {
        try
        {
            var repoRoot = FindRepoRoot();
            if (repoRoot is null)
            {
                return "unknown";
            }

            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "rev-parse --short HEAD",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (process is null)
            {
                return "unknown";
            }

            var output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit(3000);
            return process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output) ? output : "unknown";
        }
        catch
        {
            return "unknown";
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Käyttö:");
        Console.WriteLine("  rag chunks [--corpus docs/corpus.md] [--max-chars 800] [--overlap 200]");
        Console.WriteLine("  rag index [--corpus docs/corpus.md] [--index-dir backend/Data/rag-index]");
        Console.WriteLine("  rag search \"<kysymys>\" [--index-dir backend/Data/rag-index] [--top-k 4] [--min-score 0.65]");
        Console.WriteLine("  rag ask \"<kysymys>\" [--index-dir backend/Data/rag-index] [--top-k 4] [--min-score 0.65]");
        Console.WriteLine("  rag eval [--index-dir backend/Data/rag-index] [--top-k 4] [--min-score 0.65] [--retrieval-only]");
        Console.WriteLine("  rag eval-run [--cases evals/cases.jsonl] [--output-dir evals/results] [--split development|holdout] [--limit N] [--repeats K] [--mode mock|live] [--model <nimi>] [--prompt-version <ver>] [--top-k 4] [--min-score 0.65]");
        Console.WriteLine("  rag eval-init-labels --run <run.jsonl> [--output evals/human-labels.jsonl]");
        Console.WriteLine("  rag eval-judge --run <run.jsonl> [--cases evals/cases.jsonl] [--mode mock|live] [--model <nimi>] [--output <path>]");
        Console.WriteLine("  rag eval-compare-labels [--labels evals/human-labels.jsonl] --judgements <judgements.jsonl>");
    }
}
