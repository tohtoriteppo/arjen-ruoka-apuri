using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Api.Data;

public static class DatabaseInitializer
{
    public static void Initialize(AppDbContext dbContext)
    {
        dbContext.Database.EnsureCreated();

        var connectionString = dbContext.Database.GetConnectionString() ?? string.Empty;
        if (!connectionString.Contains(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            dbContext.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
        }

        dbContext.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS PendingActions (
                Id TEXT PRIMARY KEY NOT NULL,
                ActionType TEXT NOT NULL,
                Status TEXT NOT NULL,
                TargetMealId INTEGER NULL,
                Title TEXT NOT NULL,
                Summary TEXT NOT NULL,
                Consequence TEXT NOT NULL,
                PayloadJson TEXT NOT NULL,
                ContentHash TEXT NOT NULL,
                IdempotencyKey TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                ExpiresAtUtc TEXT NOT NULL,
                ResolvedAtUtc TEXT NULL,
                LastError TEXT NULL
            );
            """);

        if (!dbContext.Recipes.Any())
        {
            dbContext.Recipes.AddRange(RecipeSeedData.CreateDefaultRecipes());
            dbContext.SaveChanges();
        }
    }
}
