using System.Globalization;
using System.Text;
using left_4_bot.ServerLogs;
using left_4_bot.Whois;

namespace left_4_bot.Rcon;

/// <summary>
/// Formats numbered moderation lists for Telegram HTML.
/// </summary>
public static class ModerationListFormatter
{
    private const int TelegramMessageLimit = 4096;
    private const string TruncationSuffix = "\n\n… (обрезано)";

    private const string UnbanListHeader = "<b>Забаненные на сервере</b>";
    private const string UnbanListContinuationHeader = "<b>Забаненные на сервере</b> (продолжение)";
    private const string UnbanListFooter =
        "Подробная карточка: <code>/unban info N</code>\n"
        + "Снять бан: <code>/unban N</code> или <code>/unban &lt;Steam&gt;</code>\n"
        + "После разбана список нужно запросить снова.";

    /// <summary>
    /// Builds an HTML list of recent players for <c>/ban</c>.
    /// </summary>
    public static string FormatBanCandidates(IReadOnlyList<RecentPlayerEntry> players)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<b>Игроки за последние 24 часа</b>");
        builder.AppendLine();

        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            builder.Append((i + 1).ToString(CultureInfo.InvariantCulture));
            builder.Append(". ");
            builder.Append(FormatClickableName(player.Name, player.ClassicSteamId));
            builder.AppendLine();
        }

        builder.AppendLine();
        builder.Append(
            "Отправьте <code>/ban N</code> или <code>/ban &lt;Steam&gt;</code>, чтобы навсегда забанить. "
            + "Причину можно добавить после цели: <code>/ban 5 токсик</code>.");

        return TruncateForTelegram(builder.ToString().TrimEnd());
    }

    /// <summary>
    /// Builds one or more HTML pages of banned players for <c>/unban</c>.
    /// Each page contains only complete rows and only those rows are selectable.
    /// </summary>
    /// <param name="entries">Banned players in display order.</param>
    /// <returns>Telegram message pages with 1-based numbers preserved across pages.</returns>
    public static IReadOnlyList<UnbanListPage> FormatUnbanEntryPages(
        IReadOnlyList<UnbanSelectionEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        if (entries.Count == 0)
        {
            return [];
        }

        var pages = new List<UnbanListPage>();
        var pageEntries = new Dictionary<int, UnbanSelectionEntry>();
        var isFirstPage = true;
        StringBuilder? body = null;

        for (var i = 0; i < entries.Count; i++)
        {
            var number = i + 1;
            var entry = entries[i];
            var row = FormatUnbanRow(number, entry);

            body ??= StartUnbanPageBody(isFirstPage);

            if (MeasureUnbanPage(body, row) <= TelegramMessageLimit)
            {
                body.AppendLine(row);
                pageEntries[number] = entry;
                continue;
            }

            if (pageEntries.Count == 0)
            {
                // A single row plus header/footer exceeds the limit; skip that row rather than
                // registering a number the operator cannot see in full.
                body = null;
                continue;
            }

            pages.Add(FinishUnbanPage(body, pageEntries));
            isFirstPage = false;
            pageEntries = new Dictionary<int, UnbanSelectionEntry>();
            body = StartUnbanPageBody(isFirstPage);

            if (MeasureUnbanPage(body, row) > TelegramMessageLimit)
            {
                body = null;
                continue;
            }

            body.AppendLine(row);
            pageEntries[number] = entry;
        }

        if (body is not null && pageEntries.Count > 0)
        {
            pages.Add(FinishUnbanPage(body, pageEntries));
        }

        return pages;
    }

    /// <summary>
    /// Formats a player name as an HTML Steam profile link when Steam64 is available.
    /// </summary>
    public static string FormatClickableName(string name, string classicSteamId)
    {
        var escapedName = StatReportFormatting.EscapeHtml(name);

        if (SteamIdConverter.TryToSteam64(classicSteamId, out var steam64))
        {
            return
                $"<a href=\"https://steamcommunity.com/profiles/{steam64.ToString(CultureInfo.InvariantCulture)}\">{escapedName}</a>";
        }

        return escapedName;
    }

    /// <summary>
    /// Builds the «Баню …» progress line (HTML, clickable name only).
    /// </summary>
    public static string FormatBanProgress(string name, string classicSteamId) =>
        $"Баню {FormatClickableName(name, classicSteamId)}";

    /// <summary>
    /// Builds the successful ban confirmation (HTML, clickable name only).
    /// </summary>
    public static string FormatBanSuccess(string name, string classicSteamId, string? rconDetail = null)
    {
        var text = $"Игрок {FormatClickableName(name, classicSteamId)} забанен навсегда.";

        if (!string.IsNullOrWhiteSpace(rconDetail))
        {
            text += "\n" + StatReportFormatting.EscapeHtml(rconDetail);
        }

        return text;
    }

    /// <summary>
    /// Builds the «Снимаю бан с …» progress line (HTML, clickable name).
    /// </summary>
    public static string FormatUnbanProgress(string name, string classicSteamId) =>
        $"Снимаю бан с {FormatClickableName(name, classicSteamId)}";

    /// <summary>
    /// Builds the successful unban confirmation (HTML, clickable name).
    /// </summary>
    public static string FormatUnbanSuccess(string name, string classicSteamId) =>
        $"Бан снят с {FormatClickableName(name, classicSteamId)}";

    private static StringBuilder StartUnbanPageBody(bool isFirstPage)
    {
        var builder = new StringBuilder();
        builder.AppendLine(isFirstPage ? UnbanListHeader : UnbanListContinuationHeader);
        builder.AppendLine();
        return builder;
    }

    private static UnbanListPage FinishUnbanPage(
        StringBuilder body,
        IReadOnlyDictionary<int, UnbanSelectionEntry> pageEntries)
    {
        body.AppendLine();
        body.Append(UnbanListFooter);
        return new UnbanListPage(body.ToString().TrimEnd(), pageEntries);
    }

    private static int MeasureUnbanPage(StringBuilder body, string nextRow) =>
        body.Length + nextRow.Length + 1 + 1 + UnbanListFooter.Length;

    private static string FormatUnbanRow(int number, UnbanSelectionEntry entry)
    {
        var builder = new StringBuilder();
        builder.Append(number.ToString(CultureInfo.InvariantCulture));
        builder.Append(". ");
        builder.Append(FormatClickableName(entry.DisplayName, entry.ClassicSteamId));

        var duration = BanInfoCardFormatter.FormatDurationForDisplay(entry.DurationLabel);
        if (duration is not null)
        {
            builder.Append(" [");
            builder.Append(StatReportFormatting.EscapeHtml(duration));
            builder.Append(']');
        }

        var preview = BanReasonPreview.Truncate(entry.Reason);
        if (preview is not null)
        {
            builder.Append(" — ");
            builder.Append(StatReportFormatting.EscapeHtml(preview));
        }

        return builder.ToString();
    }

    private static string TruncateForTelegram(string text)
    {
        if (text.Length <= TelegramMessageLimit)
        {
            return text;
        }

        var maxLength = TelegramMessageLimit - TruncationSuffix.Length;
        return text[..maxLength] + TruncationSuffix;
    }
}
