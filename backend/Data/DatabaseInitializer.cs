namespace ArjenRuokaApuri.Api.Data;

public static class DatabaseInitializer
{
    public static void Initialize(AppDbContext dbContext)
    {
        dbContext.Database.EnsureCreated();

        if (!dbContext.Recipes.Any())
        {
            dbContext.Recipes.AddRange(RecipeSeedData.CreateDefaultRecipes());
            dbContext.SaveChanges();
        }
    }
}
