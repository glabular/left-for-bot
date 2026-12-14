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
    public async Task RecordAsync(
        long telegramUserId,
        string command,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

            db.BotCommandUsages.Add(new BotCommandUsage
            {
                TelegramUserId = telegramUserId,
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
}
