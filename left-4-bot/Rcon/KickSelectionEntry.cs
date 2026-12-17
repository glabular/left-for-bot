namespace left_4_bot.Rcon;

/// <summary>
/// One numbered row from a <c>/kick</c> roster snapshot.
/// </summary>
/// <param name="ClassicSteamId">Canonical classic Steam ID used as the kick target identity.</param>
/// <param name="DisplayName">In-game name shown in the list and success message.</param>
public sealed record KickSelectionEntry(
    string ClassicSteamId,
    string DisplayName);
