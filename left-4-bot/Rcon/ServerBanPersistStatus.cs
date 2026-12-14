namespace left_4_bot.Rcon;

/// <summary>
/// Describes whether a confirmed in-memory ban change was followed by a successful <c>writeid</c> exchange.
/// </summary>
public enum ServerBanPersistStatus
{
    /// <summary>
    /// No persist step was attempted, or the in-memory change was not confirmed.
    /// </summary>
    None = 0,

    /// <summary>
    /// The <c>writeid</c> RCON exchange completed without a transport error.
    /// This does not prove that the on-disk file was inspected.
    /// </summary>
    WriteCommandSucceeded = 1,

    /// <summary>
    /// The in-memory change was confirmed, but the <c>writeid</c> RCON exchange failed.
    /// </summary>
    WriteCommandFailed = 2,
}
