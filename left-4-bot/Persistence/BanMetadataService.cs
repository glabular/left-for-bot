using left_4_bot.Whois;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace left_4_bot.Persistence;

/// <summary>
/// Stores and clears bot-side ban notes keyed by canonical Steam ID.
/// </summary>
public sealed class BanMetadataService
{
    private readonly IDbContextFactory<BotDbContext> _dbFactory;
    private readonly ILogger<BanMetadataService> _logger;

    public BanMetadataService(
        IDbContextFactory<BotDbContext> dbFactory,
        ILogger<BanMetadataService> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    /// <summary>
    /// Inserts or replaces metadata for a confirmed ban.
    /// </summary>
    /// <param name="classicSteamId">Classic Steam ID of the banned account.</param>
    /// <param name="reason">Optional full reason text; whitespace-only becomes <see langword="null"/>.</param>
    /// <param name="bannedByTelegramUserId">Telegram user id of the operator.</param>
    /// <param name="bannedByDisplayName">
    /// Optional snapshot of the operator Telegram display name; whitespace-only becomes
    /// <see langword="null"/> and values longer than 128 characters are truncated.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the database write.</param>
    /// <returns><see langword="true"/> when the row was saved; otherwise <see langword="false"/>.</returns>
    public async Task<bool> UpsertAsync(
        string classicSteamId,
        string? reason,
        long bannedByTelegramUserId,
        string? bannedByDisplayName,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeSteamId(classicSteamId, out var canonical))
        {
            _logger.LogWarning(
                "Ban metadata upsert skipped: invalid Steam ID {SteamId}.",
                classicSteamId);
            return false;
        }

        var normalizedReason = NormalizeReason(reason);
        var normalizedDisplayName = NormalizeDisplayName(bannedByDisplayName);

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

            var existing = await db.BanMetadata
                .FirstOrDefaultAsync(
                    row => row.ClassicSteamId == canonical,
                    cancellationToken);

            if (existing is null)
            {
                db.BanMetadata.Add(new BanMetadata
                {
                    ClassicSteamId = canonical,
                    Reason = normalizedReason,
                    BannedByTelegramUserId = bannedByTelegramUserId,
                    BannedByDisplayName = normalizedDisplayName,
                    BannedAt = DateTimeOffset.UtcNow,
                });
            }
            else
            {
                existing.Reason = normalizedReason;
                existing.BannedByTelegramUserId = bannedByTelegramUserId;
                existing.BannedByDisplayName = normalizedDisplayName;
                existing.BannedAt = DateTimeOffset.UtcNow;
            }

            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "Failed to upsert ban metadata for {SteamId}.",
                canonical);
            return false;
        }
    }

    /// <summary>
    /// Deletes metadata after a confirmed unban.
    /// </summary>
    /// <param name="classicSteamId">Classic Steam ID of the unbanned account.</param>
    /// <param name="cancellationToken">Token used to cancel the database write.</param>
    /// <returns>
    /// <see langword="true"/> when no row remains (deleted or already absent);
    /// <see langword="false"/> when the database operation failed.
    /// </returns>
    public async Task<bool> DeleteAsync(
        string classicSteamId,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeSteamId(classicSteamId, out var canonical))
        {
            _logger.LogWarning(
                "Ban metadata delete skipped: invalid Steam ID {SteamId}.",
                classicSteamId);
            return false;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

            var existing = await db.BanMetadata
                .FirstOrDefaultAsync(
                    row => row.ClassicSteamId == canonical,
                    cancellationToken);

            if (existing is null)
            {
                return true;
            }

            db.BanMetadata.Remove(existing);
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "Failed to delete ban metadata for {SteamId}.",
                canonical);
            return false;
        }
    }

    /// <summary>
    /// Loads metadata for the given Steam IDs in one query.
    /// </summary>
    /// <param name="classicSteamIds">Classic Steam IDs to look up.</param>
    /// <param name="cancellationToken">Token used to cancel the database read.</param>
    /// <returns>Map of canonical Steam ID to metadata row; missing IDs are omitted.</returns>
    public async Task<IReadOnlyDictionary<string, BanMetadata>> GetBySteamIdsAsync(
        IReadOnlyCollection<string> classicSteamIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(classicSteamIds);

        var canonicalIds = classicSteamIds
            .Select(id => TryNormalizeSteamId(id, out var canonical) ? canonical : null)
            .Where(id => id is not null)
            .Cast<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (canonicalIds.Count == 0)
        {
            return new Dictionary<string, BanMetadata>(StringComparer.Ordinal);
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var rows = await db.BanMetadata
            .AsNoTracking()
            .Where(row => canonicalIds.Contains(row.ClassicSteamId))
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(row => row.ClassicSteamId, StringComparer.Ordinal);
    }

    private static bool TryNormalizeSteamId(string classicSteamId, out string canonical)
    {
        canonical = string.Empty;

        if (string.IsNullOrWhiteSpace(classicSteamId))
        {
            return false;
        }

        return SteamIdConverter.TryToCanonicalClassic(classicSteamId.Trim(), out canonical);
    }

    private static string? NormalizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return null;
        }

        return reason.Trim();
    }

    private static string? NormalizeDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return null;
        }

        var trimmed = displayName.Trim();
        return trimmed.Length <= 128 ? trimmed : trimmed[..128];
    }
}
