using System.Globalization;
using System.Text;
using left_4_bot.Persistence;
using left_4_bot.ServerLogs;

namespace left_4_bot.Rcon;

/// <summary>
/// Formats ban detail cards for Telegram.
/// </summary>
public static class BanInfoCardFormatter
{
    private const int TelegramMessageLimit = 4096;
    private const string TruncationSuffix = "\n\n… (обрезано)";
    private const int MoscowUtcOffsetHours = 3;

    /// <summary>
    /// Builds the HTML body for a ban info message (player link, duration, ban time, operator, and reason).
    /// </summary>
    /// <param name="displayName">Persona name shown as the clickable Steam profile link.</param>
    /// <param name="classicSteamId">Classic Steam ID used only to build the profile link.</param>
    /// <param name="durationLabel">Server duration label when present.</param>
    /// <param name="metadata">Bot-side ban metadata when a row exists; otherwise <see langword="null"/>.</param>
    /// <param name="bannedByHtml">
    /// Preformatted HTML for the operator who banned the player (for example <c>@name</c> or a
    /// <c>tg://user</c> link). When <see langword="null"/>, the «Кто забанил» line is omitted.
    /// </param>
    public static string FormatHeaderHtml(
        string displayName,
        string classicSteamId,
        string? durationLabel,
        BanMetadata? metadata,
        string? bannedByHtml = null)
    {
        var builder = new StringBuilder();
        builder.Append("Игрок: ");
        builder.AppendLine(ModerationListFormatter.FormatClickableName(displayName, classicSteamId));

        var duration = FormatDurationForDisplay(durationLabel);
        if (duration is not null)
        {
            builder.Append("Срок: ");
            builder.AppendLine(StatReportFormatting.EscapeHtml(duration));
        }

        if (metadata is not null)
        {
            builder.Append("Забанен: ");
            var bannedAtMoscow = metadata.BannedAt.UtcDateTime.AddHours(MoscowUtcOffsetHours);
            builder.Append(bannedAtMoscow.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture));
            builder.AppendLine(" МСК");
        }

        if (!string.IsNullOrWhiteSpace(bannedByHtml))
        {
            builder.Append("Кто забанил: ");
            builder.AppendLine(bannedByHtml);
        }

        builder.Append("Причина: ");
        builder.Append(StatReportFormatting.EscapeHtml(FormatReasonBody(metadata)));

        return TruncateForTelegram(builder.ToString().TrimEnd());
    }

    /// <summary>
    /// Builds HTML for the «Кто забанил» value from a Telegram user id, optional username, and optional display name.
    /// </summary>
    /// <param name="telegramUserId">Telegram user id of the operator; non-positive values yield <see langword="null"/>.</param>
    /// <param name="telegramUsername">Stored <c>@</c>username without the leading at-sign when known.</param>
    /// <param name="bannedByDisplayName">
    /// Snapshot of the operator display name at ban time when no username is available.
    /// </param>
    /// <returns>
    /// <c>@username</c> when known; otherwise a clickable <c>tg://user</c> link labelled with the
    /// display name or numeric id; or <see langword="null"/> when the operator id is missing.
    /// </returns>
    public static string? FormatBannedByHtml(
        long telegramUserId,
        string? telegramUsername,
        string? bannedByDisplayName = null)
    {
        if (telegramUserId <= 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(telegramUsername))
        {
            var normalized = telegramUsername.Trim().TrimStart('@');
            return "@" + StatReportFormatting.EscapeHtml(normalized);
        }

        var idText = telegramUserId.ToString(CultureInfo.InvariantCulture);
        var label = !string.IsNullOrWhiteSpace(bannedByDisplayName)
            ? StatReportFormatting.EscapeHtml(bannedByDisplayName.Trim())
            : idText;

        return $"<a href=\"tg://user?id={idText}\">{label}</a>";
    }

    /// <summary>
    /// Returns the plain-text reason body, or a placeholder when no reason is stored.
    /// </summary>
    public static string FormatReasonBody(BanMetadata? metadata)
    {
        if (metadata?.Reason is { Length: > 0 } reason)
        {
            return reason;
        }

        return "не указана";
    }

    /// <summary>
    /// Maps a server duration label to the card/list display form.
    /// </summary>
    public static string? FormatDurationForDisplay(string? durationLabel)
    {
        if (string.IsNullOrWhiteSpace(durationLabel))
        {
            return null;
        }

        if (durationLabel.Equals("навсегда", StringComparison.OrdinalIgnoreCase)
            || durationLabel.Equals("permanent", StringComparison.OrdinalIgnoreCase))
        {
            return "∞";
        }

        return durationLabel.Trim();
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
