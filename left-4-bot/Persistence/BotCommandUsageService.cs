using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace left_4_bot.Persistence;

/// <summary>
/// Appends handled group-command invocations to <see cref="BotCommandUsage"/>.
/// </summary>
public sealed class BotCommandUsageService
{
    private readonly IDbContextFactory<BotDbContext> _dbFactory;
    private readonly ILogger<BotCommandUsageService> _logger;

    public BotCommandUsageService(
        IDbContextFactory<BotDbContext> dbFactory,
        ILogger<BotCommandUsageService> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    /// <summary>
    /// Inserts one usage row. Database failures are logged and do not propagate.
    /// </summary>
    /// <param name="telegramUserId">Telegram user id of the caller.</param>
    /// <param name="displayName">Caller display name snapshot at call time.</param>
    /// <param name="command">Command name without a leading slash.</param>
    /// <param name="cancellationToken">Token used to cancel the database write.</param>
    public async Task RecordAsync(
        long telegramUserId,
        string displayName,
        string command,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

            db.BotCommandUsages.Add(new BotCommandUsage
            {
                TelegramUserId = telegramUserId,
                DisplayName = TruncateDisplayName(displayName),
                Command = command.ToLowerInvariant(),
                CalledAt = DateTimeOffset.UtcNow,
            });

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "Failed to record command usage for user {TelegramUserId} command {Command}.",
                telegramUserId,
                command);
        }
    }

    /// <summary>
    /// Loads all usage rows and builds the all-time top-command ranking for <c>/botstats</c>.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the database read.</param>
    /// <returns>Ranking with at most five commands; empty when no countable usages exist.</returns>
    public async Task<BotCommandUsageAllTimeRanking> GetAllTimeRankingAsync(
        CancellationToken cancellationToken)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var usages = await db.BotCommandUsages
            .AsNoTracking()
            .Where(usage => usage.Command != BotCommandUsageRankingBuilder.ExcludedCommand)
            .ToListAsync(cancellationToken);

        return BotCommandUsageRankingBuilder.Build(usages);
    }

    /// <summary>
    /// Normalizes a caller display name for storage in <see cref="BotCommandUsage.DisplayName"/>.
    /// </summary>
    /// <param name="displayName">
    /// Raw display name from a live Telegram user or a Desktop export <c>from</c> field.
    /// May be <see langword="null"/> or whitespace.
    /// </param>
    /// <returns>
    /// An empty string when <paramref name="displayName"/> is null or whitespace;
    /// otherwise the trimmed value, truncated to 128 characters to match the column max length.
    /// </returns>
    internal static string TruncateDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return string.Empty;
        }

        var trimmed = displayName.Trim();

        return trimmed.Length <= 128 ? trimmed : trimmed[..128];
    }
}
