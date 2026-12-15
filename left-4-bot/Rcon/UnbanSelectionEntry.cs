namespace left_4_bot.Rcon;

/// <summary>
/// One numbered row from an <c>/unban</c> list message (includes display name for chat messages).
/// </summary>
/// <param name="ClassicSteamId">Canonical classic Steam ID of the banned account.</param>
/// <param name="DisplayName">Persona name or Steam ID shown in the list.</param>
/// <param name="DurationLabel">Ban duration label when present; otherwise <see langword="null"/>.</param>
/// <param name="Reason">Full ban reason from bot metadata when present; otherwise <see langword="null"/>.</param>
public sealed record UnbanSelectionEntry(
    string ClassicSteamId,
    string DisplayName,
    string? DurationLabel,
    string? Reason = null);
