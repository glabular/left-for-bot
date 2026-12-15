namespace left_4_bot.Persistence;

/// <summary>
/// Bot-side metadata for an active Steam ID ban on the game server.
/// Presence and duration of the ban are determined by the server; this row stores operator notes.
/// </summary>
public sealed class BanMetadata
{
    public long Id { get; set; }

    /// <summary>
    /// Canonical classic Steam ID (<c>STEAM_1:Y:Z</c>).
    /// </summary>
    public string ClassicSteamId { get; set; } = string.Empty;

    /// <summary>
    /// Full ban reason text when the operator provided one; otherwise <see langword="null"/>.
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Telegram user id of the operator who recorded this ban through the bot.
    /// </summary>
    public long BannedByTelegramUserId { get; set; }

    /// <summary>
    /// Snapshot of the operator Telegram display name at ban time (first and last name).
    /// </summary>
    public string? BannedByDisplayName { get; set; }

    /// <summary>
    /// UTC instant when the bot recorded or replaced this metadata after a confirmed ban.
    /// </summary>
    public DateTimeOffset BannedAt { get; set; }
}
