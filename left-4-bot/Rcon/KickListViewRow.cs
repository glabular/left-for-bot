namespace left_4_bot.Rcon;

/// <summary>
/// One numbered row from a <see cref="KickListView"/>.
/// </summary>
/// <param name="Number">1-based roster number.</param>
/// <param name="Entry">Player identity and display name for the row.</param>
/// <param name="IsKicked">
/// <see langword="true"/> when this number was already kicked successfully from the snapshot.
/// </param>
public sealed record KickListViewRow(
    int Number,
    KickSelectionEntry Entry,
    bool IsKicked);
