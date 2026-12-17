namespace left_4_bot.Rcon;

/// <summary>
/// Classifies ban duration labels returned by RCON <c>listid</c>.
/// </summary>
public static class ServerBanDurationClassifier
{
    /// <summary>
    /// Maps a duration label to <see cref="ServerBanDurationKind"/>.
    /// </summary>
    /// <param name="durationLabel">
    /// Label from a parsed <c>listid</c> row, including localized permanent text such as
    /// <c>навсегда</c>, timed text such as <c>1.000 min</c>, or <see langword="null"/>.
    /// </param>
    /// <returns>The classified duration kind.</returns>
    public static ServerBanDurationKind Classify(string? durationLabel)
    {
        if (string.IsNullOrWhiteSpace(durationLabel))
        {
            return ServerBanDurationKind.Unknown;
        }

        var trimmed = durationLabel.Trim();

        if (trimmed.Equals("навсегда", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("permanent", StringComparison.OrdinalIgnoreCase))
        {
            return ServerBanDurationKind.Permanent;
        }

        // Source engines typically report timed bans as "<number> min".
        if (trimmed.Contains("min", StringComparison.OrdinalIgnoreCase))
        {
            return ServerBanDurationKind.Temporary;
        }

        return ServerBanDurationKind.Unknown;
    }
}
