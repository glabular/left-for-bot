namespace left_4_bot.Persistence;

/// <summary>
/// One caller's share of invocations for a single bot command in an all-time ranking.
/// </summary>
/// <param name="TelegramUserId">Telegram user id of the caller.</param>
/// <param name="DisplayName">Display label shown in the report for this caller.</param>
/// <param name="CallCount">Number of times this caller invoked the command.</param>
public readonly record struct BotCommandUsageCallerStat(
    long TelegramUserId,
    string DisplayName,
    int CallCount);
