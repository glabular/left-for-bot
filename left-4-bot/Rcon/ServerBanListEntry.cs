namespace left_4_bot.Rcon;

/// <summary>
/// One row from an RCON <c>listid</c> response.
/// </summary>
/// <param name="BanSlot">Engine ban-list slot number from the response (informational only).</param>
/// <param name="ClassicSteamId">Canonical classic Steam ID (<c>STEAM_1:Y:Z</c>) used for comparisons.</param>
/// <param name="RawSteamId">Steam ID text exactly as returned by the server, suitable for <c>removeid</c>.</param>
/// <param name="DurationLabel">Localized or raw duration label when present; otherwise <see langword="null"/>.</param>
public sealed record ServerBanListEntry(
    int BanSlot,
    string ClassicSteamId,
    string RawSteamId,
    string? DurationLabel);
