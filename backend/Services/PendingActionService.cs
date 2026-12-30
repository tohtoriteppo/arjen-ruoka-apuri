using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ArjenRuokaApuri.Api.Services;

public enum ExternalExecutionStatus
{
    NotExecuted,
    Completed
}

public sealed record PendingActionOptions(TimeSpan? DefaultExpiry = null)
{
    public TimeSpan Expiry => DefaultExpiry ?? TimeSpan.FromMinutes(15);
}

public interface IExternalActionAdapter
{
    Task ExecuteAsync(string idempotencyKey, string payloadJson, CancellationToken ct = default);
    Task<ExternalExecutionStatus> GetExecutionStatusAsync(string idempotencyKey, CancellationToken ct = default);
}

/// <summary>
/// Turvallinen kuvitteellinen testisovitin (ei oikeita viestejä, maksuja tai verkkokutsuja).
/// </summary>
public sealed class InMemoryMockExternalActionAdapter : IExternalActionAdapter
{
    private readonly object _lock = new();
    private readonly HashSet<string> _completedKeys = new(StringComparer.Ordinal);

    public Task ExecuteAsync(string idempotencyKey, string payloadJson, CancellationToken ct = default)
    {
        lock (_lock)
        {
            _completedKeys.Add(idempotencyKey);
        }

        return Task.CompletedTask;
    }

    public Task<ExternalExecutionStatus> GetExecutionStatusAsync(string idempotencyKey, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_completedKeys.Contains(idempotencyKey)
                ? ExternalExecutionStatus.Completed
                : ExternalExecutionStatus.NotExecuted);
        }
    }
}

public interface IPendingActionTestHook
{
    void BeforeExternalCompletionCommit(string actionId);
}

public sealed class NoOpPendingActionTestHook : IPendingActionTestHook
{
    public void BeforeExternalCompletionCommit(string actionId)
    {
    }
}

public sealed record PendingActionDto(
    string Id,
    string ActionType,
    string Status,
    int? TargetMealId,
    string Title,
    string Summary,
    string Consequence,
    string ContentHash,
    string IdempotencyKey,
    string CreatedAtUtc,
    string ExpiresAtUtc,
    string? ResolvedAtUtc,
    string? LastError);

public sealed record PendingActionResult(
    int StatusCode,
    PendingActionDto? Action,
    string? ErrorCode = null,
    string? ErrorMessage = null);

public interface IPendingActionService
{
    Task<IReadOnlyList<PendingActionDto>> GetAllAsync(CancellationToken ct = default);
    Task<PendingActionDto?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<PendingActionResult> ProposeDeleteMealAsync(int mealId, CancellationToken ct = default);
    Task<PendingActionResult> ProposeMockShareAsync(string recipient, string summary, CancellationToken ct = default);
    Task<PendingActionResult> ApproveAsync(string id, string expectedContentHash, CancellationToken ct = default);
    Task<PendingActionResult> RejectAsync(string id, CancellationToken ct = default);
    Task<PendingActionResult> ReconcileAsync(string id, CancellationToken ct = default);
}

/// <summary>
/// Hallinnoi odottavia peruuttamattomia ja ulkoisia testitoimintoja atomisilla SQLite-transaktioilla.
/// Ulkoinen testisovitin ajetaan aina tietokantatransaktion ulkopuolella.
/// </summary>
public sealed class PendingActionService(
    AppDbContext dbContext,
    IExternalActionAdapter externalAdapter,
    IPendingActionTestHook testHook,
    PendingActionOptions options,
    TimeProvider timeProvider) : IPendingActionService
{
    private const string DeleteMealActionType = "delete_saved_meal";
    private const string MockShareActionType = "mock_share_meal_plan";
    private const string UtcFormat = "yyyy-MM-ddTHH:mm:ss.fffffffZ";

    public async Task<IReadOnlyList<PendingActionDto>> GetAllAsync(CancellationToken ct = default)
    {
        var items = await dbContext.PendingActions
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(ct);

        return items.Select(ToDto).ToList();
    }

    public async Task<PendingActionDto?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        var entity = await dbContext.PendingActions
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == id, ct);

        return entity is null ? null : ToDto(entity);
    }

    public async Task<PendingActionResult> ProposeDeleteMealAsync(int mealId, CancellationToken ct = default)
    {
        var meal = await dbContext.SavedMeals
            .AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == mealId, ct);

        if (meal is null)
        {
            return new PendingActionResult(404, null, "meal_not_found", "Poistettavaa ateriaa ei löytynyt.");
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = now.Add(options.Expiry);
        var payloadJson = JsonSerializer.Serialize(new { mealId = meal.Id, title = meal.Title });
        var action = new PendingAction
        {
            Id = Guid.NewGuid().ToString("N"),
            ActionType = DeleteMealActionType,
            Status = "pending",
            TargetMealId = meal.Id,
            Title = $"Poista tallennettu ateria: {meal.Title}",
            Summary = $"Kohde-ID {meal.Id}, annoksia {meal.Servings}.",
            Consequence = "Ateria poistetaan pysyvästi paikallisesta tietokannasta. Toimintoa ei voi perua.",
            PayloadJson = payloadJson,
            ContentHash = ComputeMealContentHash(meal),
            IdempotencyKey = $"delete-meal-{meal.Id}-{Guid.NewGuid():N}",
            CreatedAtUtc = now.ToString(UtcFormat, CultureInfo.InvariantCulture),
            ExpiresAtUtc = expiresAt.ToString(UtcFormat, CultureInfo.InvariantCulture)
        };

        dbContext.PendingActions.Add(action);
        await dbContext.SaveChangesAsync(ct);
        return new PendingActionResult(201, ToDto(action));
    }

    public async Task<PendingActionResult> ProposeMockShareAsync(string recipient, string summary, CancellationToken ct = default)
    {
        var cleanedRecipient = recipient?.Trim() ?? string.Empty;
        var cleanedSummary = summary?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanedRecipient) || string.IsNullOrWhiteSpace(cleanedSummary))
        {
            return new PendingActionResult(400, null, "invalid_request", "Vastaanottaja ja tiivistelmä ovat pakollisia.");
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = now.Add(options.Expiry);
        var payloadJson = JsonSerializer.Serialize(new { recipient = cleanedRecipient, summary = cleanedSummary });
        var action = new PendingAction
        {
            Id = Guid.NewGuid().ToString("N"),
            ActionType = MockShareActionType,
            Status = "pending",
            TargetMealId = null,
            Title = $"Kuvitteellinen jakopyyntö: {cleanedRecipient}",
            Summary = cleanedSummary,
            Consequence = "Testisovitin kirjaa kuvitteellisen jakotapahtuman muistiin. Oikeita viestejä ei lähetetä.",
            PayloadJson = payloadJson,
            ContentHash = ComputePayloadHash(MockShareActionType, payloadJson),
            IdempotencyKey = $"mock-share-{Guid.NewGuid():N}",
            CreatedAtUtc = now.ToString(UtcFormat, CultureInfo.InvariantCulture),
            ExpiresAtUtc = expiresAt.ToString(UtcFormat, CultureInfo.InvariantCulture)
        };

        dbContext.PendingActions.Add(action);
        await dbContext.SaveChangesAsync(ct);
        return new PendingActionResult(201, ToDto(action));
    }

    public async Task<PendingActionResult> ApproveAsync(string id, string expectedContentHash, CancellationToken ct = default)
    {
        var cleanedHash = expectedContentHash?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanedHash))
        {
            return new PendingActionResult(400, null, "missing_hash", "expectedContentHash on pakollinen.");
        }

        var connectionString = dbContext.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Tietokannan yhteysmerkkijono puuttuu.");
        var nowText = timeProvider.GetUtcNow().UtcDateTime.ToString(UtcFormat, CultureInfo.InvariantCulture);

        PendingAction? claimedForExternal = null;

        await using (var conn = new SqliteConnection(connectionString))
        {
            await conn.OpenAsync(ct);
            await ExecuteNonQueryAsync(conn, null, "PRAGMA busy_timeout = 5000;", ct);

            await using var tx = await BeginImmediateAsync(conn, ct);
            var action = await ReadActionAsync(conn, tx, id, ct);
            if (action is null)
            {
                await tx.RollbackAsync(ct);
                return new PendingActionResult(404, null, "not_found", "Odottavaa toimintoa ei löytynyt.");
            }

            if (!string.Equals(action.Status, "pending", StringComparison.Ordinal))
            {
                await tx.RollbackAsync(ct);
                return new PendingActionResult(409, ToDto(action), "already_processed", $"Toiminto ei ole enää odottavassa tilassa ({action.Status}).");
            }

            var expiresAt = DateTime.ParseExact(action.ExpiresAtUtc, UtcFormat, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            var now = DateTime.ParseExact(nowText, UtcFormat, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            if (expiresAt <= now)
            {
                await UpdateStatusAsync(conn, tx, action.Id, "expired", nowText, "Hyväksyntäehdotus vanhentui.", ct);
                await tx.CommitAsync(ct);
                action.Status = "expired";
                action.ResolvedAtUtc = nowText;
                action.LastError = "Hyväksyntäehdotus vanhentui.";
                return new PendingActionResult(409, ToDto(action), "expired", "Hyväksyntäehdotus on vanhentunut.");
            }

            if (!string.Equals(cleanedHash, action.ContentHash, StringComparison.OrdinalIgnoreCase))
            {
                await tx.RollbackAsync(ct);
                return new PendingActionResult(409, ToDto(action), "content_changed", "Sisältötiiviste ei vastaa nähtyä ehdotusta.");
            }

            if (string.Equals(action.ActionType, DeleteMealActionType, StringComparison.Ordinal))
            {
                var currentMeal = action.TargetMealId.HasValue
                    ? await ReadMealAsync(conn, tx, action.TargetMealId.Value, ct)
                    : null;

                if (currentMeal is null || !string.Equals(ComputeMealContentHash(currentMeal), action.ContentHash, StringComparison.OrdinalIgnoreCase))
                {
                    await UpdateStatusAsync(conn, tx, action.Id, "content_changed", nowText, "Kohdeateria muuttui tai poistettiin ehdotuksen jälkeen.", ct);
                    await tx.CommitAsync(ct);
                    action.Status = "content_changed";
                    action.ResolvedAtUtc = nowText;
                    action.LastError = "Kohdeateria muuttui tai poistettiin ehdotuksen jälkeen.";
                    return new PendingActionResult(409, ToDto(action), "content_changed", "Kohdeateria on muuttunut ehdotuksen luonnin jälkeen.");
                }

                var claimed = await TryClaimAtomicAsync(conn, tx, action.Id, action.ContentHash, nowText, "completed", nowText, ct);
                if (claimed != 1)
                {
                    await tx.RollbackAsync(ct);
                    return new PendingActionResult(409, ToDto(action), "already_processed", "Toiminto käsiteltiin jo rinnakkaisessa pyynnössä.");
                }

                await using (var deleteCmd = conn.CreateCommand())
                {
                    deleteCmd.Transaction = tx;
                    deleteCmd.CommandText = "DELETE FROM SavedMeals WHERE Id = $mealId;";
                    deleteCmd.Parameters.AddWithValue("$mealId", currentMeal.Id);
                    await deleteCmd.ExecuteNonQueryAsync(ct);
                }

                await tx.CommitAsync(ct);
                action.Status = "completed";
                action.ResolvedAtUtc = nowText;
                return new PendingActionResult(200, ToDto(action));
            }

            if (string.Equals(action.ActionType, MockShareActionType, StringComparison.Ordinal))
            {
                var claimed = await TryClaimAtomicAsync(conn, tx, action.Id, action.ContentHash, nowText, "executing", null, ct);
                if (claimed != 1)
                {
                    await tx.RollbackAsync(ct);
                    return new PendingActionResult(409, ToDto(action), "already_processed", "Toiminto käsiteltiin jo rinnakkaisessa pyynnössä.");
                }

                await tx.CommitAsync(ct);
                action.Status = "executing";
                claimedForExternal = action;
            }
            else
            {
                await tx.RollbackAsync(ct);
                return new PendingActionResult(400, ToDto(action), "unsupported_action", "Tuntematon toimintotyyppi.");
            }
        }

        // Transaktio 1 päättyi: suoritetaan ulkoinen kutsu transaktion ulkopuolella idempotenssiavaimella
        await externalAdapter.ExecuteAsync(claimedForExternal.IdempotencyKey, claimedForExternal.PayloadJson, ct);

        testHook.BeforeExternalCompletionCommit(claimedForExternal.Id);

        // Transaktio 2: tilan kirjaus valmiiksi
        var completedAtText = timeProvider.GetUtcNow().UtcDateTime.ToString(UtcFormat, CultureInfo.InvariantCulture);
        await using (var conn = new SqliteConnection(connectionString))
        {
            await conn.OpenAsync(ct);
            await ExecuteNonQueryAsync(conn, null, "PRAGMA busy_timeout = 5000;", ct);
            await using var tx = await BeginImmediateAsync(conn, ct);
            await UpdateStatusAsync(conn, tx, claimedForExternal.Id, "completed", completedAtText, null, ct);
            await tx.CommitAsync(ct);
        }

        claimedForExternal.Status = "completed";
        claimedForExternal.ResolvedAtUtc = completedAtText;
        return new PendingActionResult(200, ToDto(claimedForExternal));
    }

    public async Task<PendingActionResult> RejectAsync(string id, CancellationToken ct = default)
    {
        var connectionString = dbContext.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Tietokannan yhteysmerkkijono puuttuu.");
        var nowText = timeProvider.GetUtcNow().UtcDateTime.ToString(UtcFormat, CultureInfo.InvariantCulture);

        await using var conn = new SqliteConnection(connectionString);
        await conn.OpenAsync(ct);
        await ExecuteNonQueryAsync(conn, null, "PRAGMA busy_timeout = 5000;", ct);
        await using var tx = await BeginImmediateAsync(conn, ct);

        var action = await ReadActionAsync(conn, tx, id, ct);
        if (action is null)
        {
            await tx.RollbackAsync(ct);
            return new PendingActionResult(404, null, "not_found", "Odottavaa toimintoa ei löytynyt.");
        }

        if (!string.Equals(action.Status, "pending", StringComparison.Ordinal))
        {
            await tx.RollbackAsync(ct);
            return new PendingActionResult(409, ToDto(action), "already_processed", $"Toimintoa ei voi hylätä tilassa '{action.Status}'.");
        }

        await UpdateStatusAsync(conn, tx, action.Id, "rejected", nowText, null, ct);
        await tx.CommitAsync(ct);
        action.Status = "rejected";
        action.ResolvedAtUtc = nowText;
        return new PendingActionResult(200, ToDto(action));
    }

    public async Task<PendingActionResult> ReconcileAsync(string id, CancellationToken ct = default)
    {
        var action = await dbContext.PendingActions
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == id, ct);

        if (action is null)
        {
            return new PendingActionResult(404, null, "not_found", "Odottavaa toimintoa ei löytynyt.");
        }

        if (!string.Equals(action.ActionType, MockShareActionType, StringComparison.Ordinal))
        {
            return new PendingActionResult(400, ToDto(action), "not_external", "Vain ulkoisia testitoimintoja voi sovittaa.");
        }

        if (!string.Equals(action.Status, "executing", StringComparison.Ordinal))
        {
            return new PendingActionResult(200, ToDto(action));
        }

        var externalStatus = await externalAdapter.GetExecutionStatusAsync(action.IdempotencyKey, ct);
        if (externalStatus != ExternalExecutionStatus.Completed)
        {
            return new PendingActionResult(409, ToDto(action), "uncertain_outcome", "Ulkoisen sovittimen tila ei ole vahvistetusti valmis; älä lähetä uudelleen sokkona.");
        }

        var connectionString = dbContext.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Tietokannan yhteysmerkkijono puuttuu.");
        var nowText = timeProvider.GetUtcNow().UtcDateTime.ToString(UtcFormat, CultureInfo.InvariantCulture);

        await using var conn = new SqliteConnection(connectionString);
        await conn.OpenAsync(ct);
        await ExecuteNonQueryAsync(conn, null, "PRAGMA busy_timeout = 5000;", ct);
        await using var tx = await BeginImmediateAsync(conn, ct);
        await UpdateStatusAsync(conn, tx, action.Id, "completed", nowText, null, ct);
        await tx.CommitAsync(ct);

        action.Status = "completed";
        action.ResolvedAtUtc = nowText;
        return new PendingActionResult(200, ToDto(action));
    }

    public static string ComputeMealContentHash(SavedMeal meal)
    {
        var utcUpdated = DateTime.SpecifyKind(meal.UpdatedAt, DateTimeKind.Utc);
        var raw = $"{meal.Id}|{meal.Title}|{meal.IngredientsJson}|{meal.Servings}|{meal.Notes}|{utcUpdated.Ticks}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    public static string ComputePayloadHash(string actionType, string payloadJson)
    {
        var raw = $"{actionType}|{payloadJson}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    private static async Task<SqliteTransaction> BeginImmediateAsync(SqliteConnection conn, CancellationToken ct)
    {
        var tx = (SqliteTransaction)await conn.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        return tx;
    }

    private static async Task ExecuteNonQueryAsync(SqliteConnection conn, SqliteTransaction? tx, string sql, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<int> TryClaimAtomicAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string id,
        string expectedHash,
        string nowText,
        string newStatus,
        string? resolvedAtUtc,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE PendingActions
            SET Status = $newStatus,
                ResolvedAtUtc = $resolvedAtUtc
            WHERE Id = $id
              AND Status = 'pending'
              AND ContentHash = $expectedHash
              AND ExpiresAtUtc > $nowText;
            """;
        cmd.Parameters.AddWithValue("$newStatus", newStatus);
        cmd.Parameters.AddWithValue("$resolvedAtUtc", (object?)resolvedAtUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$expectedHash", expectedHash);
        cmd.Parameters.AddWithValue("$nowText", nowText);
        return await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task UpdateStatusAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string id,
        string status,
        string? resolvedAtUtc,
        string? lastError,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE PendingActions
            SET Status = $status,
                ResolvedAtUtc = $resolvedAtUtc,
                LastError = $lastError
            WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$status", status);
        cmd.Parameters.AddWithValue("$resolvedAtUtc", (object?)resolvedAtUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$lastError", (object?)lastError ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<PendingAction?> ReadActionAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string id,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT Id, ActionType, Status, TargetMealId, Title, Summary, Consequence,
                   PayloadJson, ContentHash, IdempotencyKey, CreatedAtUtc, ExpiresAtUtc,
                   ResolvedAtUtc, LastError
            FROM PendingActions
            WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return null;
        }

        return new PendingAction
        {
            Id = reader.GetString(0),
            ActionType = reader.GetString(1),
            Status = reader.GetString(2),
            TargetMealId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
            Title = reader.GetString(4),
            Summary = reader.GetString(5),
            Consequence = reader.GetString(6),
            PayloadJson = reader.GetString(7),
            ContentHash = reader.GetString(8),
            IdempotencyKey = reader.GetString(9),
            CreatedAtUtc = reader.GetString(10),
            ExpiresAtUtc = reader.GetString(11),
            ResolvedAtUtc = reader.IsDBNull(12) ? null : reader.GetString(12),
            LastError = reader.IsDBNull(13) ? null : reader.GetString(13)
        };
    }

    private static async Task<SavedMeal?> ReadMealAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        int mealId,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT Id, SourceRecipeId, Title, IngredientsJson, Servings, Notes, CreatedAt, UpdatedAt
            FROM SavedMeals
            WHERE Id = $mealId;
            """;
        cmd.Parameters.AddWithValue("$mealId", mealId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return null;
        }

        return new SavedMeal
        {
            Id = reader.GetInt32(0),
            SourceRecipeId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
            Title = reader.GetString(2),
            IngredientsJson = reader.GetString(3),
            Servings = reader.GetInt32(4),
            Notes = reader.GetString(5),
            CreatedAt = reader.GetDateTime(6),
            UpdatedAt = reader.GetDateTime(7)
        };
    }

    private static PendingActionDto ToDto(PendingAction action) =>
        new(
            action.Id,
            action.ActionType,
            action.Status,
            action.TargetMealId,
            action.Title,
            action.Summary,
            action.Consequence,
            action.ContentHash,
            action.IdempotencyKey,
            action.CreatedAtUtc,
            action.ExpiresAtUtc,
            action.ResolvedAtUtc,
            action.LastError);
}
