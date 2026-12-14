namespace left_4_bot.Persistence;

/// <summary>
/// All-time usage totals for one bot command, including the top callers.
/// </summary>
/// <param name="Command">Command name without a leading slash.</param>
/// <param name="TotalCalls">Total invocations of the command, including callers outside the top list.</param>
/// <param name="TopCallers">Highest-volume callers for the command, capped by the ranking rules.</param>
public sealed class BotCommandUsageCommandStat
{
    public BotCommandUsageCommandStat(
        string command,
        int totalCalls,
        IReadOnlyList<BotCommandUsageCallerStat> topCallers)
    {
        Command = command;
        TotalCalls = totalCalls;
        TopCallers = topCallers;
    }

    /// <summary>
    /// Command name without a leading slash.
    /// </summary>
    public string Command { get; }

    /// <summary>
    /// Total invocations of the command, including callers outside <see cref="TopCallers"/>.
    /// </summary>
    public int TotalCalls { get; }

    /// <summary>
    /// Highest-volume callers for the command.
    /// </summary>
    public IReadOnlyList<BotCommandUsageCallerStat> TopCallers { get; }
}
