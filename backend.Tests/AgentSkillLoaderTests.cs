using System.Text.Json;
using ArjenRuokaApuri.Api.Agent;
using ArjenRuokaApuri.Api.Agent.Skills;
using ArjenRuokaApuri.Api.Agent.Tools;
using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ArjenRuokaApuri.Tests;

public class AgentSkillLoaderTests
{
    private static string FindSkillsDirectory()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "backend", "Agent", "Skills");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Hakemistoa backend/Agent/Skills ei löytynyt.");
    }

    private static async Task<(SqliteConnection Connection, AppDbContext DbContext)> CreateSeededInMemoryDbAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new AppDbContext(options);
        DatabaseInitializer.Initialize(dbContext);
        return (connection, dbContext);
    }

    private sealed class FakeLlmClient(
        Func<LlmTurnRequest, LlmTurnResponse> handler) : IAgentLlmClient
    {
        public string Mode => "mock";
        public string ModelName => "fake-llm";
        public List<LlmTurnRequest> Requests { get; } = [];

        public Task<LlmTurnResponse> GenerateTurnAsync(LlmTurnRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);
            return Task.FromResult(handler(request));
        }
    }

    private static JsonElement ParseArgs(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public void LoadSkills_ReadsApprovedSkillFileFromBackendAgentSkills()
    {
        var loader = new AgentSkillLoader(FindSkillsDirectory());
        var skills = loader.LoadSkills();

        var skill = Assert.Single(skills, s => s.Name == "pantry-meal-suggestion");
        Assert.Equal("pantry-meal-suggestion.md", skill.FileName);
        Assert.Contains("search_recipes", skill.Content, StringComparison.Ordinal);
        Assert.Contains("list_saved_meals", skill.Content, StringComparison.Ordinal);
        Assert.Contains("Kermainen kanapasta", skill.Content, StringComparison.Ordinal);
        Assert.Contains("allergiaturvallisuutta", skill.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadSkills_WhenDirectoryMissingOrEmpty_ReturnsEmptyList()
    {
        var missingDir = Path.Combine(Path.GetTempPath(), $"missing-skills-{Guid.NewGuid():N}");
        Assert.Empty(new AgentSkillLoader(missingDir).LoadSkills());

        var emptyDir = Path.Combine(Path.GetTempPath(), $"empty-skills-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            Assert.Empty(new AgentSkillLoader(emptyDir).LoadSkills());
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("success", "Kaapissa on kanaa, pastaa ja kermaa, aikaa 25 min")]
    [InlineData("error", "Tee jotain rikkinäisellä työkalupyynnöllä")]
    [InlineData("ambiguous", "Mitä tekisin tänään ruoaksi?")]
    public async Task MealAssistantAgent_InjectsSkillContentIntoSystemPrompt_AcrossSuccessErrorAndAmbiguousCases(
        string scenario,
        string userMessage)
    {
        var (connection, dbContext) = await CreateSeededInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            IAgentTool[] tools =
            [
                new SearchRecipesTool(new RecipeSearchService(dbContext)),
                new ListSavedMealsTool(new SavedMealService(dbContext))
            ];

            var skillLoader = new AgentSkillLoader(FindSkillsDirectory());
            var loadedSkill = Assert.Single(skillLoader.LoadSkills(), s => s.Name == "pantry-meal-suggestion");

            LlmTurnResponse ScriptedHandler(LlmTurnRequest req)
            {
                if (scenario == "ambiguous")
                {
                    return new LlmTurnResponse("Mitä raaka-aineita sinulla on kaapissa?", []);
                }

                if (req.TurnNumber == 1)
                {
                    var argsJson = scenario == "success"
                        ? """{ "ingredients": ["kana", "pasta", "kerma"] }"""
                        : """{ "ingredients": [] }""";
                    return new LlmTurnResponse(null, [new LlmToolCall("search_recipes", ParseArgs(argsJson))]);
                }

                var lastTool = req.ToolHistory.Last();
                if (scenario == "success")
                {
                    Assert.True(lastTool.Result.Ok);
                    Assert.Contains("Kermainen kanapasta", lastTool.Result.PayloadJson, StringComparison.Ordinal);
                    return new LlmTurnResponse("Suosittelen reseptiä Kermainen kanapasta.", []);
                }

                Assert.False(lastTool.Result.Ok);
                return new LlmTurnResponse("Anna vähintään yksi raaka-aine hakua varten.", []);
            }

            // 1. Ilman Skilliä
            var withoutSkillLlm = new FakeLlmClient(ScriptedHandler);
            var agentWithoutSkill = new MealAssistantAgent(
                withoutSkillLlm,
                tools,
                NullLogger<MealAssistantAgent>.Instance);
            var responseWithout = await agentWithoutSkill.ChatAsync(new AgentChatRequest(userMessage));
            Assert.Equal("completed", responseWithout.StopReason);
            Assert.NotEmpty(withoutSkillLlm.Requests);
            Assert.DoesNotContain(loadedSkill.Content, withoutSkillLlm.Requests[0].SystemPrompt, StringComparison.Ordinal);

            // 2. Skillin kanssa
            var withSkillLlm = new FakeLlmClient(ScriptedHandler);
            var agentWithSkill = new MealAssistantAgent(
                withSkillLlm,
                tools,
                NullLogger<MealAssistantAgent>.Instance,
                skillLoader: skillLoader);
            var responseWith = await agentWithSkill.ChatAsync(new AgentChatRequest(userMessage));
            Assert.Equal("completed", responseWith.StopReason);
            Assert.NotEmpty(withSkillLlm.Requests);
            Assert.All(withSkillLlm.Requests, r =>
                Assert.Contains(loadedSkill.Content, r.SystemPrompt, StringComparison.Ordinal));
        }
    }
}
