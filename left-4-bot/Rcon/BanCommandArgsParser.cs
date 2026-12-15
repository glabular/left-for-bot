namespace left_4_bot.Rcon;

/// <summary>
/// Splits <c>/ban</c> and similar command arguments into a target token and an optional trailing reason.
/// </summary>
public static class BanCommandArgsParser
{
    /// <summary>
    /// Takes the first whitespace-separated token as the target and the remainder as the reason.
    /// </summary>
    /// <param name="args">Raw command arguments without the command name.</param>
    /// <param name="target">First token when present; otherwise empty.</param>
    /// <param name="reason">
    /// Remaining text after the target when non-whitespace; otherwise <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> when a target token exists; otherwise <see langword="false"/>.</returns>
    public static bool TrySplitTargetAndReason(string args, out string target, out string? reason)
    {
        target = string.Empty;
        reason = null;

        if (string.IsNullOrWhiteSpace(args))
        {
            return false;
        }

        var trimmed = args.Trim();
        var separatorIndex = trimmed.IndexOfAny([' ', '\t', '\r', '\n']);
        if (separatorIndex < 0)
        {
            target = trimmed;
            return true;
        }

        target = trimmed[..separatorIndex];
        var remainder = trimmed[(separatorIndex + 1)..].Trim();
        reason = string.IsNullOrWhiteSpace(remainder) ? null : remainder;
        return !string.IsNullOrWhiteSpace(target);
    }
}
