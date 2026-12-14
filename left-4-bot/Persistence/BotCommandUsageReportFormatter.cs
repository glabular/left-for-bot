using System.Text;

namespace left_4_bot.Persistence;

/// <summary>
/// Formats an all-time bot command-usage ranking as plain Telegram text.
/// </summary>
public static class BotCommandUsageReportFormatter
{
    private const string EmptyText = "Пока нет данных об использовании команд.";

    /// <summary>
    /// Builds the user-visible report body for <paramref name="ranking"/>.
    /// </summary>
    /// <param name="ranking">All-time ranking to render.</param>
    /// <returns>Plain text suitable for a Telegram group reply.</returns>
    public static string Format(BotCommandUsageAllTimeRanking ranking)
    {
        if (ranking.IsEmpty)
        {
            return EmptyText;
        }

        var builder = new StringBuilder();
        builder.AppendLine("Топ вызовов команд за всё время");

        foreach (var command in ranking.Commands)
        {
            builder.AppendLine();
            builder.Append('/');
            builder.Append(command.Command);
            builder.Append(" — ");
            builder.Append(command.TotalCalls);

            foreach (var caller in command.TopCallers)
            {
                builder.AppendLine();
                builder.Append("• ");
                builder.Append(caller.DisplayName);
                builder.Append(" — ");
                builder.Append(caller.CallCount);
            }

            builder.AppendLine();
        }

        return builder.ToString().TrimEnd();
    }
}
