using System.Text.RegularExpressions;
using left_4_bot.Whois;

namespace left_4_bot.Rcon;

/// <summary>
/// Parses Steam ID bans from an RCON <c>listid</c> response.
/// </summary>
public static partial class BanIdListParser
{
    [GeneratedRegex(
        @"^\s*(?<slot>\d+)\s+(?<steam>STEAM_\d+:\d+:\d+)\s*(?::\s*(?<duration>.+?))?\s*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BanRowRegex();

    /// <summary>
    /// Extracts ban rows from raw <c>listid</c> text.
    /// </summary>
    /// <param name="listidText">Raw RCON response.</param>
    /// <returns>Parsed entries in list order; empty when none found.</returns>
    public static IReadOnlyList<ServerBanListEntry> Parse(string listidText) =>
        ParseDetailed(listidText).Entries;

    /// <summary>
    /// Parses a <c>listid</c> response and reports whether the result is reliable for confirmation checks.
    /// </summary>
    /// <param name="listidText">Raw RCON response.</param>
    /// <returns>
    /// A reliable result when rows were parsed, or when the response is recognized as an empty ban list;
    /// otherwise an unreliable result that must not be treated as proof of absence.
    /// </returns>
    public static BanIdListParseResult ParseDetailed(string listidText)
    {
        if (string.IsNullOrWhiteSpace(listidText))
        {
            return new BanIdListParseResult(
                false,
                [],
                "Пустой ответ listid — нельзя подтвердить состояние банлиста.");
        }

        var entries = new List<ServerBanListEntry>();

        using var reader = new StringReader(listidText);
        while (reader.ReadLine() is { } line)
        {
            var match = BanRowRegex().Match(line);
            if (!match.Success)
            {
                continue;
            }

            if (!int.TryParse(match.Groups["slot"].Value, out var slot))
            {
                continue;
            }

            var rawSteam = match.Groups["steam"].Value;
            if (!SteamIdConverter.TryToCanonicalClassic(rawSteam, out var classic))
            {
                classic = rawSteam;
            }

            var duration = match.Groups["duration"].Success
                ? match.Groups["duration"].Value.Trim()
                : null;

            if (string.IsNullOrWhiteSpace(duration))
            {
                duration = null;
            }
            else if (duration.Equals("permanent", StringComparison.OrdinalIgnoreCase))
            {
                duration = "навсегда";
            }

            entries.Add(new ServerBanListEntry(slot, classic, rawSteam, duration));
        }

        if (entries.Count > 0)
        {
            return new BanIdListParseResult(true, entries, null);
        }

        if (LooksLikeRecognizedEmptyList(listidText))
        {
            return new BanIdListParseResult(true, [], null);
        }

        return new BanIdListParseResult(
            false,
            [],
            "Не удалось разобрать ответ listid — нельзя подтвердить состояние банлиста.");
    }

    private static bool LooksLikeRecognizedEmptyList(string listidText)
    {
        return listidText.Contains("empty", StringComparison.OrdinalIgnoreCase)
            || listidText.Contains("Banid", StringComparison.OrdinalIgnoreCase);
    }
}
