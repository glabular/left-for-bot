using System.Globalization;

namespace left_4_bot.Rcon;

/// <summary>
/// Encodes and parses <c>/kick</c> inline-button callback payloads.
/// </summary>
public static class KickCallbackData
{
    private const string Prefix = "kick:v1:";
    private const int MaxCallbackDataBytes = 64;

    /// <summary>
    /// Builds callback data for a numbered kick button.
    /// </summary>
    /// <param name="listId">Opaque list identifier bound to the roster message.</param>
    /// <param name="oneBasedIndex">1-based player number from the roster.</param>
    /// <returns>Callback payload within Telegram's size limit.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="listId"/> is blank or <paramref name="oneBasedIndex"/> is less than 1.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the encoded payload exceeds 64 bytes.
    /// </exception>
    public static string Format(string listId, int oneBasedIndex)
    {
        if (string.IsNullOrWhiteSpace(listId))
        {
            throw new ArgumentException("List id is required.", nameof(listId));
        }

        if (oneBasedIndex < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(oneBasedIndex), "Index must be at least 1.");
        }

        var payload = Prefix
            + listId.Trim()
            + ":"
            + oneBasedIndex.ToString(CultureInfo.InvariantCulture);

        if (System.Text.Encoding.UTF8.GetByteCount(payload) > MaxCallbackDataBytes)
        {
            throw new InvalidOperationException("Kick callback data exceeds Telegram's 64-byte limit.");
        }

        return payload;
    }

    /// <summary>
    /// Attempts to parse a kick callback payload.
    /// </summary>
    /// <param name="callbackData">Raw callback data from Telegram.</param>
    /// <param name="listId">Parsed list identifier when parsing succeeds.</param>
    /// <param name="oneBasedIndex">Parsed 1-based roster number when parsing succeeds.</param>
    /// <returns>
    /// <see langword="true"/> when the payload matches the kick v1 format; otherwise <see langword="false"/>.
    /// </returns>
    public static bool TryParse(string? callbackData, out string listId, out int oneBasedIndex)
    {
        listId = string.Empty;
        oneBasedIndex = 0;

        if (string.IsNullOrWhiteSpace(callbackData)
            || !callbackData.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var rest = callbackData[Prefix.Length..];
        var separator = rest.LastIndexOf(':');

        if (separator <= 0 || separator >= rest.Length - 1)
        {
            return false;
        }

        var parsedListId = rest[..separator];
        var indexText = rest[(separator + 1)..];

        if (string.IsNullOrWhiteSpace(parsedListId)
            || !int.TryParse(indexText, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || index < 1)
        {
            return false;
        }

        listId = parsedListId;
        oneBasedIndex = index;

        return true;
    }
}
