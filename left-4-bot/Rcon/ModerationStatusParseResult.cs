namespace left_4_bot.Rcon;

/// <summary>
/// Result of parsing an RCON <c>status</c> response for moderation.
/// </summary>
/// <param name="IsReliable">
/// <see langword="true"/> when the response can be treated as a complete roster
/// (including a recognized empty player list); otherwise <see langword="false"/>.
/// </param>
/// <param name="Players">
/// Players with a normalizable classic Steam ID, deduplicated by canonical ID.
/// Empty when the roster is empty or the parse is unreliable.
/// </param>
/// <param name="ErrorMessage">
/// Human-readable reason when <paramref name="IsReliable"/> is <see langword="false"/>;
/// otherwise <see langword="null"/>.
/// </param>
public sealed record ModerationStatusParseResult(
    bool IsReliable,
    IReadOnlyList<ModerationStatusPlayer> Players,
    string? ErrorMessage);
