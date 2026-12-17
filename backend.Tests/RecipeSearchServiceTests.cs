using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Models;
using ArjenRuokaApuri.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Tests;

public class RecipeSearchServiceTests
{
    private static async Task<(SqliteConnection Connection, AppDbContext DbContext)> CreateInMemoryDbAsync(
        params Recipe[] recipes)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        if (recipes.Length > 0)
        {
            dbContext.Recipes.AddRange(recipes);
            await dbContext.SaveChangesAsync();
        }

        return (connection, dbContext);
    }

    [Fact]
    public async Task SearchByIngredients_WithThreeExampleIngredients_RanksBestMatchesFirstAndExcludesNonMatches()
    {
        var (connection, dbContext) = await CreateInMemoryDbAsync(
            new Recipe
            {
                Title = "Kermainen kanapasta",
                Instructions = "Paista kanasuikaleet, keitä pasta ja sekoita ruokakerman kanssa.",
                PrepMinutes = 20,
                DefaultServings = 4,
                PriceTier = "Edullinen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "kanasuikaleet", Amount = "300 g" },
                    new RecipeIngredient { Name = "pasta", Amount = "300 g" },
                    new RecipeIngredient { Name = "ruokakerma", Amount = "2 dl" },
                    new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" }
                ]
            },
            new Recipe
            {
                Title = "Tomaattinen linssikeitto",
                Instructions = "Kuullota sipuli ja valkosipuli, keitä linssit tomaattimurskassa.",
                PrepMinutes = 25,
                DefaultServings = 4,
                PriceTier = "Edullinen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "punaiset linssit", Amount = "2 dl" },
                    new RecipeIngredient { Name = "tomaattimurska", Amount = "400 g" },
                    new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" },
                    new RecipeIngredient { Name = "valkosipuli", Amount = "2 kynttä" }
                ]
            },
            new Recipe
            {
                Title = "Kana-riisivuoka",
                Instructions = "Sekoita ainekset vuokaan ja paista uunissa.",
                PrepMinutes = 35,
                DefaultServings = 4,
                PriceTier = "Edullinen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "kanasuikaleet", Amount = "300 g" },
                    new RecipeIngredient { Name = "riisi", Amount = "3 dl" },
                    new RecipeIngredient { Name = "ruokakerma", Amount = "2 dl" },
                    new RecipeIngredient { Name = "herne-maissi-paprika", Amount = "200 g" }
                ]
            });

        await using (connection)
        await using (dbContext)
        {
            var service = new RecipeSearchService(dbContext);
            var results = await service.SearchByIngredientsAsync(["kana", "pasta", "kerma"]);

            Assert.Equal(2, results.Count);

            var first = results[0];
            Assert.Equal("Kermainen kanapasta", first.Title);
            Assert.Equal(3, first.MatchedCount);
            Assert.Equal(4, first.TotalIngredientCount);
            Assert.Contains("kanasuikaleet", first.MatchedIngredients);
            Assert.Contains("pasta", first.MatchedIngredients);
            Assert.Contains("ruokakerma", first.MatchedIngredients);
            Assert.Contains("sipuli", first.MissingIngredients);

            var second = results[1];
            Assert.Equal("Kana-riisivuoka", second.Title);
            Assert.Equal(2, second.MatchedCount);
            Assert.Equal(4, second.TotalIngredientCount);
        }
    }

    [Fact]
    public async Task SearchByIngredients_SingleIngredientThenRefined_NarrowsAndReranksMatches()
    {
        var (connection, dbContext) = await CreateInMemoryDbAsync(
            new Recipe
            {
                Title = "Munakas",
                Instructions = "Vatkaa ja paista.",
                PrepMinutes = 10,
                DefaultServings = 1,
                PriceTier = "Edullinen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "kananmuna", Amount = "3 kpl" },
                    new RecipeIngredient { Name = "juusto", Amount = "50 g" }
                ]
            },
            new Recipe
            {
                Title = "Makaronilaatikko",
                Instructions = "Paista uunissa.",
                PrepMinutes = 45,
                DefaultServings = 4,
                PriceTier = "Edullinen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "makaroni", Amount = "400 g" },
                    new RecipeIngredient { Name = "jauheliha", Amount = "400 g" },
                    new RecipeIngredient { Name = "kananmuna", Amount = "2 kpl" },
                    new RecipeIngredient { Name = "maito", Amount = "5 dl" }
                ]
            });

        await using (connection)
        await using (dbContext)
        {
            var service = new RecipeSearchService(dbContext);

            var broad = await service.SearchByIngredientsAsync(["kananmuna"]);
            Assert.Equal(2, broad.Count);
            Assert.Equal("Munakas", broad[0].Title);

            var refined = await service.SearchByIngredientsAsync(["kananmuna", "makaroni", "jauheliha"]);
            Assert.Equal(2, refined.Count);
            Assert.Equal("Makaronilaatikko", refined[0].Title);
            Assert.Equal(3, refined[0].MatchedCount);
            Assert.Equal(4, refined[0].TotalIngredientCount);
            Assert.Equal(["maito"], refined[0].MissingIngredients);
        }
    }

    [Fact]
    public async Task SearchByIngredients_TieBreaking_PrefersFewerMissingThenCheaperThenFaster()
    {
        var (connection, dbContext) = await CreateInMemoryDbAsync(
            new Recipe
            {
                Title = "Keskihintainen nopea",
                Instructions = "Paista.",
                PrepMinutes = 15,
                DefaultServings = 2,
                PriceTier = "Keskihintainen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "lohi", Amount = "300 g" },
                    new RecipeIngredient { Name = "peruna", Amount = "400 g" }
                ]
            },
            new Recipe
            {
                Title = "Edullinen hidas",
                Instructions = "Hauduta.",
                PrepMinutes = 40,
                DefaultServings = 2,
                PriceTier = "Edullinen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "lohi", Amount = "200 g" },
                    new RecipeIngredient { Name = "riisi", Amount = "2 dl" }
                ]
            },
            new Recipe
            {
                Title = "Edullinen nopea",
                Instructions = "Paista.",
                PrepMinutes = 20,
                DefaultServings = 2,
                PriceTier = "Edullinen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "lohi", Amount = "200 g" },
                    new RecipeIngredient { Name = "pasta", Amount = "200 g" }
                ]
            });

        await using (connection)
        await using (dbContext)
        {
            var service = new RecipeSearchService(dbContext);
            var results = await service.SearchByIngredientsAsync(["lohi"]);

            Assert.Equal(
                ["Edullinen nopea", "Edullinen hidas", "Keskihintainen nopea"],
                results.Select(r => r.Title).ToArray());
        }
    }

    [Fact]
    public async Task SearchByIngredients_MultiWordAndFullMatch_ReturnsZeroMissingIngredients()
    {
        var (connection, dbContext) = await CreateInMemoryDbAsync(
            new Recipe
            {
                Title = "Linssikeitto",
                Instructions = "Keitä.",
                PrepMinutes = 25,
                DefaultServings = 4,
                PriceTier = "Edullinen",
                Ingredients =
                [
                    new RecipeIngredient { Name = "punainen linssi", Amount = "2 dl" },
                    new RecipeIngredient { Name = "tomaattimurska", Amount = "400 g" }
                ]
            });

        await using (connection)
        await using (dbContext)
        {
            var service = new RecipeSearchService(dbContext);
            var results = await service.SearchByIngredientsAsync(["punainen linssi", "tomaattimurska"]);

            var match = Assert.Single(results);
            Assert.Equal(2, match.MatchedCount);
            Assert.Equal(2, match.TotalIngredientCount);
            Assert.Empty(match.MissingIngredients);
        }
    }

    [Fact]
    public async Task SearchByIngredients_EmptyOrWhitespaceInput_ThrowsArgumentException()
    {
        var (connection, dbContext) = await CreateInMemoryDbAsync();

        await using (connection)
        await using (dbContext)
        {
            var service = new RecipeSearchService(dbContext);

            await Assert.ThrowsAsync<ArgumentException>(() => service.SearchByIngredientsAsync([]));
            await Assert.ThrowsAsync<ArgumentException>(() => service.SearchByIngredientsAsync(["  ", ""]));
        }
    }

    [Fact]
    public async Task SearchByIngredients_NoMatches_ReturnsEmptyList()
    {
        var (connection, dbContext) = await CreateInMemoryDbAsync(
            new Recipe
            {
                Title = "Kaurapuuro",
                Instructions = "Keitä.",
                PrepMinutes = 10,
                DefaultServings = 1,
                PriceTier = "Edullinen",
                Ingredients = [new RecipeIngredient { Name = "kaurahiutale", Amount = "1 dl" }]
            });

        await using (connection)
        await using (dbContext)
        {
            var service = new RecipeSearchService(dbContext);
            var results = await service.SearchByIngredientsAsync(["tryffeli"]);

            Assert.Empty(results);
        }
    }
}
