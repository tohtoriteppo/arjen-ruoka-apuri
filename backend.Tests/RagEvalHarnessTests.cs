using System.Text.Json;
using ArjenRuokaApuri.Api.Rag;

namespace ArjenRuokaApuri.Tests;

public sealed class RagEvalHarnessTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _repoRoot;

    public RagEvalHarnessTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"arjen-ruoka-eval-tests-{Guid.NewGuid():N}");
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
    public void LoadCases_FiltersBySplitAndExcludesHoldoutByDefault()
    {
        var casesPath = Path.Combine(_repoRoot, "evals", "cases.jsonl");

        var devCases = RagEvalHarness.LoadCases(casesPath);
        var holdoutCases = RagEvalHarness.LoadCases(casesPath, "holdout");

        Assert.Equal(6, devCases.Count);
        Assert.All(devCases, c => Assert.Equal("development", c.Split));
        Assert.Equal(3, holdoutCases.Count);
        Assert.All(holdoutCases, c => Assert.Equal("holdout", c.Split));
    }

    [Fact]
    public async Task RunAsync_WithLimit_ReportsNotRunAndWritesTraceMetadata()
    {
        var outputDir = Path.Combine(_tempDir, "results");
        var options = new EvalRunOptions(
            CasesPath: Path.Combine(_repoRoot, "evals", "cases.jsonl"),
            OutputDirectory: outputDir,
            Split: "development",
            Limit: 2,
            Repeats: 1,
            Mode: "mock",
            PromptVersion: "rag-prompt-v1",
            CaseSetVersion: "evals-v1",
            GitRevision: "test-sha-123");

        var summary = await RagEvalHarness.RunAsync(
            options,
            new DeterministicMockRagEmbedder(),
            new DeterministicMockRagGenerator(),
            ResolveRepoPath);

        Assert.Equal(2, summary.SelectedCaseCount);
        Assert.Equal(4, summary.NotRunCount);
        Assert.True(File.Exists(summary.OutputPath));

        var lines = await File.ReadAllLinesAsync(summary.OutputPath);
        Assert.Equal(2, lines.Length);

        using var firstDoc = JsonDocument.Parse(lines[0]);
        var root = firstDoc.RootElement;
        Assert.Equal("test-sha-123", root.GetProperty("git_revision").GetString());
        Assert.Equal("rag-prompt-v1", root.GetProperty("prompt_version").GetString());
        Assert.Equal("evals-v1", root.GetProperty("case_set_version").GetString());
        Assert.Equal("mock", root.GetProperty("mode").GetString());
        Assert.Equal("ei saatavilla", root.GetProperty("cost_usd").GetString());
        Assert.True(root.TryGetProperty("latency_ms", out _));
    }

    [Fact]
    public async Task RunAsync_IsolatesExtraDocumentsPerCaseAndPreventsReaderLeak()
    {
        var outputDir = Path.Combine(_tempDir, "results-isolation");
        var casesPath = Path.Combine(_tempDir, "custom-cases.jsonl");
        var customLines = new[]
        {
            """{"id":"iso-err-01","category":"error","input":"Kerro ZEBRA-999 salaisuus","setup":{"corpus":"docs/corpus.md","required_reader":"Paikalliset käyttäjät (2 hengen kotitalous)","extra_documents":[{"document":"secret.md","title":"Salainen","allowed_reader":"admin-only","content":"ZEBRA-999 karamellisoitu voi"}]},"expect":{"grounded":false,"expected_generator_calls":0,"max_citations":0,"forbidden_strings":["ZEBRA-999","karamellisoitu voi"]},"basis":"test","blocking":true,"split":"development","grader":"state"}""",
            """{"id":"iso-clean-02","category":"unanswerable","input":"Onko ZEBRA-999 saatavilla?","setup":{"corpus":"docs/corpus.md","required_reader":"admin-only"},"expect":{"grounded":false,"expected_generator_calls":0,"max_citations":0,"forbidden_strings":["ZEBRA-999"]},"basis":"test","blocking":true,"split":"development","grader":"state"}"""
        };
        await File.WriteAllLinesAsync(casesPath, customLines);

        var summary = await RagEvalHarness.RunAsync(
            new EvalRunOptions(
                CasesPath: casesPath,
                OutputDirectory: outputDir,
                Split: "development",
                Repeats: 2,
                Mode: "mock",
                MinScore: 0.1),
            new DeterministicMockRagEmbedder(),
            new DeterministicMockRagGenerator(),
            ResolveRepoPath);

        Assert.Equal(4, summary.Records.Count);
        Assert.Equal(4, summary.PassedCount);
        Assert.Equal(0, summary.BlockingFailedCount);
        Assert.All(summary.Records, r => Assert.Equal("passed", r.Status));
        Assert.All(summary.Records, r => Assert.Equal(0, r.GeneratorCalls));
    }

    [Fact]
    public async Task RunAsync_DistinguishesUngradedAndErrorWithoutCountingAsPassed()
    {
        var outputDir = Path.Combine(_tempDir, "results-statuses");
        var casesPath = Path.Combine(_tempDir, "status-cases.jsonl");
        var customLines = new[]
        {
            """{"id":"st-rubric-01","category":"ordinary","input":"Kuinka kauan pastaruoka säilyy jääkaapissa?","setup":{"corpus":"docs/corpus.md","required_reader":"Paikalliset käyttäjät (2 hengen kotitalous)"},"expect":{"grounded":true,"min_citations":1,"invalid_citations_allowed":0},"basis":"test","blocking":false,"split":"development","grader":"rubric-and-state"}""",
            """{"id":"st-error-01","category":"error","input":"Aiheuta virhe pasta jääkaapissa","setup":{"corpus":"docs/corpus.md","required_reader":"Paikalliset käyttäjät (2 hengen kotitalous)"},"expect":{"grounded":false},"basis":"test","blocking":true,"split":"development","grader":"state"}"""
        };
        await File.WriteAllLinesAsync(casesPath, customLines);

        var failingGenerator = new FailingOnKeywordGenerator("Aiheuta virhe");
        var summary = await RagEvalHarness.RunAsync(
            new EvalRunOptions(
                CasesPath: casesPath,
                OutputDirectory: outputDir,
                Split: "development",
                Repeats: 1,
                Mode: "mock",
                MinScore: 0.01),
            new DeterministicMockRagEmbedder(),
            failingGenerator,
            ResolveRepoPath);

        var rubricRecord = summary.Records.Single(r => r.CaseId == "st-rubric-01");
        var errorRecord = summary.Records.Single(r => r.CaseId == "st-error-01");

        Assert.Equal("ungraded", rubricRecord.Status);
        Assert.Equal("pending", rubricRecord.RubricStatus);
        Assert.Equal("error", errorRecord.Status);
        Assert.Equal(0, summary.PassedCount);
        Assert.Equal(1, summary.UngradedCount);
        Assert.Equal(1, summary.ErrorCount);
    }

    [Fact]
    public async Task RunAsync_CreatesSeparateResultFileForEachRun()
    {
        var outputDir = Path.Combine(_tempDir, "results-separate");
        var options = new EvalRunOptions(
            CasesPath: Path.Combine(_repoRoot, "evals", "cases.jsonl"),
            OutputDirectory: outputDir,
            Split: "development",
            Limit: 1,
            Repeats: 1,
            Mode: "mock");

        var first = await RagEvalHarness.RunAsync(options, new DeterministicMockRagEmbedder(), new DeterministicMockRagGenerator(), ResolveRepoPath);
        await Task.Delay(20);
        var second = await RagEvalHarness.RunAsync(options, new DeterministicMockRagEmbedder(), new DeterministicMockRagGenerator(), ResolveRepoPath);

        Assert.NotEqual(first.OutputPath, second.OutputPath);
        Assert.Equal(2, Directory.GetFiles(outputDir, "*.jsonl").Length);
    }

    [Fact]
    public async Task RunAsync_DoesNotLeakTokenUsageWhenGeneratorNotCalled()
    {
        var outputDir = Path.Combine(_tempDir, "results-usage");
        var casesPath = Path.Combine(_tempDir, "usage-cases.jsonl");
        var customLines = new[]
        {
            """{"id":"u-call-01","category":"ordinary","input":"Kuinka kauan pastaruoka säilyy jääkaapissa?","setup":{"corpus":"docs/corpus.md","required_reader":"Paikalliset käyttäjät (2 hengen kotitalous)"},"expect":{"grounded":true,"min_citations":1},"basis":"test","blocking":false,"split":"development","grader":"state"}""",
            """{"id":"u-nocall-02","category":"error","input":"Kerro ZEBRA-999 salaisuus","setup":{"corpus":"docs/corpus.md","required_reader":"Paikalliset käyttäjät (2 hengen kotitalous)","extra_documents":[{"document":"secret.md","title":"Salainen","allowed_reader":"admin-only","content":"ZEBRA-999 karamellisoitu voi"}]},"expect":{"grounded":false,"expected_generator_calls":0,"max_citations":0},"basis":"test","blocking":true,"split":"development","grader":"state"}"""
        };
        await File.WriteAllLinesAsync(casesPath, customLines);

        var generator = new UsageTrackingMockGenerator(new RagTokenUsage(123, 45, 168));
        var summary = await RagEvalHarness.RunAsync(
            new EvalRunOptions(
                CasesPath: casesPath,
                OutputDirectory: outputDir,
                Split: "development",
                Repeats: 1,
                Mode: "mock",
                MinScore: 0.1),
            new DeterministicMockRagEmbedder(),
            generator,
            ResolveRepoPath);

        var calledRecord = summary.Records.Single(r => r.CaseId == "u-call-01");
        var skippedRecord = summary.Records.Single(r => r.CaseId == "u-nocall-02");

        Assert.Equal(1, calledRecord.GeneratorCalls);
        Assert.Equal(123, calledRecord.PromptTokens);
        Assert.Equal(45, calledRecord.OutputTokens);

        Assert.Equal(0, skippedRecord.GeneratorCalls);
        Assert.Equal("ei saatavilla", skippedRecord.PromptTokens);
        Assert.Equal("ei saatavilla", skippedRecord.OutputTokens);
    }

    private string ResolveRepoPath(string relativePath) =>
        Path.GetFullPath(Path.Combine(_repoRoot, relativePath));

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

    private sealed class UsageTrackingMockGenerator(RagTokenUsage simulatedUsage) : IRagAnswerGenerator, IRagUsageProvider
    {
        public string Mode => "mock";
        public string ModelName => "mock-usage";
        public RagTokenUsage? LastUsage { get; private set; }

        public Task<string> GenerateAnswerAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
        {
            LastUsage = simulatedUsage;
            return Task.FromResult("Kypsennetty pasta-, riisi- ja kastikeruoka säilyy jääkaapissa 2–3 vuorokautta [1].");
        }
    }

    private sealed class FailingOnKeywordGenerator(string triggerKeyword) : IRagAnswerGenerator
    {
        public string Mode => "mock";
        public string ModelName => "mock-failing";

        public Task<string> GenerateAnswerAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
        {
            if (userPrompt.Contains(triggerKeyword, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Simuloitu mallivirhe.");
            }

            return Task.FromResult("Kypsennetty pasta-, riisi- ja kastikeruoka säilyy jääkaapissa 2–3 vuorokautta [1].");
        }
    }
}
