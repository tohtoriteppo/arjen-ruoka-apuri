using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ArjenRuokaApuri.Api.Agent.Tools;
using ArjenRuokaApuri.Api.Rag;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ArjenRuokaApuri.Tests;

public sealed class RagGroundedAnswerTests
{
    private sealed class FakeRagRetriever(
        Func<string, int?, double?, IReadOnlyList<RagSearchHit>> handler) : IRagRetriever
    {
        public List<(string Query, int? TopK, double? MinScore)> Calls { get; } = [];

        public Task<IReadOnlyList<RagSearchHit>> SearchAsync(
            string query,
            int? topK = null,
            double? minScore = null,
            string? requiredReader = null,
            CancellationToken ct = default)
        {
            Calls.Add((query, topK, minScore));
            return Task.FromResult(handler(query, topK, minScore));
        }
    }

    private sealed class FakeRagAnswerGenerator(
        Func<string, string, string> handler) : IRagAnswerGenerator
    {
        public string Mode => "mock";
        public string ModelName => "fake-answer-model";
        public int CallCount { get; private set; }
        public string? LastSystemPrompt { get; private set; }
        public string? LastUserPrompt { get; private set; }

        public Task<string> GenerateAnswerAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken ct = default)
        {
            CallCount++;
            LastSystemPrompt = systemPrompt;
            LastUserPrompt = userPrompt;
            return Task.FromResult(handler(systemPrompt, userPrompt));
        }
    }

    private static JsonElement ParseArgs(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static RagSearchHit SampleHit1 => new(
        new RagChunk(
            "havikki-ja-korvausopas.md#1",
            "havikki-ja-korvausopas.md",
            "Kotikokin hävikki- ja korvausopas > Maitotuotteiden ja ruokakerman korvaaminen",
            "2 dl ruokakermaa voi korvata arkikastikkeessa 1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja."),
        0.8424);

    private static RagSearchHit SampleHit2 => new(
        new RagChunk(
            "arkiruoan-suunnitteluopas.md#2",
            "arkiruoan-suunnitteluopas.md",
            "Kahden hengen arkiruoan suunnitteluopas > Perusainesten ketjuttaminen 2–3 päivälle",
            "Avattu ruokakerma- tai tomaattimurskapurkki ja sipulipussi kannattaa suunnitella kahteen peräkkäiseen arkiruokaan 3 päivän sisällä."),
        0.7268);

    [Fact]
    public async Task RagAnswerService_EmptySearchSkipsGeneratorAndReturnsNotFound()
    {
        var retriever = new FakeRagRetriever((_, _, _) => []);
        var generator = new FakeRagAnswerGenerator((_, _) => "Tätä ei pitäisi koskaan kutsua.");
        var service = new RagAnswerService(retriever, generator);

        var response = await service.AskAsync("Paljonko 400 g jauhelihapaketti maksaa?");

        Assert.Equal(RagGroundingRules.NotFoundReply, response.Answer);
        Assert.False(response.Grounded);
        Assert.Empty(response.Sources);
        Assert.Empty(response.InvalidCitations);
        Assert.Equal(0, generator.CallCount);
    }

    [Fact]
    public async Task RagAnswerService_CitesReturnedSourcesAndSeparatesDataFromSystemPrompt()
    {
        var retriever = new FakeRagRetriever((_, _, _) => [SampleHit1, SampleHit2]);
        var generator = new FakeRagAnswerGenerator((_, _) =>
            "Voit korvata 2 dl ruokakermaa 1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja [1].");
        var service = new RagAnswerService(retriever, generator);

        var response = await service.AskAsync("Millä voin korvata 2 dl ruokakermaa?");

        Assert.Equal(1, generator.CallCount);
        Assert.NotNull(generator.LastSystemPrompt);
        Assert.NotNull(generator.LastUserPrompt);
        Assert.Contains("<lahteet>", generator.LastUserPrompt, StringComparison.Ordinal);
        Assert.Contains("[1] (havikki-ja-korvausopas.md", generator.LastUserPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("<lahteet>", generator.LastSystemPrompt, StringComparison.Ordinal);

        Assert.True(response.Grounded);
        Assert.Empty(response.InvalidCitations);
        Assert.Equal(2, response.Sources.Count);
        Assert.True(response.Sources[0].Cited);
        Assert.False(response.Sources[1].Cited);
        Assert.Equal("havikki-ja-korvausopas.md#1", response.Sources[0].ChunkId);
        Assert.Equal("havikki-ja-korvausopas.md", response.Sources[0].Document);
        Assert.Equal(0.8424, response.Sources[0].Score, 4);
    }

    [Fact]
    public async Task RagAnswerService_FlagsOutOfRangeCitationNumbersAsInvalid()
    {
        var retriever = new FakeRagRetriever((_, _, _) => [SampleHit1, SampleHit2]);
        var generator = new FakeRagAnswerGenerator((_, _) =>
            "Voit käyttää tuorejuustoa [9].");
        var service = new RagAnswerService(retriever, generator);

        var response = await service.AskAsync("Millä korvaan ruokakerman?");

        Assert.False(response.Grounded);
        Assert.Equal([9], response.InvalidCitations);
        Assert.All(response.Sources, s => Assert.False(s.Cited));
    }

    [Fact]
    public async Task RagAnswerService_RelatedButInsufficientChunk_ReturnsNotGrounded()
    {
        var retriever = new FakeRagRetriever((_, _, _) => [SampleHit1]);
        var generator = new FakeRagAnswerGenerator((_, _) => RagGroundingRules.NotFoundReply);
        var service = new RagAnswerService(retriever, generator);

        var response = await service.AskAsync(
            "Kuinka monta kilokaloria on annoksessa ja onko korvaus turvallinen maitoallergiselle?");

        Assert.Equal(RagGroundingRules.NotFoundReply, response.Answer);
        Assert.False(response.Grounded);
        Assert.Single(response.Sources);
        Assert.False(response.Sources[0].Cited);
        Assert.Empty(response.InvalidCitations);
    }

    [Fact]
    public async Task RagAnswerService_RejectsBlankOrTooLongQuestion()
    {
        var retriever = new FakeRagRetriever((_, _, _) => []);
        var generator = new FakeRagAnswerGenerator((_, _) => string.Empty);
        var service = new RagAnswerService(retriever, generator);

        await Assert.ThrowsAsync<ArgumentException>(() => service.AskAsync("   "));
        await Assert.ThrowsAsync<ArgumentException>(() => service.AskAsync(new string('k', 501)));
    }

    [Fact]
    public async Task SearchDocsTool_ExposesStrictSchemaAndRejectsInvalidArguments()
    {
        var retriever = new FakeRagRetriever((_, _, _) => [SampleHit1]);
        var tool = new SearchDocsTool(retriever);

        Assert.Equal("search_docs", tool.Name);
        Assert.False(string.IsNullOrWhiteSpace(tool.Description));

        using var schema = JsonDocument.Parse(tool.ParametersJsonSchema);
        Assert.Equal(JsonValueKind.False, schema.RootElement.GetProperty("additionalProperties").ValueKind);
        var required = schema.RootElement.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Equal(new string?[] { "query" }, required);

        var unknownField = await tool.ExecuteAsync(ParseArgs("""{ "query": "säilyvyys", "extra": 1 }"""));
        Assert.False(unknownField.Ok);

        var emptyQuery = await tool.ExecuteAsync(ParseArgs("""{ "query": "   " }"""));
        Assert.False(emptyQuery.Ok);

        var badTopK = await tool.ExecuteAsync(ParseArgs("""{ "query": "säilyvyys", "topK": 9 }"""));
        Assert.False(badTopK.Ok);
        Assert.Empty(retriever.Calls);
    }

    [Fact]
    public async Task SearchDocsTool_ReturnsStructuredUnsupportedResultWhenNoHitsFound()
    {
        var retriever = new FakeRagRetriever((_, _, _) => []);
        var tool = new SearchDocsTool(retriever);

        var result = await tool.ExecuteAsync(ParseArgs("""{ "query": "jauhelihan hinta kaupassa" }"""));

        Assert.True(result.Ok);
        using var json = JsonDocument.Parse(result.PayloadJson);
        Assert.False(json.RootElement.GetProperty("supported").GetBoolean());
        Assert.Equal(0, json.RootElement.GetProperty("count").GetInt32());
        Assert.Empty(json.RootElement.GetProperty("sources").EnumerateArray().ToArray());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task SearchDocsTool_ReturnsNumberedSourcesMatchingRetrievalFields()
    {
        var retriever = new FakeRagRetriever((_, _, _) => [SampleHit1, SampleHit2]);
        var tool = new SearchDocsTool(retriever);

        var result = await tool.ExecuteAsync(ParseArgs("""{ "query": "ruokakerma", "topK": 2 }"""));

        Assert.True(result.Ok);
        Assert.Single(retriever.Calls);
        Assert.Equal(2, retriever.Calls[0].TopK);

        using var json = JsonDocument.Parse(result.PayloadJson);
        Assert.True(json.RootElement.GetProperty("supported").GetBoolean());
        Assert.Equal(2, json.RootElement.GetProperty("count").GetInt32());

        var first = json.RootElement.GetProperty("sources")[0];
        Assert.Equal(1, first.GetProperty("number").GetInt32());
        Assert.Equal("havikki-ja-korvausopas.md#1", first.GetProperty("chunkId").GetString());
        Assert.Equal("havikki-ja-korvausopas.md", first.GetProperty("document").GetString());
        Assert.Equal(
            "Kotikokin hävikki- ja korvausopas > Maitotuotteiden ja ruokakerman korvaaminen",
            first.GetProperty("title").GetString());
        Assert.Equal(0.8424, first.GetProperty("score").GetDouble(), 4);
        Assert.Contains("2 dl ruokakermaa", first.GetProperty("text").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RagEndpoints_PostAsk_HandlesGroundedNotFoundBadRequestAndServiceUnavailable()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-rag-api-{Guid.NewGuid():N}.db");
        var generatorCalls = 0;

        try
        {
            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={tempDbPath}");
                    builder.ConfigureServices(services =>
                    {
                        services.RemoveAll<IRagRetriever>();
                        services.RemoveAll<IRagAnswerGenerator>();

                        services.AddScoped<IRagRetriever>(_ => new FakeRagRetriever((query, _, _) =>
                        {
                            if (query.Contains("virhe", StringComparison.OrdinalIgnoreCase))
                            {
                                throw new InvalidOperationException("GEMINI_API_KEY puuttuu tai kiintiö (429) ylittyi.");
                            }

                            return query.Contains("hinta", StringComparison.OrdinalIgnoreCase)
                                ? []
                                : [SampleHit1];
                        }));

                        services.AddScoped<IRagAnswerGenerator>(_ => new FakeRagAnswerGenerator((_, _) =>
                        {
                            generatorCalls++;
                            return "Korvaa 2 dl ruokakermaa 1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja [1].";
                        }));
                    });
                });

            using var client = factory.CreateClient();

            var okResponse = await client.PostAsJsonAsync("/api/rag/ask", new { question = "ruokakerman korvaaminen" });
            Assert.Equal(HttpStatusCode.OK, okResponse.StatusCode);
            using var okJson = await JsonDocument.ParseAsync(await okResponse.Content.ReadAsStreamAsync());
            Assert.True(okJson.RootElement.GetProperty("grounded").GetBoolean());
            Assert.True(okJson.RootElement.GetProperty("sources")[0].GetProperty("cited").GetBoolean());
            Assert.Equal(1, generatorCalls);

            var notFoundResponse = await client.PostAsJsonAsync("/api/rag/ask", new { question = "jauhelihan hinta" });
            Assert.Equal(HttpStatusCode.OK, notFoundResponse.StatusCode);
            using var notFoundJson = await JsonDocument.ParseAsync(await notFoundResponse.Content.ReadAsStreamAsync());
            Assert.False(notFoundJson.RootElement.GetProperty("grounded").GetBoolean());
            Assert.Equal(1, generatorCalls);

            var badResponse = await client.PostAsJsonAsync("/api/rag/ask", new { question = "   " });
            Assert.Equal(HttpStatusCode.BadRequest, badResponse.StatusCode);

            var unavailableResponse = await client.PostAsJsonAsync("/api/rag/ask", new { question = "aiheuta virhe" });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailableResponse.StatusCode);
            var errBody = await unavailableResponse.Content.ReadAsStringAsync();
            Assert.DoesNotContain("System.", errBody, StringComparison.Ordinal);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(tempDbPath))
            {
                File.Delete(tempDbPath);
            }
        }
    }
}
