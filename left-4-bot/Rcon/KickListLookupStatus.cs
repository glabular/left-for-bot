namespace left_4_bot.Rcon;

/// <summary>
/// Outcome of resolving a numbered target from a <c>/kick</c> list snapshot.
/// </summary>
public enum KickListLookupStatus
{
    /// <summary>
    /// The index matched an available snapshot entry and processing started.
    /// </summary>
    Found = 0,

    /// <summary>
    /// No snapshot exists for the chat.
    /// </summary>
    Missing = 1,

    /// <summary>
    /// The snapshot expired after its time-to-live.
    /// </summary>
    Expired = 2,

    /// <summary>
    /// The requested number is outside the snapshot range.
    /// </summary>
    InvalidIndex = 3,

    /// <summary>
    /// The numbered entry is already being processed.
    /// </summary>
    InProgress = 4,

    /// <summary>
    /// The numbered entry was already kicked successfully from this snapshot.
    /// </summary>
    AlreadyKicked = 5,
}
