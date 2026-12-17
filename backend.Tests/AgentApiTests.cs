using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace ArjenRuokaApuri.Tests;

public class AgentApiTests
{
    private static WebApplicationFactory<Program> CreateFactory(string tempDbPath) =>
        new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={tempDbPath}");
            });

    [Fact]
    public async Task PostAgentChat_InOfflineMode_UsesSearchToolAndReturnsGroundedRecipes()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-agent-{Guid.NewGuid():N}.db");

        try
        {
            await using var factory = CreateFactory(tempDbPath);
            using var client = factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/agent/chat", new
            {
                message = "kana, pasta, kerma"
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            var root = json.RootElement;
            Assert.Equal("offline", root.GetProperty("mode").GetString());
            Assert.Equal("completed", root.GetProperty("stopReason").GetString());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("reply").GetString()));
            Assert.Contains("search_recipes", root.GetProperty("toolsUsed").EnumerateArray().Select(e => e.GetString()));
            Assert.True(root.GetProperty("referencedRecipeIds").GetArrayLength() >= 1);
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
    public async Task PostAgentChat_WithInvalidMessage_ReturnsBadRequestWithCleanError()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-agent-err-{Guid.NewGuid():N}.db");

        try
        {
            await using var factory = CreateFactory(tempDbPath);
            using var client = factory.CreateClient();

            var emptyResponse = await client.PostAsJsonAsync("/api/agent/chat", new
            {
                message = "   "
            });
            Assert.Equal(HttpStatusCode.BadRequest, emptyResponse.StatusCode);

            using var emptyDoc = await JsonDocument.ParseAsync(await emptyResponse.Content.ReadAsStreamAsync());
            var emptyError = emptyDoc.RootElement.GetProperty("error").GetString();
            Assert.False(string.IsNullOrWhiteSpace(emptyError));
            Assert.DoesNotContain("Parameter", emptyError, StringComparison.Ordinal);

            var tooLongResponse = await client.PostAsJsonAsync("/api/agent/chat", new
            {
                message = new string('x', 1001)
            });
            Assert.Equal(HttpStatusCode.BadRequest, tooLongResponse.StatusCode);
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
