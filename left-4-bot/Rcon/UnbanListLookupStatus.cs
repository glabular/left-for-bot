namespace left_4_bot.Rcon;

/// <summary>
/// Result of resolving a numbered entry from the in-memory <c>/unban</c> list for a chat.
/// </summary>
public enum UnbanListLookupStatus
{
    /// <summary>
    /// The requested number maps to a selectable ban entry.
    /// </summary>
    Found = 0,

    /// <summary>
    /// No unban list has been requested for this chat yet.
    /// </summary>
    Missing = 1,

    /// <summary>
    /// The previous list was already consumed by a valid <c>/unban N</c>.
    /// </summary>
    AlreadyUsed = 2,

    /// <summary>
    /// The list existed but exceeded <see cref="PlayerModerationSelectionStore.SelectionTtl"/>.
    /// </summary>
    Expired = 3,

    /// <summary>
    /// A list is active, but the requested number is not in it.
    /// </summary>
    InvalidIndex = 4,
}
