using System.Text.RegularExpressions;
using left_4_bot.Whois;

namespace left_4_bot.Rcon;

/// <summary>
/// Parses connected players from an RCON <c>status</c> response for moderation.
/// Unlike <see cref="RconStatusPlayerParser"/>, reports parse reliability and
/// retains only rows with a normalizable classic Steam ID.
/// </summary>
public static partial class ModerationStatusPlayerParser
{
    // Typical: # 2 "Name" STEAM_1:0:12345 00:12 ...
    // Or:      # 2 1 "Name" STEAM_1:0:12345 ...
    [GeneratedRegex(
        @"^#\s+\d+(?:\s+\d+)?\s+""(?<name>[^""]+)""\s+(?<steam>STEAM_\d+:\d+:\d+)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex StatusPlayerLineRegex();

    /// <summary>
    /// Parses a <c>status</c> response for moderation use.
    /// </summary>
    /// <param name="statusText">Raw RCON <c>status</c> output.</param>
    /// <returns>
    /// A reliable result when the response looks like engine status (including an empty roster);
    /// otherwise an unreliable result that must not be treated as proof of absence.
    /// </returns>
    public static ModerationStatusParseResult ParseDetailed(string statusText)
    {
        if (string.IsNullOrWhiteSpace(statusText))
        {
            return new ModerationStatusParseResult(
                false,
                [],
                "Пустой ответ status — нельзя подтвердить состав сервера.");
        }

        var players = new List<ModerationStatusPlayer>();
        var seenCanonical = new HashSet<string>(StringComparer.Ordinal);
        var sawStatusShape = false;

        using var reader = new StringReader(statusText);

        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (LooksLikeStatusShapeLine(trimmed))
            {
                sawStatusShape = true;
            }

            if (!trimmed.StartsWith('#')
                || (trimmed.Contains("userid", StringComparison.OrdinalIgnoreCase)
                    && trimmed.Contains("uniqueid", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var match = StatusPlayerLineRegex().Match(trimmed);
            if (!match.Success)
            {
                // BOT / STEAM_ID_PENDING / malformed player rows are skipped, not fatal.
                continue;
            }

            sawStatusShape = true;

            var rawSteam = match.Groups["steam"].Value;

            if (!SteamIdConverter.TryToCanonicalClassic(rawSteam, out var canonical)
                || string.IsNullOrWhiteSpace(canonical))
            {
                continue;
            }

            if (!seenCanonical.Add(canonical))
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();

            if (name.Length == 0)
            {
                name = canonical;
            }

            players.Add(new ModerationStatusPlayer(name, canonical, rawSteam));
        }

        if (players.Count > 0 || sawStatusShape)
        {
            return new ModerationStatusParseResult(true, players, null);
        }

        return new ModerationStatusParseResult(
            false,
            [],
            "Не удалось разобрать ответ status — нельзя подтвердить состав сервера.");
    }

    /// <summary>
    /// Counts roster rows whose canonical Steam ID matches <paramref name="canonicalSteamId"/>.
    /// </summary>
    /// <param name="players">Parsed moderation roster.</param>
    /// <param name="canonicalSteamId">Canonical classic Steam ID to match.</param>
    /// <returns>The number of matching players.</returns>
    public static int CountByCanonicalSteamId(
        IReadOnlyList<ModerationStatusPlayer> players,
        string canonicalSteamId) =>
        players.Count(p =>
            string.Equals(p.ClassicSteamId, canonicalSteamId, StringComparison.Ordinal));

    /// <summary>
    /// Finds the single roster row for <paramref name="canonicalSteamId"/> when exactly one exists.
    /// </summary>
    /// <param name="players">Parsed moderation roster.</param>
    /// <param name="canonicalSteamId">Canonical classic Steam ID to match.</param>
    /// <returns>The matching player, or <see langword="null"/> when zero or multiple matches exist.</returns>
    public static ModerationStatusPlayer? FindUniqueByCanonicalSteamId(
        IReadOnlyList<ModerationStatusPlayer> players,
        string canonicalSteamId)
    {
        ModerationStatusPlayer? found = null;

        foreach (var player in players)
        {
            if (!string.Equals(player.ClassicSteamId, canonicalSteamId, StringComparison.Ordinal))
            {
                continue;
            }

            if (found is not null)
            {
                return null;
            }

            found = player;
        }

        return found;
    }

    private static bool LooksLikeStatusShapeLine(string trimmed) =>
        trimmed.Contains("hostname", StringComparison.OrdinalIgnoreCase)
        || trimmed.StartsWith("map", StringComparison.OrdinalIgnoreCase)
        || trimmed.StartsWith("players", StringComparison.OrdinalIgnoreCase)
        || (trimmed.Contains("userid", StringComparison.OrdinalIgnoreCase)
            && trimmed.Contains("uniqueid", StringComparison.OrdinalIgnoreCase));
}
