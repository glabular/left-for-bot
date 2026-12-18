namespace left_4_bot.Rcon;

/// <summary>
/// Read-only snapshot of a <c>/kick</c> roster used to refresh Telegram message text and buttons.
/// </summary>
/// <param name="ListId">Opaque identifier encoded in inline-button callbacks.</param>
/// <param name="MessageId">Telegram message id of the roster, when known.</param>
/// <param name="Rows">Ordered roster rows with kick state.</param>
public sealed record KickListView(
    string ListId,
    int? MessageId,
    IReadOnlyList<KickListViewRow> Rows);
