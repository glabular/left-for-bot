namespace left_4_bot.Persistence;

/// <summary>
/// Builds an all-time command-usage ranking from stored usage rows.
/// </summary>
public static class BotCommandUsageRankingBuilder
{
    public const int TopCommandCount = 5;

    public const int TopCallerCount = 3;

    /// <summary>
    /// Command name excluded from rankings so report views do not inflate their own totals.
    /// </summary>
    public const string ExcludedCommand = "botstats";

    /// <summary>
    /// Aggregates usage rows into a top-command ranking with top callers per command.
    /// </summary>
    /// <param name="usages">Stored usage rows; rows for <see cref="ExcludedCommand"/> are ignored.</param>
    /// <returns>Ranking with at most <see cref="TopCommandCount"/> commands.</returns>
    public static BotCommandUsageAllTimeRanking Build(IEnumerable<BotCommandUsage> usages)
    {
        var byCommand = usages
            .Where(usage => !string.Equals(usage.Command, ExcludedCommand, StringComparison.Ordinal))
            .GroupBy(usage => usage.Command, StringComparer.Ordinal)
            .Select(group => new
            {
                Command = group.Key,
                TotalCalls = group.Count(),
                TopCallers = BuildTopCallers(group),
            })
            .OrderByDescending(item => item.TotalCalls)
            .ThenBy(item => item.Command, StringComparer.Ordinal)
            .Take(TopCommandCount)
            .Select(item => new BotCommandUsageCommandStat(
                item.Command,
                item.TotalCalls,
                item.TopCallers))
            .ToList();

        return new BotCommandUsageAllTimeRanking(byCommand);
    }

    /// <summary>
    /// Resolves the display label for a caller in a ranking report.
    /// </summary>
    /// <param name="telegramUserId">Telegram user id of the caller.</param>
    /// <param name="displayName">Stored display-name snapshot; may be empty.</param>
    /// <returns>
    /// <paramref name="displayName"/> when it is not blank; otherwise a fallback that includes the user id.
    /// </returns>
    public static string ResolveDisplayLabel(long telegramUserId, string? displayName)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName.Trim();
        }

        return $"Пользователь #{telegramUserId}";
    }

    private static IReadOnlyList<BotCommandUsageCallerStat> BuildTopCallers(
        IEnumerable<BotCommandUsage> commandUsages)
    {
        return commandUsages
            .GroupBy(usage => usage.TelegramUserId)
            .Select(group =>
            {
                var latest = group.OrderByDescending(usage => usage.CalledAt).First();
                return new BotCommandUsageCallerStat(
                    group.Key,
                    ResolveDisplayLabel(group.Key, latest.DisplayName),
                    group.Count());
            })
            .OrderByDescending(caller => caller.CallCount)
            .ThenBy(caller => caller.TelegramUserId)
            .Take(TopCallerCount)
            .ToList();
    }
}
