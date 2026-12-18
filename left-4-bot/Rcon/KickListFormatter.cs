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
    /// <returns>HTML text for Telegram.</returns>
    public static string FormatRoster(IReadOnlyList<KickSelectionEntry> players)
    {
        ArgumentNullException.ThrowIfNull(players);

        var builder = new StringBuilder();
        builder.AppendLine("Игроки на сервере, которых можно кикнуть:");
        builder.AppendLine();

        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            builder.Append((i + 1).ToString(CultureInfo.InvariantCulture));
            builder.Append(". ");
            builder.Append(
                ModerationListFormatter.FormatClickableName(
                    TruncateName(player.DisplayName),
                    player.ClassicSteamId));
            builder.AppendLine();
        }

        builder.Append("Список актуален 1 минуту.");

        return builder.ToString();
    }

    /// <summary>
    /// Builds the successful kick confirmation with a clickable Steam profile name.
    /// </summary>
    /// <param name="displayName">In-game name shown as the link text.</param>
    /// <param name="classicSteamId">Classic Steam ID used to build the profile URL.</param>
    /// <param name="rconDetail">Optional RCON response text appended before the refresh tip.</param>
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
            + "\n\nМожно выбрать другого игрока из этого же списка: /kick N.";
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
