using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace ArjenRuokaApuri.Tests;

public class RecipesApiTests
{
    private static WebApplicationFactory<Program> CreateFactory(string tempDbPath) =>
        new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={tempDbPath}");
            });

    [Fact]
    public async Task PostSearch_WithThreeExampleIngredients_ReturnsSeededMatchesTopFirst()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-recipes-{Guid.NewGuid():N}.db");

        try
        {
            await using var factory = CreateFactory(tempDbPath);
            using var client = factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/recipes/search", new
            {
                ingredients = new[] { "kana", "pasta", "kerma" }
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            var results = json.RootElement.GetProperty("results");
            Assert.True(results.GetArrayLength() >= 1);

            var top = results[0];
            Assert.Equal("Kermainen kanapasta", top.GetProperty("title").GetString());
            Assert.True(top.GetProperty("matchedCount").GetInt32() >= 3);
            Assert.True(top.GetProperty("missingIngredients").GetArrayLength() >= 1);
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

    [Fact]
    public async Task PostSearch_WithEmptyIngredients_ReturnsBadRequest()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-recipes-empty-{Guid.NewGuid():N}.db");

        try
        {
            await using var factory = CreateFactory(tempDbPath);
            using var client = factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/recipes/search", new
            {
                ingredients = new[] { "   ", "" }
            });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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

    [Fact]
    public async Task PostSearch_WithUnknownIngredient_ReturnsOkWithEmptyResults()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-recipes-none-{Guid.NewGuid():N}.db");

        try
        {
            await using var factory = CreateFactory(tempDbPath);
            using var client = factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/recipes/search", new
            {
                ingredients = new[] { "sahrami-kaviaari" }
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            var results = json.RootElement.GetProperty("results");
            Assert.Equal(0, results.GetArrayLength());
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
