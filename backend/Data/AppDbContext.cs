using ArjenRuokaApuri.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Api.Data;

/// <summary>
/// Sovelluksen paikallinen SQLite-tietokantakonteksti.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<SavedMeal> SavedMeals => Set<SavedMeal>();
    public DbSet<PendingAction> PendingActions => Set<PendingAction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Recipe>()
            .HasMany(r => r.Ingredients)
            .WithOne(i => i.Recipe)
            .HasForeignKey(i => i.RecipeId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<SavedMeal>()
            .HasOne<Recipe>()
            .WithMany()
            .HasForeignKey(m => m.SourceRecipeId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
