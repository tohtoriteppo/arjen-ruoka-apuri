using System.Net;
using System.Net.Http.Json;
using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ArjenRuokaApuri.Tests;

public class HealthSmokeTests
{
    [Fact]
    public async Task HealthService_ReturnsOk_WhenConnectedToSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var service = new HealthService(dbContext);
        var result = await service.GetHealthAsync();

        Assert.Equal("ok", result.Status);
        Assert.True(result.DatabaseConnected);
        Assert.Equal("scaffold", result.Stage);
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsOkAndDatabaseConnected_WithTemporarySqliteFile()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-smoke-{Guid.NewGuid():N}.db");

        try
        {
            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={tempDbPath}");
                });

            using var client = factory.CreateClient();
            var response = await client.GetAsync("/api/health");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var payload = await response.Content.ReadFromJsonAsync<HealthStatus>();
            Assert.NotNull(payload);
            Assert.Equal("ok", payload.Status);
            Assert.True(payload.DatabaseConnected);
            Assert.Equal("scaffold", payload.Stage);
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
