using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ArjenRuokaApuri.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace ArjenRuokaApuri.Tests;

public class SavedMealsApiTests
{
    private static WebApplicationFactory<Program> CreateFactory(string tempDbPath) =>
        new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={tempDbPath}");
            });

    [Fact]
    public async Task SavedMealsLifecycle_PersistsAcrossFactoryRestart_AndSupportsUpdateAndDelete()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-meals-api-{Guid.NewGuid():N}.db");

        try
        {
            int createdId;

            // Ensimmäinen palvelininstanssi: luo kaksi ateriaa ja tarkista järjestys
            await using (var factory1 = CreateFactory(tempDbPath))
            {
                using var client1 = factory1.CreateClient();

                var post1 = await client1.PostAsJsonAsync("/api/meals", new SaveMealRequest(
                    null,
                    "Ensimmäinen ateria",
                    ["pasta", "tomaatti"],
                    2,
                    "Muistiinpano 1"));
                Assert.Equal(HttpStatusCode.Created, post1.StatusCode);

                var created1 = await post1.Content.ReadFromJsonAsync<SavedMealDto>();
                Assert.NotNull(created1);
                createdId = created1.Id;
                Assert.True(createdId > 0);

                var post2 = await client1.PostAsJsonAsync("/api/meals", new SaveMealRequest(
                    null,
                    "Uudempi ateria",
                    ["riisi", "kana"],
                    4,
                    "Muistiinpano 2"));
                Assert.Equal(HttpStatusCode.Created, post2.StatusCode);

                var list1 = await client1.GetFromJsonAsync<List<SavedMealDto>>("/api/meals");
                Assert.NotNull(list1);
                Assert.Equal(2, list1.Count);
                Assert.Equal("Uudempi ateria", list1[0].Title);
            }

            // Toinen palvelininstanssi samalla SQLite-tiedostolla (simuloi palvelimen uudelleenkäynnistystä)
            await using (var factory2 = CreateFactory(tempDbPath))
            {
                using var client2 = factory2.CreateClient();

                var listAfterRestart = await client2.GetFromJsonAsync<List<SavedMealDto>>("/api/meals");
                Assert.NotNull(listAfterRestart);
                Assert.Equal(2, listAfterRestart.Count);

                var rawListJson = await client2.GetStringAsync("/api/meals");
                using (var listDoc = JsonDocument.Parse(rawListJson))
                {
                    var updatedAtRaw = listDoc.RootElement[0].GetProperty("updatedAt").GetString();
                    Assert.NotNull(updatedAtRaw);
                    Assert.EndsWith("Z", updatedAtRaw, StringComparison.Ordinal);
                }

                var putResponse = await client2.PutAsJsonAsync($"/api/meals/{createdId}", new SaveMealRequest(
                    null,
                    "Muokattu ensimmäinen",
                    ["pasta", "tomaatti", "basilika"],
                    3,
                    "Päivitetty ohje"));
                Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);

                var updated = await putResponse.Content.ReadFromJsonAsync<SavedMealDto>();
                Assert.NotNull(updated);
                Assert.Equal("Muokattu ensimmäinen", updated.Title);

                var deleteResponse = await client2.DeleteAsync($"/api/meals/{createdId}");
                Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

                var getMissing = await client2.GetAsync($"/api/meals/{createdId}");
                Assert.Equal(HttpStatusCode.NotFound, getMissing.StatusCode);
            }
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
    public async Task PostAndPutAndDelete_InvalidOrMissingMeal_ReturnsExpectedErrorCodes()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-meals-err-{Guid.NewGuid():N}.db");

        try
        {
            await using var factory = CreateFactory(tempDbPath);
            using var client = factory.CreateClient();

            var badPost = await client.PostAsJsonAsync("/api/meals", new SaveMealRequest(
                null,
                "",
                [],
                0,
                null));
            Assert.Equal(HttpStatusCode.BadRequest, badPost.StatusCode);

            using var badPostJson = await JsonDocument.ParseAsync(await badPost.Content.ReadAsStreamAsync());
            var badPostError = badPostJson.RootElement.GetProperty("error").GetString();
            Assert.False(string.IsNullOrWhiteSpace(badPostError));
            Assert.DoesNotContain("Parameter", badPostError, StringComparison.Ordinal);

            using var invalidJsonContent = new StringContent("{invalid", Encoding.UTF8, "application/json");
            var invalidJsonResponse = await client.PostAsync("/api/meals", invalidJsonContent);
            Assert.Equal(HttpStatusCode.BadRequest, invalidJsonResponse.StatusCode);

            var invalidJsonBody = await invalidJsonResponse.Content.ReadAsStringAsync();
            Assert.DoesNotContain("Exception", invalidJsonBody, StringComparison.Ordinal);
            Assert.DoesNotContain(" at ", invalidJsonBody, StringComparison.Ordinal);
            using var invalidDoc = JsonDocument.Parse(invalidJsonBody);
            var invalidError = invalidDoc.RootElement.GetProperty("error").GetString();
            Assert.False(string.IsNullOrWhiteSpace(invalidError));

            var missingPut = await client.PutAsJsonAsync("/api/meals/99999", new SaveMealRequest(
                null,
                "Kelvollinen nimi",
                ["pasta"],
                2,
                null));
            Assert.Equal(HttpStatusCode.NotFound, missingPut.StatusCode);

            var missingDelete = await client.DeleteAsync("/api/meals/99999");
            Assert.Equal(HttpStatusCode.NotFound, missingDelete.StatusCode);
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
