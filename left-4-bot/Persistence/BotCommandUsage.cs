namespace left_4_bot.Persistence;

/// <summary>
/// One handled group-command invocation by a Telegram user.
/// </summary>
public sealed class BotCommandUsage
{
    public long Id { get; set; }

    public long TelegramUserId { get; set; }

    /// <summary>
    /// Display name snapshot at the time of the call (Telegram first/last name or export <c>from</c>).
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Command name without a leading slash, stored in lower case.
    /// </summary>
    public string Command { get; set; } = string.Empty;

    /// <summary>
    /// UTC instant when the command was handled.
    /// </summary>
    public DateTimeOffset CalledAt { get; set; }
}
