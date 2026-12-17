using System.Text.Json;
using ArjenRuokaApuri.Api.Agent.Tools;
using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Models;
using ArjenRuokaApuri.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Tests;

public class ListSavedMealsToolTests
{
    private static async Task<(SqliteConnection Connection, AppDbContext DbContext)> CreateInMemoryDbAsync(
        params SavedMeal[] meals)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new AppDbContext(options);
        DatabaseInitializer.Initialize(dbContext);

        if (meals.Length > 0)
        {
            dbContext.SavedMeals.AddRange(meals);
            await dbContext.SaveChangesAsync();
        }

        return (connection, dbContext);
    }

    [Fact]
    public void Metadata_ExposesNameDescriptionAndSchema()
    {
        var tool = new ListSavedMealsTool(null!);

        Assert.Equal("list_saved_meals", tool.Name);
        Assert.False(string.IsNullOrWhiteSpace(tool.Description));
        Assert.Contains("lukeva", tool.Description, StringComparison.OrdinalIgnoreCase);

        using var schemaDoc = JsonDocument.Parse(tool.ParametersJsonSchema);
        var root = schemaDoc.RootElement;
        Assert.Equal("object", root.GetProperty("type").GetString());
        Assert.False(root.GetProperty("additionalProperties").GetBoolean());

        var limitSchema = root.GetProperty("properties").GetProperty("limit");
        Assert.Equal("integer", limitSchema.GetProperty("type").GetString());
        Assert.Equal(1, limitSchema.GetProperty("minimum").GetInt32());
        Assert.Equal(50, limitSchema.GetProperty("maximum").GetInt32());
    }

    [Fact]
    public async Task ExecuteAsync_WithSavedMealsAndLimit_ReturnsNewestFirstWithoutModifyingDatabase()
    {
        var older = new SavedMeal
        {
            Title = "Vanhempi ateria",
            IngredientsJson = """["pasta"]""",
            Servings = 2,
            Notes = "Ohje 1",
            CreatedAt = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc)
        };
        var newer = new SavedMeal
        {
            Title = "Uudempi ateria",
            IngredientsJson = """["riisi", "kana"]""",
            Servings = 4,
            Notes = "Ohje 2",
            CreatedAt = new DateTime(2026, 12, 17, 11, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc)
        };

        var (connection, dbContext) = await CreateInMemoryDbAsync(older, newer);

        await using (connection)
        await using (dbContext)
        {
            var tool = new ListSavedMealsTool(new SavedMealService(dbContext));

            using var defaultArgs = JsonDocument.Parse("{}");
            var allResult = await tool.ExecuteAsync(defaultArgs.RootElement);
            Assert.True(allResult.Ok);

            using var allDoc = JsonDocument.Parse(allResult.PayloadJson);
            Assert.Equal(2, allDoc.RootElement.GetProperty("count").GetInt32());
            Assert.Equal("Uudempi ateria", allDoc.RootElement.GetProperty("meals")[0].GetProperty("title").GetString());

            using var limitArgs = JsonDocument.Parse("""{ "limit": 1 }""");
            var limitedResult = await tool.ExecuteAsync(limitArgs.RootElement);
            Assert.True(limitedResult.Ok);

            using var limitedDoc = JsonDocument.Parse(limitedResult.PayloadJson);
            Assert.Equal(1, limitedDoc.RootElement.GetProperty("count").GetInt32());
            Assert.Equal("Uudempi ateria", limitedDoc.RootElement.GetProperty("meals")[0].GetProperty("title").GetString());

            Assert.Equal(2, await dbContext.SavedMeals.CountAsync());
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenEmpty_ReturnsZeroMealsAndMessage()
    {
        var (connection, dbContext) = await CreateInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var tool = new ListSavedMealsTool(new SavedMealService(dbContext));
            using var argsDoc = JsonDocument.Parse("{}");

            var result = await tool.ExecuteAsync(argsDoc.RootElement);
            Assert.True(result.Ok);

            using var payloadDoc = JsonDocument.Parse(result.PayloadJson);
            Assert.Equal(0, payloadDoc.RootElement.GetProperty("count").GetInt32());
            Assert.Equal(0, payloadDoc.RootElement.GetProperty("meals").GetArrayLength());
            Assert.False(string.IsNullOrWhiteSpace(payloadDoc.RootElement.GetProperty("message").GetString()));
        }
    }

    [Theory]
    [InlineData("""[]""")]
    [InlineData("""{ "limit": 0 }""")]
    [InlineData("""{ "limit": 51 }""")]
    [InlineData("""{ "limit": "abc" }""")]
    [InlineData("""{ "limit": 5, "extra": true }""")]
    public async Task ExecuteAsync_WithInvalidInput_ReturnsStructuredError(string rawJson)
    {
        var (connection, dbContext) = await CreateInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var tool = new ListSavedMealsTool(new SavedMealService(dbContext));
            using var argsDoc = JsonDocument.Parse(rawJson);

            var result = await tool.ExecuteAsync(argsDoc.RootElement);
            Assert.False(result.Ok);
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
            Assert.DoesNotContain("Parameter", result.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("Exception", result.Error, StringComparison.Ordinal);

            using var payloadDoc = JsonDocument.Parse(result.PayloadJson);
            Assert.False(payloadDoc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal(result.Error, payloadDoc.RootElement.GetProperty("error").GetString());
        }
    }
}
