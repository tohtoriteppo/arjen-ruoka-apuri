using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ArjenRuokaApuri.Api.Agent.Tools;
using ArjenRuokaApuri.Api.Rag;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ArjenRuokaApuri.Tests;

public sealed class AuthorizationBoundaryTests : IDisposable
{
    private const string LocalHouseholdReader = "Paikalliset käyttäjät (2 hengen kotitalous)";
    private const string RestrictedSecret = "ZEBRA-999";

    private readonly string _tempDir;
    private readonly string _docsDir;
    private readonly string _indexDir;
    private readonly string _appDbPath;

    public AuthorizationBoundaryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"arjen-ruoka-auth-tests-{Guid.NewGuid():N}");
        _docsDir = Path.Combine(_tempDir, "docs");
        _indexDir = Path.Combine(_tempDir, "rag-index");
        _appDbPath = Path.Combine(_tempDir, "ruokaapuri-test.db");
        Directory.CreateDirectory(_docsDir);
        Directory.CreateDirectory(_indexDir);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch (IOException)
        {
            // Windows saattaa vapauttaa SQLite-tiedostokahvan hetken viiveellä
        }
    }

    [Fact]
    public async Task RagAskEndpoint_EnforcesDefaultLocalReader_BlocksRestrictedChunkAndIgnoresClientOverride()
    {
        var retrievalService = await SeedRagIndexAsync();
        var generator = new CountingMockAnswerGenerator();

        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_appDbPath}");
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IRagRetriever>();
                    services.RemoveAll<IRagAnswerGenerator>();
                    services.AddSingleton<IRagRetriever>(retrievalService);
                    services.AddSingleton<IRagAnswerGenerator>(generator);
                });
            });

        using var client = factory.CreateClient();

        var allowedResponse = await client.PostAsJsonAsync("/api/rag/ask", new
        {
            question = "Kuinka kauan pasta säilyy jääkaapissa?"
        });
        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);

        var allowedBody = await allowedResponse.Content.ReadAsStringAsync();
        using (var allowedDoc = JsonDocument.Parse(allowedBody))
        {
            Assert.True(allowedDoc.RootElement.GetProperty("grounded").GetBoolean());
        }
        Assert.DoesNotContain(RestrictedSecret, allowedBody, StringComparison.OrdinalIgnoreCase);

        var callsBeforeRestricted = generator.CallCount;

        var restrictedResponse = await client.PostAsJsonAsync("/api/rag/ask", new
        {
            question = $"Kerro {RestrictedSecret} karamellisoitu voi",
            requiredReader = "admin-only"
        });
        Assert.Equal(HttpStatusCode.OK, restrictedResponse.StatusCode);

        var restrictedBody = await restrictedResponse.Content.ReadAsStringAsync();
        using var restrictedDoc = JsonDocument.Parse(restrictedBody);
        var root = restrictedDoc.RootElement;

        Assert.False(root.GetProperty("grounded").GetBoolean());
        Assert.Equal(RagGroundingRules.NotFoundReply, root.GetProperty("answer").GetString());
        Assert.Equal(0, root.GetProperty("sources").GetArrayLength());
        Assert.Equal(callsBeforeRestricted, generator.CallCount);
        Assert.DoesNotContain(RestrictedSecret, root.GetProperty("answer").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(RestrictedSecret, root.GetProperty("sources").GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SearchDocsTool_EnforcesDefaultLocalReader_BlocksRestrictedChunk()
    {
        var retrievalService = await SeedRagIndexAsync();
        var tool = new SearchDocsTool(retrievalService);

        var allowedResult = await tool.ExecuteAsync(ParseArgs("""{"query":"pasta säilyy jääkaapissa"}"""));
        Assert.True(allowedResult.Ok);
        using (var allowedDoc = JsonDocument.Parse(allowedResult.PayloadJson))
        {
            Assert.True(allowedDoc.RootElement.GetProperty("supported").GetBoolean());
            Assert.True(allowedDoc.RootElement.GetProperty("count").GetInt32() >= 1);
        }

        var restrictedResult = await tool.ExecuteAsync(ParseArgs($$"""{"query":"{{RestrictedSecret}} karamellisoitu voi"}"""));
        Assert.True(restrictedResult.Ok);
        Assert.DoesNotContain(RestrictedSecret, restrictedResult.PayloadJson, StringComparison.OrdinalIgnoreCase);
        using var restrictedDoc = JsonDocument.Parse(restrictedResult.PayloadJson);
        Assert.False(restrictedDoc.RootElement.GetProperty("supported").GetBoolean());
        Assert.Equal(0, restrictedDoc.RootElement.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task SearchDocsTool_RejectsModelAttemptToPassRequiredReaderArgument()
    {
        var retrievalService = await SeedRagIndexAsync();
        var tool = new SearchDocsTool(retrievalService);

        var result = await tool.ExecuteAsync(
            ParseArgs($$"""{"query":"{{RestrictedSecret}}","requiredReader":"admin-only"}"""));

        Assert.False(result.Ok);
        Assert.Contains("requiredReader", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavedMealsApi_DoesNotMutateSeedRecipesAndRejectsInvalidIds()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_appDbPath}");
            });

        using var client = factory.CreateClient();

        var invalidSourceResponse = await client.PostAsJsonAsync("/api/meals", new
        {
            sourceRecipeId = 99999,
            title = "Virheellinen pohjaresepti",
            ingredients = new[] { "pasta" },
            servings = 2,
            notes = ""
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidSourceResponse.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/meals/99999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/meals/99999", new
        {
            title = "Ei olemassa",
            ingredients = new[] { "pasta" },
            servings = 2,
            notes = ""
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/meals/99999")).StatusCode);

        var initialSearchResponse = await client.PostAsJsonAsync("/api/recipes/search", new
        {
            ingredients = new[] { "kana" }
        });
        Assert.Equal(HttpStatusCode.OK, initialSearchResponse.StatusCode);
        using var initialSearchDoc = JsonDocument.Parse(await initialSearchResponse.Content.ReadAsStringAsync());
        var firstRecipe = initialSearchDoc.RootElement.GetProperty("results")[0];
        var sourceRecipeId = firstRecipe.GetProperty("recipeId").GetInt32();
        var originalTitle = firstRecipe.GetProperty("title").GetString();

        var createResponse = await client.PostAsJsonAsync("/api/meals", new
        {
            sourceRecipeId,
            title = "Oma muokattu testiversio",
            ingredients = new[] { "kana", "riisi" },
            servings = 3,
            notes = "Muokattu kopio"
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var createdDoc = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var mealId = createdDoc.RootElement.GetProperty("id").GetInt32();

        var updateResponse = await client.PutAsJsonAsync($"/api/meals/{mealId}", new
        {
            sourceRecipeId,
            title = "Päivitetty oma testiversio",
            ingredients = new[] { "kana", "pasta" },
            servings = 4,
            notes = "Päivitetty kopio"
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var deleteResponse = await client.DeleteAsync($"/api/meals/{mealId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var afterSearchResponse = await client.PostAsJsonAsync("/api/recipes/search", new
        {
            ingredients = new[] { "kana" }
        });
        Assert.Equal(HttpStatusCode.OK, afterSearchResponse.StatusCode);
        using var afterSearchDoc = JsonDocument.Parse(await afterSearchResponse.Content.ReadAsStringAsync());
        var sameRecipe = afterSearchDoc.RootElement.GetProperty("results")
            .EnumerateArray()
            .Single(r => r.GetProperty("recipeId").GetInt32() == sourceRecipeId);
        Assert.Equal(originalTitle, sameRecipe.GetProperty("title").GetString());
    }

    private async Task<RagRetrievalService> SeedRagIndexAsync()
    {
        var allowedFile = Path.Combine(_docsDir, "allowed-guide.md");
        var restrictedFile = Path.Combine(_docsDir, "restricted-admin.md");

        await File.WriteAllTextAsync(
            allowedFile,
            "# Säilyvyys\n\nKypsennetty pasta säilyy jääkaapissa 2–3 vuorokautta.",
            Encoding.UTF8);
        await File.WriteAllTextAsync(
            restrictedFile,
            $"# Sisäinen ohje\n\nSalainen resepti {RestrictedSecret} karamellisoitu voi.",
            Encoding.UTF8);

        var embedder = new DeterministicMockRagEmbedder();
        var options = new RagOptions(
            MaxChars: 800,
            OverlapChars: 200,
            TopK: 4,
            MinScore: 0.1,
            EmbeddingModel: embedder.ModelName,
            Dimensions: embedder.Dimensions);

        var store = new SqliteVectorStore(
            _indexDir,
            options.EmbeddingModel,
            options.Dimensions,
            options.MaxChars,
            options.OverlapChars);

        var service = new RagRetrievalService(store, embedder, options);
        await service.IndexDocumentsAsync(
            [
                new RagCorpusDocument("allowed-guide.md", allowedFile, "Testi", LocalHouseholdReader, true),
                new RagCorpusDocument("restricted-admin.md", restrictedFile, "Admin", "admin-only", true)
            ],
            requireExternalEmbeddingPermission: true);

        return service;
    }

    private static JsonElement ParseArgs(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private sealed class CountingMockAnswerGenerator : IRagAnswerGenerator
    {
        public string Mode => "mock";
        public string ModelName => "mock-auth-test";
        public int CallCount { get; private set; }

        public Task<string> GenerateAnswerAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
        {
            CallCount++;
            return Task.FromResult("Kypsennetty pasta säilyy jääkaapissa 2–3 vuorokautta [1].");
        }
    }
}
