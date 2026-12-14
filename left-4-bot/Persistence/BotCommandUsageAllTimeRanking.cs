namespace left_4_bot.Persistence;

/// <summary>
/// All-time ranking of the most invoked bot commands and their top callers.
/// </summary>
public sealed class BotCommandUsageAllTimeRanking
{
    public BotCommandUsageAllTimeRanking(IReadOnlyList<BotCommandUsageCommandStat> commands)
    {
        Commands = commands;
    }

    /// <summary>
    /// Ranked commands, highest total first.
    /// </summary>
    public IReadOnlyList<BotCommandUsageCommandStat> Commands { get; }

    /// <summary>
    /// Whether the ranking contains any command rows.
    /// </summary>
    public bool IsEmpty => Commands.Count == 0;
}
