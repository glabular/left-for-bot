namespace left_4_bot.Rcon;

/// <summary>
/// Result of parsing an RCON <c>listid</c> response, including whether the parse is reliable enough for confirmation checks.
/// </summary>
/// <param name="IsReliable">
/// <see langword="true"/> when the response can be treated as a complete ban list
/// (including a recognized empty list); otherwise, <see langword="false"/>.
/// </param>
/// <param name="Entries">Parsed ban rows when available; empty when the list is empty or unreliable.</param>
/// <param name="ErrorMessage">Human-readable reason when <paramref name="IsReliable"/> is <see langword="false"/>; otherwise <see langword="null"/>.</param>
public sealed record BanIdListParseResult(
    bool IsReliable,
    IReadOnlyList<ServerBanListEntry> Entries,
    string? ErrorMessage);
