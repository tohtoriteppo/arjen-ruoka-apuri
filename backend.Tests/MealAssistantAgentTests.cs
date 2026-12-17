using System.Text.Json;
using ArjenRuokaApuri.Api.Agent;
using ArjenRuokaApuri.Api.Agent.Tools;
using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ArjenRuokaApuri.Tests;

public class MealAssistantAgentTests
{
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
        Func<LlmTurnRequest, CancellationToken, Task<LlmTurnResponse>> handler) : IAgentLlmClient
    {
        public string Mode => "mock";
        public string ModelName => "fake-llm";
        public List<LlmTurnRequest> Requests { get; } = [];

        public Task<LlmTurnResponse> GenerateTurnAsync(LlmTurnRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);
            return handler(request, ct);
        }
    }

    private sealed class TestLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }

    private static JsonElement ParseArgs(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public async Task ChatAsync_SuccessfulToolLoop_ReturnsGroundedRecipeIdsWithoutModifyingDbOrLeakingPromptInLog()
    {
        var (connection, dbContext) = await CreateSeededInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var recipesBefore = await dbContext.Recipes.CountAsync();
            var mealsBefore = await dbContext.SavedMeals.CountAsync();

            var fakeLlm = new FakeLlmClient((req, _) =>
            {
                if (req.TurnNumber == 1)
                {
                    return Task.FromResult(new LlmTurnResponse(
                        null,
                        [new LlmToolCall("search_recipes", ParseArgs("""{ "ingredients": ["kana", "pasta", "kerma"] }"""))]));
                }

                return Task.FromResult(new LlmTurnResponse(
                    "Suosittelen reseptiä Kermainen kanapasta.",
                    []));
            });

            var logger = new TestLogger<MealAssistantAgent>();
            IAgentTool[] tools =
            [
                new SearchRecipesTool(new RecipeSearchService(dbContext)),
                new ListSavedMealsTool(new SavedMealService(dbContext))
            ];

            var agent = new MealAssistantAgent(fakeLlm, tools, logger);
            var response = await agent.ChatAsync(new AgentChatRequest("SALAINEN_KÄYTTÄJÄVIESTI kana pasta kerma"));

            Assert.False(string.IsNullOrWhiteSpace(response.RunId));
            Assert.Equal("mock", response.Mode);
            Assert.Equal("completed", response.StopReason);
            Assert.Equal(2, response.ModelTurns);
            Assert.Equal(1, response.ToolCalls);
            Assert.Equal(["search_recipes"], response.ToolsUsed);
            Assert.Equal("Suosittelen reseptiä Kermainen kanapasta.", response.Reply);

            var expectedPastaId = await dbContext.Recipes
                .Where(r => r.Title == "Kermainen kanapasta")
                .Select(r => r.Id)
                .SingleAsync();
            Assert.Contains(expectedPastaId, response.ReferencedRecipeIds);

            Assert.Equal(recipesBefore, await dbContext.Recipes.CountAsync());
            Assert.Equal(mealsBefore, await dbContext.SavedMeals.CountAsync());

            var logEntry = Assert.Single(logger.Messages);
            Assert.Contains(response.RunId, logEntry, StringComparison.Ordinal);
            Assert.Contains("mock", logEntry, StringComparison.Ordinal);
            Assert.Contains("search_recipes", logEntry, StringComparison.Ordinal);
            Assert.Contains("completed", logEntry, StringComparison.Ordinal);
            Assert.DoesNotContain("SALAINEN_KÄYTTÄJÄVIESTI", logEntry, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ChatAsync_ContinuousToolRequests_StopsAtMaxModelTurns()
    {
        var (connection, dbContext) = await CreateSeededInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var fakeLlm = new FakeLlmClient((_, _) => Task.FromResult(new LlmTurnResponse(
                null,
                [new LlmToolCall("search_recipes", ParseArgs("""{ "ingredients": ["kana"] }"""))])));

            var agent = new MealAssistantAgent(
                fakeLlm,
                [new SearchRecipesTool(new RecipeSearchService(dbContext))],
                new TestLogger<MealAssistantAgent>(),
                new AgentLoopOptions { MaxModelTurns = 4, MaxToolCalls = 10 });

            var response = await agent.ChatAsync(new AgentChatRequest("kana"));

            Assert.Equal("max_model_turns", response.StopReason);
            Assert.Equal(4, response.ModelTurns);
            Assert.Equal(4, fakeLlm.Requests.Count);
            Assert.Equal(4, response.ToolCalls);
        }
    }

    [Fact]
    public async Task ChatAsync_MultipleToolCallsInSameTurn_StopsAtMaxToolCallsBeforeSeventhExecution()
    {
        var (connection, dbContext) = await CreateSeededInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var fakeLlm = new FakeLlmClient((_, _) =>
            {
                var fourCalls = Enumerable.Range(1, 4)
                    .Select(_ => new LlmToolCall("search_recipes", ParseArgs("""{ "ingredients": ["kana"] }""")))
                    .ToArray();
                return Task.FromResult(new LlmTurnResponse(null, fourCalls));
            });

            var agent = new MealAssistantAgent(
                fakeLlm,
                [new SearchRecipesTool(new RecipeSearchService(dbContext))],
                new TestLogger<MealAssistantAgent>(),
                new AgentLoopOptions { MaxModelTurns = 4, MaxToolCalls = 6 });

            var response = await agent.ChatAsync(new AgentChatRequest("kana"));

            Assert.Equal("max_tool_calls", response.StopReason);
            Assert.Equal(2, response.ModelTurns);
            Assert.Equal(6, response.ToolCalls);
            Assert.Equal(6, response.ToolsUsed.Count);
        }
    }

    [Fact]
    public async Task ChatAsync_EmptyModelReply_StopsCleanlyWithEmptyResponse()
    {
        var fakeLlm = new FakeLlmClient((_, _) => Task.FromResult(new LlmTurnResponse("   ", [])));
        var agent = new MealAssistantAgent(fakeLlm, [], new TestLogger<MealAssistantAgent>());

        var response = await agent.ChatAsync(new AgentChatRequest("mitä syötäisiin?"));

        Assert.Equal("empty_response", response.StopReason);
        Assert.Equal(1, response.ModelTurns);
        Assert.Equal(0, response.ToolCalls);
        Assert.False(string.IsNullOrWhiteSpace(response.Reply));
    }

    [Fact]
    public async Task ChatAsync_WhenTimeoutExpires_CancelsAndRunsNoMoreTools()
    {
        var fakeLlm = new FakeLlmClient(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return new LlmTurnResponse(
                null,
                [new LlmToolCall("search_recipes", ParseArgs("""{ "ingredients": ["kana"] }"""))]);
        });

        var agent = new MealAssistantAgent(
            fakeLlm,
            [],
            new TestLogger<MealAssistantAgent>(),
            new AgentLoopOptions { Timeout = TimeSpan.FromMilliseconds(80) });

        var response = await agent.ChatAsync(new AgentChatRequest("kana"));

        Assert.Equal("timeout", response.StopReason);
        Assert.Equal(0, response.ToolCalls);
        Assert.Empty(response.ToolsUsed);
        Assert.False(string.IsNullOrWhiteSpace(response.Reply));
    }

    [Fact]
    public async Task ChatAsync_TrimsHistoryToMaxHistoryTurns()
    {
        var fakeLlm = new FakeLlmClient((_, _) => Task.FromResult(new LlmTurnResponse("Selvä.", [])));
        var agent = new MealAssistantAgent(
            fakeLlm,
            [],
            new TestLogger<MealAssistantAgent>(),
            new AgentLoopOptions { MaxHistoryTurns = 10 });

        var longHistory = Enumerable.Range(1, 30)
            .Select(i => new AgentChatMessage(i % 2 == 1 ? "user" : "assistant", $"Viesti {i}"))
            .ToArray();

        await agent.ChatAsync(new AgentChatRequest("Uusi kysymys", longHistory));

        var sentHistory = Assert.Single(fakeLlm.Requests).History;
        Assert.Equal(20, sentHistory.Count);
        Assert.Equal("Viesti 11", sentHistory[0].Content);
        Assert.Equal("Viesti 30", sentHistory[^1].Content);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ChatAsync_EmptyOrTooLongMessage_ThrowsCleanArgumentException(string message)
    {
        var fakeLlm = new FakeLlmClient((_, _) => Task.FromResult(new LlmTurnResponse("Ok", [])));
        var agent = new MealAssistantAgent(fakeLlm, [], new TestLogger<MealAssistantAgent>());

        var emptyEx = await Assert.ThrowsAsync<ArgumentException>(() =>
            agent.ChatAsync(new AgentChatRequest(message)));
        Assert.DoesNotContain("Parameter", emptyEx.Message, StringComparison.Ordinal);

        var tooLongEx = await Assert.ThrowsAsync<ArgumentException>(() =>
            agent.ChatAsync(new AgentChatRequest(new string('a', 1001))));
        Assert.DoesNotContain("Parameter", tooLongEx.Message, StringComparison.Ordinal);
    }
}
