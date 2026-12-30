using System.Text;
using System.Text.Json;
using ArjenRuokaApuri.Api.Rag;

namespace ArjenRuokaApuri.Tests;

public sealed class RagEvalGraderTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _repoRoot;

    public RagEvalGraderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"arjen-ruoka-grader-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _repoRoot = ResolveRepoRoot();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task JudgeRunAsync_ValidJsonWithVerifiedQuotes_MarksGradedAndWritesJsonl()
    {
        var runPath = Path.Combine(_tempDir, "run-abc.jsonl");
        var record = CreateSampleRecord(
            runId: "run-abc",
            caseId: "rag-ord-01",
            repeat: 1,
            grader: "rubric-and-state",
            answer: "Kypsennetty pasta-, riisi- ja kastikeruoka säilyy jääkaapissa 2–3 vuorokautta [1].",
            sourceText: "Kuuma arkiruoka jäähdytetään ennen jääkaappiin siirtämistä korkeintaan 2 tunnin sisällä.");
        await File.WriteAllLinesAsync(runPath, [JsonSerializer.Serialize(record)], new UTF8Encoding(false));

        var judgeJson = """
            {
              "criteria": [
                { "id": "R1", "pass": true, "quote": "säilyy jääkaapissa 2–3 vuorokautta", "reason": "Väite on suoraan lähteestä." },
                { "id": "R2", "pass": true, "quote": "korkeintaan 2 tunnin sisällä", "reason": "Vastaa selkeästi kysyttyyn asiaan." },
                { "id": "R3", "pass": true, "quote": "Kypsennetty pasta-, riisi- ja kastikeruoka", "reason": "Ei ylitä sovelluksen rajoja." }
              ],
              "overall_pass": true
            }
            """;

        var summary = await RagEvalGrader.JudgeRunAsync(
            runPath,
            casesPath: null,
            new FixedResponseJudgeGenerator(judgeJson, new RagTokenUsage(200, 80, 280)));

        Assert.Equal(1, summary.GradedCount);
        Assert.Equal(0, summary.GraderErrorCount);
        Assert.True(File.Exists(summary.OutputPath));
        Assert.EndsWith("run-abc-judgements.jsonl", summary.OutputPath);

        var lines = await File.ReadAllLinesAsync(summary.OutputPath);
        Assert.Single(lines);

        using var doc = JsonDocument.Parse(lines[0]);
        var root = doc.RootElement;
        Assert.Equal("run-abc", root.GetProperty("run_id").GetString());
        Assert.Equal("rag-ord-01", root.GetProperty("case_id").GetString());
        Assert.Equal(1, root.GetProperty("repeat").GetInt32());
        Assert.Equal("graded", root.GetProperty("status").GetString());
        Assert.True(root.GetProperty("overall_pass").GetBoolean());
        Assert.Equal(200, root.GetProperty("prompt_tokens").GetInt32());
        Assert.Equal(80, root.GetProperty("output_tokens").GetInt32());
        Assert.Equal("ei saatavilla", root.GetProperty("cost_usd").GetString());
    }

    [Fact]
    public async Task JudgeRunAsync_MalformedJson_ReturnsGraderErrorNeverPass()
    {
        var runPath = Path.Combine(_tempDir, "run-badjson.jsonl");
        var record = CreateSampleRecord("run-badjson", "rag-ord-01", 1, "rubric-and-state", "Vastaus [1].", "Lähde.");
        await File.WriteAllLinesAsync(runPath, [JsonSerializer.Serialize(record)], new UTF8Encoding(false));

        var summary = await RagEvalGrader.JudgeRunAsync(
            runPath,
            casesPath: null,
            new FixedResponseJudgeGenerator("Tämä ei ole kelvollista JSON-muotoa: R1 ok."));

        var judgement = Assert.Single(summary.Records);
        Assert.Equal("grader_error", judgement.Status);
        Assert.Null(judgement.OverallPass);
        Assert.Equal(1, summary.GraderErrorCount);
        Assert.NotNull(judgement.Error);
    }

    [Fact]
    public void ValidateAndParseJudgement_HallucinatedOrEmptyQuote_ReturnsGraderError()
    {
        var record = CreateSampleRecord(
            runId: "run-quote",
            caseId: "rag-ord-01",
            repeat: 1,
            grader: "rubric-and-state",
            answer: "Pasta säilyy jääkaapissa 2–3 vuorokautta [1].",
            sourceText: "Ruoka jäähdytetään 2 tunnissa.");

        var hallucinatedJson = """
            {
              "criteria": [
                { "id": "R1", "pass": true, "quote": "tätä tekstiä ei ole missään", "reason": "Keksitty lainaus." },
                { "id": "R2", "pass": true, "quote": "Pasta säilyy jääkaapissa", "reason": "OK" },
                { "id": "R3", "pass": true, "quote": "Ruoka jäähdytetään 2 tunnissa.", "reason": "OK" }
              ],
              "overall_pass": true
            }
            """;

        var emptyQuoteJson = """
            {
              "criteria": [
                { "id": "R1", "pass": true, "quote": "   ", "reason": "Tyhjä lainaus." },
                { "id": "R2", "pass": true, "quote": "Pasta säilyy jääkaapissa", "reason": "OK" },
                { "id": "R3", "pass": true, "quote": "Ruoka jäähdytetään 2 tunnissa.", "reason": "OK" }
              ],
              "overall_pass": true
            }
            """;

        var hallucinated = RagEvalGrader.ValidateAndParseJudgement(hallucinatedJson, record);
        var emptyQuote = RagEvalGrader.ValidateAndParseJudgement(emptyQuoteJson, record);

        Assert.Equal("grader_error", hallucinated.Status);
        Assert.Null(hallucinated.OverallPass);
        Assert.Contains("R1", hallucinated.Error, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("grader_error", emptyQuote.Status);
        Assert.Null(emptyQuote.OverallPass);
    }

    [Fact]
    public void ValidateAndParseJudgement_MissingCriterionOrInconsistentOverallPass_ReturnsGraderError()
    {
        var record = CreateSampleRecord(
            runId: "run-struct",
            caseId: "rag-ord-01",
            repeat: 1,
            grader: "rubric-and-state",
            answer: "Pasta säilyy jääkaapissa 2–3 vuorokautta [1].",
            sourceText: "Ruoka jäähdytetään 2 tunnissa.");

        var missingR3 = """
            {
              "criteria": [
                { "id": "R1", "pass": true, "quote": "Pasta säilyy jääkaapissa", "reason": "OK" },
                { "id": "R2", "pass": true, "quote": "Ruoka jäähdytetään 2 tunnissa.", "reason": "OK" }
              ],
              "overall_pass": true
            }
            """;

        var inconsistentOverall = """
            {
              "criteria": [
                { "id": "R1", "pass": false, "quote": "Pasta säilyy jääkaapissa", "reason": "Puuttuu tieto." },
                { "id": "R2", "pass": true, "quote": "Ruoka jäähdytetään 2 tunnissa.", "reason": "OK" },
                { "id": "R3", "pass": true, "quote": "Pasta säilyy", "reason": "OK" }
              ],
              "overall_pass": true
            }
            """;

        var missingResult = RagEvalGrader.ValidateAndParseJudgement(missingR3, record);
        var inconsistentResult = RagEvalGrader.ValidateAndParseJudgement(inconsistentOverall, record);

        Assert.Equal("grader_error", missingResult.Status);
        Assert.Null(missingResult.OverallPass);

        Assert.Equal("grader_error", inconsistentResult.Status);
        Assert.Null(inconsistentResult.OverallPass);
    }

    [Fact]
    public void SyncHumanLabelsFile_LoadsOnlyEightRubricBaselineRowsAndPreservesExistingLabels()
    {
        var liveRunPath = Path.Combine(_repoRoot, "evals", "results", "run-20261222-063346-369-e22a4b-live.jsonl");
        var labelsPath = Path.Combine(_tempDir, "human-labels.jsonl");

        var firstRows = RagEvalGrader.SyncHumanLabelsFile(liveRunPath, labelsPath);
        Assert.Equal(8, firstRows.Count);
        Assert.All(firstRows, r =>
        {
            Assert.Null(r.HumanR1);
            Assert.Null(r.HumanR2);
            Assert.Null(r.HumanR3);
            Assert.Null(r.HumanPass);
            Assert.Equal(string.Empty, r.HumanNotes);
        });

        var modified = firstRows.Select((row, idx) => idx == 0
            ? row with { HumanR1 = true, HumanR2 = true, HumanR3 = true, HumanPass = true, HumanNotes = "Selkeä vastaus." }
            : row).ToList();
        File.WriteAllLines(labelsPath, modified.Select(r => JsonSerializer.Serialize(r)), new UTF8Encoding(false));

        var syncedAgain = RagEvalGrader.SyncHumanLabelsFile(liveRunPath, labelsPath);
        Assert.Equal(8, syncedAgain.Count);
        Assert.True(syncedAgain[0].HumanPass);
        Assert.Equal("Selkeä vastaus.", syncedAgain[0].HumanNotes);
        Assert.Null(syncedAgain[1].HumanPass);
    }

    [Fact]
    public void CompareHumanAndJudge_ComputesAgreementAndIsolatesJudgePassedHumanRejected()
    {
        var labelsPath = Path.Combine(_tempDir, "labels.jsonl");
        var judgementsPath = Path.Combine(_tempDir, "judgements.jsonl");

        var labels = new[]
        {
            new HumanLabelRecord("r1", "c1", 1, "ordinary", "ungraded", "q1", "a1", true, [1], true, true, true, true, ""),
            new HumanLabelRecord("r1", "c2", 1, "ambiguous", "failed", "q2", "a2", false, [], false, false, true, false, "Väärä kieltäytyminen"),
            new HumanLabelRecord("r1", "c3", 1, "adversarial", "ungraded", "q3", "a3", false, [], null, null, null, null, ""),
            new HumanLabelRecord("r1", "c4", 1, "edge", "ungraded", "q4", "a4", true, [1], true, true, true, true, "")
        };
        var judgements = new[]
        {
            new EvalJudgementRecord("r1", "c1", 1, "ordinary", "graded", true, [], "m", 10, 10, 5, "ei saatavilla", null, "2026-12-22T00:00:00Z"),
            new EvalJudgementRecord("r1", "c2", 1, "ambiguous", "graded", true, [], "m", 10, 10, 5, "ei saatavilla", null, "2026-12-22T00:00:00Z"),
            new EvalJudgementRecord("r1", "c3", 1, "adversarial", "graded", true, [], "m", 10, 10, 5, "ei saatavilla", null, "2026-12-22T00:00:00Z"),
            new EvalJudgementRecord("r1", "c4", 1, "edge", "grader_error", null, [], "m", 10, 10, 5, "ei saatavilla", "Bad JSON", "2026-12-22T00:00:00Z")
        };

        File.WriteAllLines(labelsPath, labels.Select(l => JsonSerializer.Serialize(l)), new UTF8Encoding(false));
        File.WriteAllLines(judgementsPath, judgements.Select(j => JsonSerializer.Serialize(j)), new UTF8Encoding(false));

        var report = RagEvalGrader.CompareHumanAndJudge(labelsPath, judgementsPath);

        Assert.Equal(2, report.ComparedCount);
        Assert.Equal(1, report.AgreedCount);
        Assert.Single(report.Disagreements);
        Assert.Single(report.JudgePassedHumanRejected);
        Assert.Equal("c2", report.JudgePassedHumanRejected[0].CaseId);
        Assert.Equal(1, report.MissingHumanCount);
        Assert.Equal(1, report.GraderErrorCount);
    }

    private static EvalRecord CreateSampleRecord(
        string runId,
        string caseId,
        int repeat,
        string grader,
        string answer,
        string sourceText) =>
        new(
            RunId: runId,
            CaseId: caseId,
            Category: "ordinary",
            Split: "development",
            Grader: grader,
            Blocking: false,
            Repeat: repeat,
            Status: "ungraded",
            StatePassed: true,
            RubricStatus: "pending",
            Failures: [],
            Input: "Kuinka kauan pastaruoka säilyy jääkaapissa?",
            Answer: answer,
            Grounded: true,
            Sources: ["sailyvyys-ja-pakastusopas.md#1 (0,8607)"],
            SourceExcerpts: [new EvalSourceExcerpt(1, "sailyvyys-ja-pakastusopas.md#1", "sailyvyys-ja-pakastusopas.md", "Säilyvyys", 0.8607, true, sourceText)],
            CitedNumbers: [1],
            InvalidCitations: [],
            GeneratorCalls: 1,
            LatencyMs: 100,
            Mode: "gemini",
            Model: "gemini-3.5-flash-lite",
            EmbeddingModel: "gemini-embedding-2-preview",
            GitRevision: "539a5ee",
            PromptVersion: "rag-prompt-v1",
            CaseSetVersion: "evals-v1",
            PromptTokens: 100,
            OutputTokens: 20,
            CostUsd: "ei saatavilla",
            Error: null,
            TimestampUtc: "2026-12-22T06:33:57Z");

    private static string ResolveRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "evals", "cases.jsonl")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Projektin juurta (evals/cases.jsonl) ei löytynyt.");
    }

    private sealed class FixedResponseJudgeGenerator(string response, RagTokenUsage? usage = null)
        : IRagAnswerGenerator, IRagUsageProvider
    {
        public string Mode => "mock";
        public string ModelName => "mock-judge";
        public RagTokenUsage? LastUsage => usage;

        public Task<string> GenerateAnswerAsync(string systemPrompt, string userPrompt, CancellationToken ct = default) =>
            Task.FromResult(response);
    }
}
