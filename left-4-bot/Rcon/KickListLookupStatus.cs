namespace left_4_bot.Rcon;

/// <summary>
/// Outcome of resolving a numbered target from a <c>/kick</c> list snapshot.
/// </summary>
public enum KickListLookupStatus
{
    /// <summary>
    /// The index matched an active snapshot entry.
    /// </summary>
    Found = 0,

    /// <summary>
    /// No snapshot exists for the chat, list message, and operator combination.
    /// </summary>
    Missing = 1,

    /// <summary>
    /// The snapshot expired after its time-to-live.
    /// </summary>
    Expired = 2,

    /// <summary>
    /// The snapshot was already consumed by a previous successful selection.
    /// </summary>
    AlreadyUsed = 3,

    /// <summary>
    /// The requested number is outside the snapshot range.
    /// </summary>
    InvalidIndex = 4,
}
