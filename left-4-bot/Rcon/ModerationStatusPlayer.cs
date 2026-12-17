namespace left_4_bot.Rcon;

/// <summary>
/// A connected player row from a moderation-oriented RCON <c>status</c> parse.
/// </summary>
/// <param name="Name">In-game display name from the status line.</param>
/// <param name="ClassicSteamId">
/// Canonical classic Steam ID (<c>STEAM_1:Y:Z</c>).
/// </param>
/// <param name="RawSteamId">Steam ID text exactly as returned in the status line.</param>
public sealed record ModerationStatusPlayer(
    string Name,
    string ClassicSteamId,
    string RawSteamId);
