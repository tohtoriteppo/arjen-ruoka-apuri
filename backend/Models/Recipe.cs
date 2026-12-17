namespace ArjenRuokaApuri.Api.Models;

public class Recipe
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public int PrepMinutes { get; set; }
    public int DefaultServings { get; set; }
    public string PriceTier { get; set; } = string.Empty;
    public List<RecipeIngredient> Ingredients { get; set; } = [];
}

public class RecipeIngredient
{
    public int Id { get; set; }
    public int RecipeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Amount { get; set; } = string.Empty;
    public Recipe? Recipe { get; set; }
}
