namespace ArjenRuokaApuri.Api.Services;

public record SaveMealRequest(
    int? SourceRecipeId,
    string Title,
    IReadOnlyList<string> Ingredients,
    int Servings,
    string? Notes);

public record SavedMealDto(
    int Id,
    int? SourceRecipeId,
    string Title,
    IReadOnlyList<string> Ingredients,
    int Servings,
    string Notes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public interface ISavedMealService
{
    Task<IReadOnlyList<SavedMealDto>> GetAllAsync(CancellationToken ct = default);
    Task<SavedMealDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<SavedMealDto> CreateAsync(SaveMealRequest request, CancellationToken ct = default);
    Task<SavedMealDto?> UpdateAsync(int id, SaveMealRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
