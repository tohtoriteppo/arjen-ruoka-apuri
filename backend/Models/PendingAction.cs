namespace ArjenRuokaApuri.Api.Models;

/// <summary>
/// Odottava peruuttamaton tai ulkoinen toiminto, joka vaatii käyttäjän eksplisiittisen hyväksynnän ennen suoritusta.
/// </summary>
public class PendingAction
{
    public string Id { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string Status { get; set; } = "pending";
    public int? TargetMealId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Consequence { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public string ContentHash { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string CreatedAtUtc { get; set; } = string.Empty;
    public string ExpiresAtUtc { get; set; } = string.Empty;
    public string? ResolvedAtUtc { get; set; }
    public string? LastError { get; set; }
}
