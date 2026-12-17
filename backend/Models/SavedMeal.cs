namespace ArjenRuokaApuri.Api.Models;

public class SavedMeal
{
    public int Id { get; set; }
    public int? SourceRecipeId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string IngredientsJson { get; set; } = "[]";
    public int Servings { get; set; }
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
