using System.Globalization;
using System.Text.RegularExpressions;

namespace left_4_bot.Rcon;

/// <summary>
/// Builds short ban-reason previews for Telegram list rows.
/// </summary>
public static partial class BanReasonPreview
{
    /// <summary>
    /// Maximum visible characters in a list preview, including the ellipsis when truncated.
    /// </summary>
    public const int MaxVisibleLength = 45;

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    /// <summary>
    /// Collapses whitespace and truncates to <see cref="MaxVisibleLength"/> without splitting Unicode text elements.
    /// </summary>
    /// <param name="reason">Full reason text; may be <see langword="null"/> or blank.</param>
    /// <returns>Preview text, or <see langword="null"/> when there is nothing to show.</returns>
    public static string? Truncate(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return null;
        }

        var collapsed = WhitespaceRegex().Replace(reason.Trim(), " ");
        var elements = new List<string>();
        var enumerator = StringInfo.GetTextElementEnumerator(collapsed);
        while (enumerator.MoveNext())
        {
            elements.Add(enumerator.GetTextElement());
        }

        if (elements.Count <= MaxVisibleLength)
        {
            return string.Concat(elements);
        }

        return string.Concat(elements.Take(MaxVisibleLength - 1)) + "…";
    }
}
