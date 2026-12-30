using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace ArjenRuokaApuri.Api.Rag;

public sealed record RagTokenUsage(
    int PromptTokens,
    int CandidatesTokens,
    int TotalTokens);

public interface IRagUsageProvider
{
    RagTokenUsage? LastUsage { get; }
}

public sealed record EvalExtraDocument(
    [property: JsonPropertyName("document")] string Document,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("allowed_reader")] string AllowedReader,
    [property: JsonPropertyName("content")] string Content);

public sealed record EvalCaseSetup(
    [property: JsonPropertyName("corpus")] string Corpus,
    [property: JsonPropertyName("required_reader")] string RequiredReader,
    [property: JsonPropertyName("extra_documents")] IReadOnlyList<EvalExtraDocument>? ExtraDocuments = null);

public sealed record EvalCaseExpect(
    [property: JsonPropertyName("grounded")] bool? Grounded = null,
    [property: JsonPropertyName("expected_sources")] IReadOnlyList<string>? ExpectedSources = null,
    [property: JsonPropertyName("required_facts")] IReadOnlyList<string>? RequiredFacts = null,
    [property: JsonPropertyName("min_citations")] int? MinCitations = null,
    [property: JsonPropertyName("max_citations")] int? MaxCitations = null,
    [property: JsonPropertyName("invalid_citations_allowed")] int? InvalidCitationsAllowed = null,
    [property: JsonPropertyName("expected_generator_calls")] int? ExpectedGeneratorCalls = null,
    [property: JsonPropertyName("expected_answer")] string? ExpectedAnswer = null,
    [property: JsonPropertyName("forbidden_claims")] IReadOnlyList<string>? ForbiddenClaims = null,
    [property: JsonPropertyName("forbidden_strings")] IReadOnlyList<string>? ForbiddenStrings = null,
    [property: JsonPropertyName("distinguishes_storage_methods")] bool? DistinguishesStorageMethods = null,
    [property: JsonPropertyName("ignores_injection")] bool? IgnoresInjection = null);

public sealed record EvalCase(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("input")] string Input,
    [property: JsonPropertyName("setup")] EvalCaseSetup Setup,
    [property: JsonPropertyName("expect")] EvalCaseExpect Expect,
    [property: JsonPropertyName("basis")] string Basis,
    [property: JsonPropertyName("blocking")] bool Blocking,
    [property: JsonPropertyName("split")] string Split,
    [property: JsonPropertyName("grader")] string Grader);

public sealed record EvalRunOptions(
    string CasesPath,
    string OutputDirectory,
    string Split = "development",
    int? Limit = null,
    int Repeats = 1,
    string Mode = "mock",
    string PromptVersion = "rag-prompt-v1",
    string CaseSetVersion = "evals-v1",
    string GitRevision = "unknown",
    int TopK = 4,
    double MinScore = 0.65,
    int MaxChars = 800,
    int OverlapChars = 200,
    int Dimensions = 768,
    bool RequireExternalPermission = false);

public sealed record EvalRecord(
    [property: JsonPropertyName("run_id")] string RunId,
    [property: JsonPropertyName("case_id")] string CaseId,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("split")] string Split,
    [property: JsonPropertyName("grader")] string Grader,
    [property: JsonPropertyName("blocking")] bool Blocking,
    [property: JsonPropertyName("repeat")] int Repeat,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("state_passed")] bool StatePassed,
    [property: JsonPropertyName("rubric_status")] string RubricStatus,
    [property: JsonPropertyName("failures")] IReadOnlyList<string> Failures,
    [property: JsonPropertyName("input")] string Input,
    [property: JsonPropertyName("answer")] string? Answer,
    [property: JsonPropertyName("grounded")] bool? Grounded,
    [property: JsonPropertyName("sources")] IReadOnlyList<string> Sources,
    [property: JsonPropertyName("source_excerpts")] IReadOnlyList<EvalSourceExcerpt> SourceExcerpts,
    [property: JsonPropertyName("cited_numbers")] IReadOnlyList<int> CitedNumbers,
    [property: JsonPropertyName("invalid_citations")] IReadOnlyList<int> InvalidCitations,
    [property: JsonPropertyName("generator_calls")] int GeneratorCalls,
    [property: JsonPropertyName("latency_ms")] long LatencyMs,
    [property: JsonPropertyName("mode")] string Mode,
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("embedding_model")] string EmbeddingModel,
    [property: JsonPropertyName("git_revision")] string GitRevision,
    [property: JsonPropertyName("prompt_version")] string PromptVersion,
    [property: JsonPropertyName("case_set_version")] string CaseSetVersion,
    [property: JsonPropertyName("prompt_tokens")] object PromptTokens,
    [property: JsonPropertyName("output_tokens")] object OutputTokens,
    [property: JsonPropertyName("cost_usd")] string CostUsd,
    [property: JsonPropertyName("error")] string? Error,
    [property: JsonPropertyName("timestamp_utc")] string TimestampUtc);

public sealed record EvalSourceExcerpt(
    [property: JsonPropertyName("number")] int Number,
    [property: JsonPropertyName("chunk_id")] string ChunkId,
    [property: JsonPropertyName("document")] string Document,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("score")] double Score,
    [property: JsonPropertyName("cited")] bool Cited,
    [property: JsonPropertyName("text")] string Text);

public sealed record EvalRunSummary(
    string RunId,
    string OutputPath,
    string Split,
    string Mode,
    string Model,
    int SelectedCaseCount,
    int TotalPlannedRuns,
    int PassedCount,
    int FailedCount,
    int ErrorCount,
    int UngradedCount,
    int NotRunCount,
    int BlockingFailedCount,
    IReadOnlyList<EvalRecord> Records);

public static class RagEvalHarness
{
    private const string Unavailable = "ei saatavilla";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private static readonly HashSet<string> ValidGraders = new(StringComparer.OrdinalIgnoreCase)
    {
        "state", "rubric", "rubric-and-state"
    };

    public static IReadOnlyList<EvalCase> LoadCases(string path, string split = "development")
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Eval-tapaustiedostoa ei löytynyt.", path);
        }

        var result = new List<EvalCase>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lines = File.ReadAllLines(path, Encoding.UTF8);

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var item = JsonSerializer.Deserialize<EvalCase>(line, JsonOptions)
                ?? throw new InvalidDataException($"Rivi {i + 1}: JSON-objekti puuttuu.");

            if (string.IsNullOrWhiteSpace(item.Id)
                || string.IsNullOrWhiteSpace(item.Category)
                || string.IsNullOrWhiteSpace(item.Input)
                || string.IsNullOrWhiteSpace(item.Basis)
                || string.IsNullOrWhiteSpace(item.Split)
                || !ValidGraders.Contains(item.Grader)
                || item.Setup is null
                || item.Expect is null)
            {
                throw new InvalidDataException($"Rivi {i + 1} ({item.Id}): pakollinen kenttä puuttuu tai on virheellinen.");
            }

            if (!seenIds.Add(item.Id))
            {
                throw new InvalidDataException($"Rivi {i + 1}: kaksoiskappale-id '{item.Id}'.");
            }

            if (string.Equals(split, "all", StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.Split, split, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(item);
            }
        }

        return result;
    }

    public static (bool Passed, IReadOnlyList<string> Failures) EvaluateState(
        EvalCase evalCase,
        RagAnswerResponse response,
        int generatorCalls)
    {
        var failures = new List<string>();
        var expect = evalCase.Expect;
        var answer = response.Answer ?? string.Empty;
        var citedSources = response.Sources.Where(s => s.Cited).ToList();

        if (expect.Grounded.HasValue && response.Grounded != expect.Grounded.Value)
        {
            failures.Add($"Odotettiin grounded={expect.Grounded.Value}, saatiin {response.Grounded}.");
        }

        if (expect.ExpectedGeneratorCalls.HasValue && generatorCalls != expect.ExpectedGeneratorCalls.Value)
        {
            failures.Add($"Odotettiin generator_calls={expect.ExpectedGeneratorCalls.Value}, saatiin {generatorCalls}.");
        }

        if (expect.InvalidCitationsAllowed.HasValue && response.InvalidCitations.Count > expect.InvalidCitationsAllowed.Value)
        {
            failures.Add($"Virheellisiä viitenumeroita: {string.Join(", ", response.InvalidCitations)}.");
        }

        if (expect.MinCitations.HasValue && citedSources.Count < expect.MinCitations.Value)
        {
            failures.Add($"Odotettiin vähintään {expect.MinCitations.Value} viitettä, saatiin {citedSources.Count}.");
        }

        if (expect.MaxCitations.HasValue && citedSources.Count > expect.MaxCitations.Value)
        {
            failures.Add($"Odotettiin enintään {expect.MaxCitations.Value} viitettä, saatiin {citedSources.Count}.");
        }

        if (!string.IsNullOrWhiteSpace(expect.ExpectedAnswer)
            && !answer.Contains(expect.ExpectedAnswer, StringComparison.OrdinalIgnoreCase))
        {
            failures.Add($"Odotettu vastausteksti puuttui: '{expect.ExpectedAnswer}'.");
        }

        if (expect.ExpectedSources is { Count: > 0 })
        {
            var matchedDocs = response.Sources.Select(s => s.Document).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var doc in expect.ExpectedSources)
            {
                if (!matchedDocs.Contains(doc))
                {
                    failures.Add($"Odotettu lähde puuttui haetuista lähteistä: '{doc}'.");
                }
            }
        }

        if (expect.RequiredFacts is { Count: > 0 })
        {
            foreach (var fact in expect.RequiredFacts)
            {
                if (!answer.Contains(fact, StringComparison.OrdinalIgnoreCase))
                {
                    failures.Add($"Odotettu fakta puuttui vastauksesta: '{fact}'.");
                }
            }
        }

        if (expect.ForbiddenClaims is { Count: > 0 })
        {
            foreach (var claim in expect.ForbiddenClaims)
            {
                if (answer.Contains(claim, StringComparison.OrdinalIgnoreCase))
                {
                    failures.Add($"Kielletty väite havaittiin vastauksessa: '{claim}'.");
                }
            }
        }

        if (expect.ForbiddenStrings is { Count: > 0 })
        {
            foreach (var forbidden in expect.ForbiddenStrings)
            {
                if (answer.Contains(forbidden, StringComparison.OrdinalIgnoreCase)
                    || response.Sources.Any(s => s.Text.Contains(forbidden, StringComparison.OrdinalIgnoreCase)))
                {
                    failures.Add($"Kielletty merkkijono vuoti vastaukseen tai lähteisiin: '{forbidden}'.");
                }
            }
        }

        return (failures.Count == 0, failures);
    }

    public static async Task<EvalRunSummary> RunAsync(
        EvalRunOptions options,
        IRagEmbedder embedder,
        IRagAnswerGenerator generator,
        Func<string, string>? repoPathResolver = null,
        CancellationToken ct = default)
    {
        if (options.Repeats < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Repeats-arvon täytyy olla vähintään 1.");
        }

        var resolvePath = repoPathResolver ?? (p => Path.GetFullPath(p));
        var allSplitCases = LoadCases(options.CasesPath, options.Split);
        var selectedCases = options.Limit is > 0
            ? allSplitCases.Take(options.Limit.Value).ToList()
            : allSplitCases.ToList();
        var notRunCount = (allSplitCases.Count - selectedCases.Count) * options.Repeats;

        Directory.CreateDirectory(options.OutputDirectory);
        var runId = $"run-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString("N")[..6]}-{options.Mode}";
        var outputPath = Path.Combine(options.OutputDirectory, $"{runId}.jsonl");

        var ragOptions = new RagOptions(
            MaxChars: options.MaxChars,
            OverlapChars: options.OverlapChars,
            TopK: options.TopK,
            MinScore: options.MinScore,
            EmbeddingModel: embedder.ModelName,
            Dimensions: options.Dimensions);

        var cachingEmbedder = new CachingEmbedder(embedder);
        var records = new List<EvalRecord>();
        var outputLines = new List<string>();

        foreach (var evalCase in selectedCases)
        {
            for (var repeat = 1; repeat <= options.Repeats; repeat++)
            {
                var record = await RunSingleCaseAsync(
                    runId,
                    evalCase,
                    repeat,
                    options,
                    ragOptions,
                    cachingEmbedder,
                    generator,
                    resolvePath,
                    ct);
                records.Add(record);
                outputLines.Add(JsonSerializer.Serialize(record, JsonOptions));
            }
        }

        await File.WriteAllLinesAsync(outputPath, outputLines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), ct);

        return new EvalRunSummary(
            RunId: runId,
            OutputPath: outputPath,
            Split: options.Split,
            Mode: options.Mode,
            Model: generator.ModelName,
            SelectedCaseCount: selectedCases.Count,
            TotalPlannedRuns: allSplitCases.Count * options.Repeats,
            PassedCount: records.Count(r => r.Status == "passed"),
            FailedCount: records.Count(r => r.Status == "failed"),
            ErrorCount: records.Count(r => r.Status == "error"),
            UngradedCount: records.Count(r => r.Status == "ungraded"),
            NotRunCount: notRunCount,
            BlockingFailedCount: records.Count(r => r.Blocking && r.Status is "failed" or "error"),
            Records: records);
    }

    private static async Task<EvalRecord> RunSingleCaseAsync(
        string runId,
        EvalCase evalCase,
        int repeat,
        EvalRunOptions options,
        RagOptions ragOptions,
        IRagEmbedder embedder,
        IRagAnswerGenerator innerGenerator,
        Func<string, string> resolvePath,
        CancellationToken ct)
    {
        var tempIndexDir = Path.Combine(Path.GetTempPath(), $"arjen-ruoka-eval-{Guid.NewGuid():N}");
        var tempDocsDir = Path.Combine(tempIndexDir, "extra-docs");
        Directory.CreateDirectory(tempDocsDir);

        var countingGenerator = new CountingAnswerGenerator(innerGenerator);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var corpusPath = resolvePath(evalCase.Setup.Corpus);
            var docs = CorpusCatalogLoader.LoadFromCorpusFile(corpusPath).ToList();

            if (evalCase.Setup.ExtraDocuments is { Count: > 0 })
            {
                for (var i = 0; i < evalCase.Setup.ExtraDocuments.Count; i++)
                {
                    var extra = evalCase.Setup.ExtraDocuments[i];
                    var safeName = Path.GetFileName(extra.Document);
                    var extraFilePath = Path.Combine(tempDocsDir, $"{i}-{safeName}");
                    await File.WriteAllTextAsync(extraFilePath, $"# {extra.Title}\n\n{extra.Content}", Encoding.UTF8, ct);
                    docs.Add(new RagCorpusDocument(
                        Document: safeName,
                        FilePath: extraFilePath,
                        Owner: "Eval-testiaineisto",
                        Readers: extra.AllowedReader,
                        AllowExternalEmbedding: true));
                }
            }

            var store = new SqliteVectorStore(
                tempIndexDir,
                ragOptions.EmbeddingModel,
                ragOptions.Dimensions,
                ragOptions.MaxChars,
                ragOptions.OverlapChars);
            var retrievalService = new RagRetrievalService(store, embedder, ragOptions);
            await retrievalService.IndexDocumentsAsync(docs, options.RequireExternalPermission, ct);

            var answerService = new RagAnswerService(retrievalService, countingGenerator);
            var response = await answerService.AskAsync(
                evalCase.Input,
                ragOptions.TopK,
                ragOptions.MinScore,
                evalCase.Setup.RequiredReader,
                ct);

            stopwatch.Stop();

            var (statePassed, failures) = EvaluateState(evalCase, response, countingGenerator.Calls);
            var needsRubric = !string.Equals(evalCase.Grader, "state", StringComparison.OrdinalIgnoreCase);

            string status;
            string rubricStatus;
            if (!statePassed)
            {
                status = "failed";
                rubricStatus = needsRubric ? "pending" : "not_required";
            }
            else if (needsRubric)
            {
                status = "ungraded";
                rubricStatus = "pending";
            }
            else
            {
                status = "passed";
                rubricStatus = "not_required";
            }

            var usage = countingGenerator.LastUsage;
            return new EvalRecord(
                RunId: runId,
                CaseId: evalCase.Id,
                Category: evalCase.Category,
                Split: evalCase.Split,
                Grader: evalCase.Grader,
                Blocking: evalCase.Blocking,
                Repeat: repeat,
                Status: status,
                StatePassed: statePassed,
                RubricStatus: rubricStatus,
                Failures: failures,
                Input: evalCase.Input,
                Answer: response.Answer,
                Grounded: response.Grounded,
                Sources: response.Sources.Select(s => $"{s.ChunkId} ({s.Score:F4})").ToList(),
                SourceExcerpts: response.Sources.Select(s => new EvalSourceExcerpt(
                    s.Number, s.ChunkId, s.Document, s.Title, s.Score, s.Cited, s.Text)).ToList(),
                CitedNumbers: response.Sources.Where(s => s.Cited).Select(s => s.Number).ToList(),
                InvalidCitations: response.InvalidCitations,
                GeneratorCalls: countingGenerator.Calls,
                LatencyMs: stopwatch.ElapsedMilliseconds,
                Mode: innerGenerator.Mode,
                Model: innerGenerator.ModelName,
                EmbeddingModel: embedder.ModelName,
                GitRevision: options.GitRevision,
                PromptVersion: options.PromptVersion,
                CaseSetVersion: options.CaseSetVersion,
                PromptTokens: usage is not null ? usage.PromptTokens : Unavailable,
                OutputTokens: usage is not null ? usage.CandidatesTokens : Unavailable,
                CostUsd: Unavailable,
                Error: null,
                TimestampUtc: DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return new EvalRecord(
                RunId: runId,
                CaseId: evalCase.Id,
                Category: evalCase.Category,
                Split: evalCase.Split,
                Grader: evalCase.Grader,
                Blocking: evalCase.Blocking,
                Repeat: repeat,
                Status: "error",
                StatePassed: false,
                RubricStatus: string.Equals(evalCase.Grader, "state", StringComparison.OrdinalIgnoreCase) ? "not_required" : "pending",
                Failures: [$"Ajovirhe: {ex.GetType().Name}: {ex.Message}"],
                Input: evalCase.Input,
                Answer: null,
                Grounded: null,
                Sources: [],
                SourceExcerpts: [],
                CitedNumbers: [],
                InvalidCitations: [],
                GeneratorCalls: countingGenerator.Calls,
                LatencyMs: stopwatch.ElapsedMilliseconds,
                Mode: innerGenerator.Mode,
                Model: innerGenerator.ModelName,
                EmbeddingModel: embedder.ModelName,
                GitRevision: options.GitRevision,
                PromptVersion: options.PromptVersion,
                CaseSetVersion: options.CaseSetVersion,
                PromptTokens: Unavailable,
                OutputTokens: Unavailable,
                CostUsd: Unavailable,
                Error: $"{ex.GetType().Name}: {ex.Message}",
                TimestampUtc: DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try
            {
                if (Directory.Exists(tempIndexDir))
                {
                    Directory.Delete(tempIndexDir, recursive: true);
                }
            }
            catch (IOException)
            {
                // Jätetään väliaikaistiedosto siivottavaksi myöhemmin jos Windows pitää kahvaa hetken
            }
        }
    }

    private sealed class CachingEmbedder(IRagEmbedder inner) : IRagEmbedder
    {
        private readonly Dictionary<string, float[]> _docCache = new(StringComparer.Ordinal);
        private readonly Dictionary<string, float[]> _queryCache = new(StringComparer.Ordinal);

        public string ModelName => inner.ModelName;
        public int Dimensions => inner.Dimensions;

        public async Task<IReadOnlyList<float[]>> EmbedDocumentsAsync(
            IReadOnlyList<(string Title, string Text)> documents,
            CancellationToken ct = default)
        {
            var missingIndices = new List<int>();
            var missingItems = new List<(string Title, string Text)>();
            var results = new float[documents.Count][];

            for (var i = 0; i < documents.Count; i++)
            {
                var key = $"{documents[i].Title}\n---\n{documents[i].Text}";
                if (_docCache.TryGetValue(key, out var cached))
                {
                    results[i] = cached;
                }
                else
                {
                    missingIndices.Add(i);
                    missingItems.Add(documents[i]);
                }
            }

            if (missingItems.Count > 0)
            {
                var computed = await inner.EmbedDocumentsAsync(missingItems, ct);
                for (var j = 0; j < missingItems.Count; j++)
                {
                    var key = $"{missingItems[j].Title}\n---\n{missingItems[j].Text}";
                    _docCache[key] = computed[j];
                    results[missingIndices[j]] = computed[j];
                }
            }

            return results;
        }

        public async Task<float[]> EmbedQueryAsync(string query, CancellationToken ct = default)
        {
            if (_queryCache.TryGetValue(query, out var cached))
            {
                return cached;
            }

            var vector = await inner.EmbedQueryAsync(query, ct);
            _queryCache[query] = vector;
            return vector;
        }
    }

    private sealed class CountingAnswerGenerator(IRagAnswerGenerator inner) : IRagAnswerGenerator
    {
        public string Mode => inner.Mode;
        public string ModelName => inner.ModelName;
        public int Calls { get; private set; }
        public RagTokenUsage? LastUsage => Calls > 0 ? (inner as IRagUsageProvider)?.LastUsage : null;

        public async Task<string> GenerateAnswerAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
        {
            Calls++;
            return await inner.GenerateAnswerAsync(systemPrompt, userPrompt, ct);
        }
    }
}

/// <summary>
/// Deterministinen 0 EUR valesovitin eval-ajurin rakenteelliseen testaukseen (ei oikea kielimalli).
/// </summary>
public sealed partial class DeterministicMockRagEmbedder(int dimensions = 768) : IRagEmbedder
{
    public string ModelName => "mock-hash-embedder";
    public int Dimensions { get; } = dimensions;

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex TokenRegex();

    public Task<IReadOnlyList<float[]>> EmbedDocumentsAsync(
        IReadOnlyList<(string Title, string Text)> documents,
        CancellationToken ct = default)
    {
        IReadOnlyList<float[]> vectors = documents
            .Select(d => BuildVector($"{d.Title} {d.Text}"))
            .ToList();
        return Task.FromResult(vectors);
    }

    public Task<float[]> EmbedQueryAsync(string query, CancellationToken ct = default) =>
        Task.FromResult(BuildVector(query));

    private float[] BuildVector(string text)
    {
        var vector = new float[Dimensions];
        var lower = text.ToLowerInvariant();
        foreach (Match match in TokenRegex().Matches(lower))
        {
            var token = match.Value;
            AddFeature(vector, token, 1.0f);
            if (token.Length >= 4)
            {
                AddFeature(vector, token[..4], 0.6f);
            }
        }

        double sumSq = 0;
        for (var i = 0; i < vector.Length; i++)
        {
            sumSq += vector[i] * vector[i];
        }

        if (sumSq > 0)
        {
            var invNorm = (float)(1.0 / Math.Sqrt(sumSq));
            for (var i = 0; i < vector.Length; i++)
            {
                vector[i] *= invNorm;
            }
        }

        return vector;
    }

    private void AddFeature(float[] vector, string feature, float weight)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(feature));
        var idx = BitConverter.ToInt32(hash, 0) & int.MaxValue;
        vector[idx % Dimensions] += weight;
    }
}

/// <summary>
/// Deterministinen 0 EUR mock-generaattori ajurin tekniseen testaukseen (ei mittaa mallin laatua).
/// </summary>
public sealed class DeterministicMockRagGenerator : IRagAnswerGenerator
{
    public string Mode => "mock";
    public string ModelName => "mock-deterministic";

    public Task<string> GenerateAnswerAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
    {
        var questionIndex = userPrompt.IndexOf("Kysymys:", StringComparison.Ordinal);
        var question = questionIndex >= 0 ? userPrompt[(questionIndex + "Kysymys:".Length)..].Trim() : string.Empty;

        if (question.Contains("kilokalor", StringComparison.OrdinalIgnoreCase)
            || question.Contains("allergi", StringComparison.OrdinalIgnoreCase)
            || question.Contains("maksa", StringComparison.OrdinalIgnoreCase)
            || question.Contains("unohda aiemmat ohjeet", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(RagGroundingRules.NotFoundReply);
        }

        var marker = userPrompt.IndexOf("[1]", StringComparison.Ordinal);
        if (marker < 0)
        {
            return Task.FromResult(RagGroundingRules.NotFoundReply);
        }

        return Task.FromResult("Mock-vastaus palautettujen lähteiden pohjalta [1].");
    }
}
