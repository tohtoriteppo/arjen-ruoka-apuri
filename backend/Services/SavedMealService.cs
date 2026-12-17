using System.Text.Json;
using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Api.Services;

/// <summary>
/// HTTP-riippumaton palvelu käyttäjän muokkaamien aterioiden tallentamiseen ja hallintaan.
/// </summary>
public class SavedMealService(AppDbContext dbContext) : ISavedMealService
{
    public async Task<IReadOnlyList<SavedMealDto>> GetAllAsync(CancellationToken ct = default)
    {
        var entities = await dbContext.SavedMeals
            .AsNoTracking()
            .OrderByDescending(m => m.UpdatedAt)
            .ThenByDescending(m => m.Id)
            .ToListAsync(ct);

        return entities.Select(ToDto).ToList();
    }

    public async Task<SavedMealDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var entity = await dbContext.SavedMeals
            .AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == id, ct);

        return entity is null ? null : ToDto(entity);
    }

    public async Task<SavedMealDto> CreateAsync(SaveMealRequest request, CancellationToken ct = default)
    {
        var (title, ingredients, servings, notes) = ValidateAndNormalize(request);
        await EnsureSourceRecipeExistsIfSetAsync(request.SourceRecipeId, ct);

        var now = DateTime.UtcNow;
        var entity = new SavedMeal
        {
            SourceRecipeId = request.SourceRecipeId,
            Title = title,
            IngredientsJson = JsonSerializer.Serialize(ingredients),
            Servings = servings,
            Notes = notes,
            CreatedAt = now,
            UpdatedAt = now
        };

        dbContext.SavedMeals.Add(entity);
        await dbContext.SaveChangesAsync(ct);

        return ToDto(entity);
    }

    public async Task<SavedMealDto?> UpdateAsync(int id, SaveMealRequest request, CancellationToken ct = default)
    {
        var entity = await dbContext.SavedMeals.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (entity is null)
        {
            return null;
        }

        var (title, ingredients, servings, notes) = ValidateAndNormalize(request);
        await EnsureSourceRecipeExistsIfSetAsync(request.SourceRecipeId, ct);

        entity.SourceRecipeId = request.SourceRecipeId;
        entity.Title = title;
        entity.IngredientsJson = JsonSerializer.Serialize(ingredients);
        entity.Servings = servings;
        entity.Notes = notes;
        entity.UpdatedAt = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);

        return ToDto(entity);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var entity = await dbContext.SavedMeals.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (entity is null)
        {
            return false;
        }

        dbContext.SavedMeals.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    private async Task EnsureSourceRecipeExistsIfSetAsync(int? sourceRecipeId, CancellationToken ct)
    {
        if (!sourceRecipeId.HasValue)
        {
            return;
        }

        var exists = await dbContext.Recipes.AnyAsync(r => r.Id == sourceRecipeId.Value, ct);
        if (!exists)
        {
            throw new ArgumentException("Valittua pohjareseptiä ei löytynyt.");
        }
    }

    private static (string Title, List<string> Ingredients, int Servings, string Notes) ValidateAndNormalize(
        SaveMealRequest request)
    {
        var title = request.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Aterian nimi on pakollinen.");
        }

        if (title.Length > 120)
        {
            throw new ArgumentException("Aterian nimi saa olla enintään 120 merkkiä.");
        }

        var ingredients = (request.Ingredients ?? [])
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Select(i => i.Trim())
            .ToList();

        if (ingredients.Count == 0)
        {
            throw new ArgumentException("Lisää vähintään yksi raaka-aine.");
        }

        if (ingredients.Count > 50)
        {
            throw new ArgumentException("Ateria voi sisältää enintään 50 raaka-ainetta.");
        }

        if (ingredients.Any(i => i.Length > 120))
        {
            throw new ArgumentException("Yksittäinen raaka-aine saa olla enintään 120 merkkiä.");
        }

        if (request.Servings is < 1 or > 20)
        {
            throw new ArgumentException("Annosmäärän tulee olla 1–20.");
        }

        var notes = request.Notes?.Trim() ?? string.Empty;
        if (notes.Length > 2000)
        {
            throw new ArgumentException("Muistiinpano saa olla enintään 2000 merkkiä.");
        }

        return (title, ingredients, request.Servings, notes);
    }

    private static SavedMealDto ToDto(SavedMeal entity)
    {
        var ingredients = JsonSerializer.Deserialize<List<string>>(entity.IngredientsJson) ?? [];
        return new SavedMealDto(
            entity.Id,
            entity.SourceRecipeId,
            entity.Title,
            ingredients,
            entity.Servings,
            entity.Notes,
            DateTime.SpecifyKind(entity.CreatedAt, DateTimeKind.Utc),
            DateTime.SpecifyKind(entity.UpdatedAt, DateTimeKind.Utc));
    }
}
