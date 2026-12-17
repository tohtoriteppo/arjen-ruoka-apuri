using System.Text.Json;
using ArjenRuokaApuri.Api.Agent.Tools;
using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Tests;

public class SearchRecipesToolTests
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

    private sealed class ThrowingRecipeSearchService : IRecipeSearchService
    {
        public Task<IReadOnlyList<RecipeMatchResult>> SearchByIngredientsAsync(
            IReadOnlyList<string> ingredients,
            CancellationToken ct = default)
            => throw new InvalidOperationException("Simuloitu tietokantavirhe.");
    }

    [Fact]
    public void Metadata_ExposesNameDescriptionAndStrictJsonSchema()
    {
        var tool = new SearchRecipesTool(new ThrowingRecipeSearchService());

        Assert.Equal("search_recipes", tool.Name);
        Assert.False(string.IsNullOrWhiteSpace(tool.Description));
        Assert.Contains("lukeva", tool.Description, StringComparison.OrdinalIgnoreCase);

        using var schemaDoc = JsonDocument.Parse(tool.ParametersJsonSchema);
        var root = schemaDoc.RootElement;
        Assert.Equal("object", root.GetProperty("type").GetString());
        Assert.False(root.GetProperty("additionalProperties").GetBoolean());

        var required = root.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Equal(new string?[] { "ingredients" }, required);

        var ingredientsSchema = root.GetProperty("properties").GetProperty("ingredients");
        Assert.Equal("array", ingredientsSchema.GetProperty("type").GetString());
        Assert.Equal(1, ingredientsSchema.GetProperty("minItems").GetInt32());
        Assert.Equal(20, ingredientsSchema.GetProperty("maxItems").GetInt32());

        var itemSchema = ingredientsSchema.GetProperty("items");
        Assert.Equal("string", itemSchema.GetProperty("type").GetString());
        Assert.Equal(1, itemSchema.GetProperty("minLength").GetInt32());
        Assert.Equal(60, itemSchema.GetProperty("maxLength").GetInt32());
    }

    [Fact]
    public async Task ExecuteAsync_WithValidIngredients_ReturnsSeededSqliteMatchesWithoutModifyingDatabase()
    {
        var (connection, dbContext) = await CreateSeededInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var recipeCountBefore = await dbContext.Recipes.CountAsync();
            var savedMealCountBefore = await dbContext.SavedMeals.CountAsync();

            var tool = new SearchRecipesTool(new RecipeSearchService(dbContext));
            using var argsDoc = JsonDocument.Parse("""{ "ingredients": ["kana", "pasta", "kerma"] }""");

            var result = await tool.ExecuteAsync(argsDoc.RootElement);

            Assert.True(result.Ok);
            Assert.Null(result.Error);

            using var payloadDoc = JsonDocument.Parse(result.PayloadJson);
            var root = payloadDoc.RootElement;
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.True(root.GetProperty("count").GetInt32() >= 1);

            var top = root.GetProperty("recipes")[0];
            Assert.Equal("Kermainen kanapasta", top.GetProperty("title").GetString());
            Assert.Equal(3, top.GetProperty("matchedCount").GetInt32());
            Assert.Equal(4, top.GetProperty("totalIngredientCount").GetInt32());
            var missing = top.GetProperty("missingIngredients").EnumerateArray().Select(e => e.GetString()).ToArray();
            Assert.Contains("sipuli", missing);

            Assert.Equal(recipeCountBefore, await dbContext.Recipes.CountAsync());
            Assert.Equal(savedMealCountBefore, await dbContext.SavedMeals.CountAsync());
        }
    }

    [Fact]
    public async Task ExecuteAsync_WithNoMatches_ReturnsEmptyRecipesAndMessage()
    {
        var (connection, dbContext) = await CreateSeededInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var tool = new SearchRecipesTool(new RecipeSearchService(dbContext));
            using var argsDoc = JsonDocument.Parse("""{ "ingredients": ["sahrami-kaviaari"] }""");

            var result = await tool.ExecuteAsync(argsDoc.RootElement);

            Assert.True(result.Ok);
            Assert.Null(result.Error);

            using var payloadDoc = JsonDocument.Parse(result.PayloadJson);
            var root = payloadDoc.RootElement;
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.Equal(0, root.GetProperty("count").GetInt32());
            Assert.Equal(0, root.GetProperty("recipes").GetArrayLength());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("message").GetString()));
        }
    }

    public static IEnumerable<object[]> InvalidInputs()
    {
        yield return ["""["kana"]"""];
        yield return [""" "kana" """];
        yield return ["""{}"""];
        yield return ["""{ "ingredients": ["kana"], "extra": true }"""];
        yield return ["""{ "ingredients": "kana" }"""];
        yield return ["""{ "ingredients": [123] }"""];
        yield return ["""{ "ingredients": [] }"""];
        yield return ["""{ "ingredients": ["  ", ""] }"""];

        var twentyOne = JsonSerializer.Serialize(new
        {
            ingredients = Enumerable.Range(1, 21).Select(i => $"aines{i}").ToArray()
        });
        yield return [twentyOne];

        var tooLongItem = JsonSerializer.Serialize(new
        {
            ingredients = new[] { new string('a', 61) }
        });
        yield return [tooLongItem];
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public async Task ExecuteAsync_WithInvalidInput_ReturnsStructuredErrorWithoutInternalDetails(string rawJson)
    {
        var (connection, dbContext) = await CreateSeededInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var tool = new SearchRecipesTool(new RecipeSearchService(dbContext));
            using var argsDoc = JsonDocument.Parse(rawJson);

            var result = await tool.ExecuteAsync(argsDoc.RootElement);

            Assert.False(result.Ok);
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
            Assert.DoesNotContain("Parameter", result.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("Exception", result.Error, StringComparison.Ordinal);
            Assert.DoesNotContain(" at ", result.Error, StringComparison.Ordinal);

            using var payloadDoc = JsonDocument.Parse(result.PayloadJson);
            var root = payloadDoc.RootElement;
            Assert.False(root.GetProperty("ok").GetBoolean());
            var payloadError = root.GetProperty("error").GetString();
            Assert.Equal(result.Error, payloadError);
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenServiceThrowsUnexpectedException_PropagatesException()
    {
        var tool = new SearchRecipesTool(new ThrowingRecipeSearchService());
        using var argsDoc = JsonDocument.Parse("""{ "ingredients": ["kana"] }""");

        await Assert.ThrowsAsync<InvalidOperationException>(() => tool.ExecuteAsync(argsDoc.RootElement));
    }
}
