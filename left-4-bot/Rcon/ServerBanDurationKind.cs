namespace left_4_bot.Rcon;

/// <summary>
/// Classifies a <c>listid</c> duration label for ban confirmation and unban policy.
/// </summary>
public enum ServerBanDurationKind
{
    /// <summary>
    /// The label is missing or not recognized as permanent or timed.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// The ban is permanent (<c>permanent</c> / localized forever label).
    /// </summary>
    Permanent = 1,

    /// <summary>
    /// The ban has a finite duration reported by the engine (typically minutes).
    /// </summary>
    Temporary = 2,
}
