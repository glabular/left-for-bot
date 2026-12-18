using System.Globalization;
using System.Text;
using left_4_bot.ServerLogs;

namespace left_4_bot.Rcon;

/// <summary>
/// Formats Telegram HTML for <c>/kick</c> roster and success messages.
/// </summary>
public static class KickListFormatter
{
    private const int MaxDisplayNameLength = 64;

    /// <summary>
    /// Builds the kick roster message with 1-based numbers and clickable Steam profile names.
    /// </summary>
    /// <param name="players">Kick candidates in display order.</param>
    /// <param name="kickedOneBasedNumbers">Optional set of numbers to render with strikethrough.</param>
    /// <returns>HTML text for Telegram.</returns>
    public static string FormatRoster(
        IReadOnlyList<KickSelectionEntry> players,
        IReadOnlySet<int>? kickedOneBasedNumbers = null)
    {
        ArgumentNullException.ThrowIfNull(players);

        kickedOneBasedNumbers ??= new HashSet<int>();
        var builder = new StringBuilder();
        builder.AppendLine("Игроки на сервере, которых можно кикнуть:");
        builder.AppendLine();

        for (var i = 0; i < players.Count; i++)
        {
            var number = i + 1;
            var player = players[i];
            var line =
                number.ToString(CultureInfo.InvariantCulture)
                + ". "
                + ModerationListFormatter.FormatClickableName(
                    TruncateName(player.DisplayName),
                    player.ClassicSteamId);

            if (kickedOneBasedNumbers.Contains(number))
            {
                builder.Append("<s>");
                builder.Append(line);
                builder.Append("</s>");
            }
            else
            {
                builder.Append(line);
            }

            builder.AppendLine();
        }

        builder.AppendLine("Нажмите кнопку с номером игрока.");
        builder.Append("Список актуален 1 минуту.");

        return builder.ToString();
    }

    /// <summary>
    /// Builds the kick roster message from a stored list view, including strikethrough for kicked rows.
    /// </summary>
    /// <param name="view">Current roster snapshot.</param>
    /// <returns>HTML text for Telegram.</returns>
    public static string FormatRoster(KickListView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        var players = view.Rows.Select(row => row.Entry).ToList();
        var kicked = view.Rows
            .Where(row => row.IsKicked)
            .Select(row => row.Number)
            .ToHashSet();

        return FormatRoster(players, kicked);
    }

    /// <summary>
    /// Builds the successful kick confirmation with a clickable Steam profile name.
    /// </summary>
    /// <param name="displayName">In-game name shown as the link text.</param>
    /// <param name="classicSteamId">Classic Steam ID used to build the profile URL.</param>
    /// <param name="rconDetail">Optional RCON response text appended before the tip.</param>
    /// <returns>HTML text for Telegram.</returns>
    public static string FormatSuccess(
        string displayName,
        string classicSteamId,
        string? rconDetail = null)
    {
        var clickable = ModerationListFormatter.FormatClickableName(
            TruncateName(displayName),
            classicSteamId);

        var text = "Кикнут: " + clickable;

        if (!string.IsNullOrWhiteSpace(rconDetail))
        {
            text += "\n" + StatReportFormatting.EscapeHtml(rconDetail.Trim());
        }

        return text
            + "\nБан: 1 минута"
            + "\n\nМожно выбрать другого игрока из этого же списка.";
    }

    /// <summary>
    /// Builds the notice that the selected player was already kicked from this list.
    /// </summary>
    /// <param name="displayName">In-game name shown as the link text.</param>
    /// <param name="classicSteamId">Classic Steam ID used to build the profile URL.</param>
    /// <returns>HTML text for Telegram.</returns>
    public static string FormatAlreadyKicked(string displayName, string classicSteamId)
    {
        var clickable = ModerationListFormatter.FormatClickableName(
            TruncateName(displayName),
            classicSteamId);

        return "Игрок " + clickable + " уже кикнут.";
    }

    /// <summary>
    /// Builds the “list expired” notice before an automatic refresh.
    /// </summary>
    public static string FormatListExpiredRefresh() =>
        "Список устарел.\nЗапрашиваю новый.";

    /// <summary>
    /// Builds the notice used when a callback list is no longer in memory.
    /// </summary>
    public static string FormatListUnavailable() =>
        "Список больше недоступен. Отправьте /kick, чтобы получить новый.";

    private static string TruncateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "?";
        }

        var trimmed = name.Trim();

        if (trimmed.Length <= MaxDisplayNameLength)
        {
            return trimmed;
        }

        return trimmed[..MaxDisplayNameLength];
    }
}
