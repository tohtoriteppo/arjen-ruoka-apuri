using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Models;
using ArjenRuokaApuri.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Tests;

public class SavedMealServiceTests
{
    [Fact]
    public async Task CreateAsync_CustomizedFromRecipe_SavesChangesWithoutModifyingOriginalRecipe()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-meal-svc-{Guid.NewGuid():N}.db");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={tempDbPath}")
                .Options;

            int sourceRecipeId;
            await using (var db = new AppDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                var recipe = new Recipe
                {
                    Title = "Kermainen kanapasta",
                    Instructions = "Alkuperäinen ohje.",
                    PrepMinutes = 20,
                    DefaultServings = 4,
                    PriceTier = "Edullinen",
                    Ingredients =
                    [
                        new RecipeIngredient { Name = "kanasuikaleet", Amount = "300 g" },
                        new RecipeIngredient { Name = "pasta", Amount = "300 g" }
                    ]
                };
                db.Recipes.Add(recipe);
                await db.SaveChangesAsync();
                sourceRecipeId = recipe.Id;

                var service = new SavedMealService(db);
                var created = await service.CreateAsync(new SaveMealRequest(
                    sourceRecipeId,
                    "Oma mausteinen kanapasta",
                    ["kanasuikaleet 300 g", "täysjyväpasta 300 g", "valkosipuli"],
                    2,
                    "Lisäsin chiliä."));

                Assert.True(created.Id > 0);
                Assert.Equal(sourceRecipeId, created.SourceRecipeId);
                Assert.Equal("Oma mausteinen kanapasta", created.Title);
                Assert.Equal(["kanasuikaleet 300 g", "täysjyväpasta 300 g", "valkosipuli"], created.Ingredients);
                Assert.Equal(2, created.Servings);
                Assert.Equal("Lisäsin chiliä.", created.Notes);
            }

            // Simuloi uudelleenkäynnistys uudella DbContext-instanssilla (AC-4 & AC-5)
            await using (var reloadedDb = new AppDbContext(options))
            {
                var reloadedService = new SavedMealService(reloadedDb);
                var meals = await reloadedService.GetAllAsync();

                var saved = Assert.Single(meals);
                Assert.Equal("Oma mausteinen kanapasta", saved.Title);
                Assert.Equal(2, saved.Servings);
                Assert.Equal(DateTimeKind.Utc, saved.CreatedAt.Kind);
                Assert.Equal(DateTimeKind.Utc, saved.UpdatedAt.Kind);

                var originalRecipe = await reloadedDb.Recipes
                    .Include(r => r.Ingredients)
                    .SingleAsync(r => r.Id == sourceRecipeId);
                Assert.Equal("Kermainen kanapasta", originalRecipe.Title);
                Assert.Equal("Alkuperäinen ohje.", originalRecipe.Instructions);
                Assert.Equal(4, originalRecipe.DefaultServings);
                Assert.Equal(["kanasuikaleet", "pasta"], originalRecipe.Ingredients.Select(i => i.Name).ToArray());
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
    public async Task UpdateAndDeleteAsync_PersistsChangesAcrossDbContexts()
    {
        var tempDbPath = Path.Combine(AppContext.BaseDirectory, $"ruokaapuri-meal-crud-{Guid.NewGuid():N}.db");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={tempDbPath}")
                .Options;

            int mealId;
            await using (var db = new AppDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                var service = new SavedMealService(db);
                var created = await service.CreateAsync(new SaveMealRequest(
                    null,
                    "Arkipasta",
                    ["pasta", "tomaattimurska"],
                    3,
                    "Nopea lounas"));
                mealId = created.Id;

                var updated = await service.UpdateAsync(mealId, new SaveMealRequest(
                    null,
                    "Arkipasta v2",
                    ["pasta", "tomaattimurska", "juusto"],
                    4,
                    "Lisätty juustoa"));

                Assert.NotNull(updated);
                Assert.Equal("Arkipasta v2", updated.Title);
                Assert.Equal(4, updated.Servings);
                Assert.Equal(3, updated.Ingredients.Count);
            }

            await using (var db2 = new AppDbContext(options))
            {
                var service2 = new SavedMealService(db2);
                var fetched = await service2.GetByIdAsync(mealId);
                Assert.NotNull(fetched);
                Assert.Equal("Arkipasta v2", fetched.Title);

                var deleted = await service2.DeleteAsync(mealId);
                Assert.True(deleted);
                Assert.Null(await service2.GetByIdAsync(mealId));
                Assert.False(await service2.DeleteAsync(99999));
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

    [Theory]
    [InlineData("", new[] { "pasta" }, 2)]
    [InlineData("   ", new[] { "pasta" }, 2)]
    [InlineData("Pasta", new string[0], 2)]
    [InlineData("Pasta", new[] { "  " }, 2)]
    [InlineData("Pasta", new[] { "pasta" }, 0)]
    [InlineData("Pasta", new[] { "pasta" }, 21)]
    public async Task CreateAsync_InvalidInput_ThrowsArgumentException(string title, string[] ingredients, int servings)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var service = new SavedMealService(db);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(new SaveMealRequest(null, title, ingredients, servings, null)));
        Assert.DoesNotContain("Parameter", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateAsync_ExceedingMaxLengthsOrIngredientCount_ThrowsCleanArgumentException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var service = new SavedMealService(db);

        var tooLongTitle = new string('a', 121);
        var tooLongNotes = new string('b', 2001);
        var tooManyIngredients = Enumerable.Range(1, 51).Select(i => $"aines {i}").ToArray();
        var tooLongIngredient = new string('c', 121);

        var titleEx = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(new SaveMealRequest(null, tooLongTitle, ["pasta"], 2, null)));
        Assert.DoesNotContain("Parameter", titleEx.Message, StringComparison.Ordinal);

        var notesEx = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(new SaveMealRequest(null, "Pasta", ["pasta"], 2, tooLongNotes)));
        Assert.DoesNotContain("Parameter", notesEx.Message, StringComparison.Ordinal);

        var countEx = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(new SaveMealRequest(null, "Pasta", tooManyIngredients, 2, null)));
        Assert.DoesNotContain("Parameter", countEx.Message, StringComparison.Ordinal);

        var ingredientLenEx = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(new SaveMealRequest(null, "Pasta", [tooLongIngredient], 2, null)));
        Assert.DoesNotContain("Parameter", ingredientLenEx.Message, StringComparison.Ordinal);
    }
}
