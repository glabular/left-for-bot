namespace left_4_bot.Rcon;

/// <summary>
/// Outcome of a ban or unban RCON sequence.
/// </summary>
/// <param name="IsSuccess">
/// <see langword="true"/> when the intended in-memory ban state was confirmed via a reliable <c>listid</c> read;
/// otherwise <see langword="false"/>.
/// </param>
/// <param name="Message">Detail or error text for the operator.</param>
/// <param name="PersistStatus">Outcome of the optional <c>writeid</c> step after a confirmed memory change.</param>
public sealed record ServerBanActionResult(
    bool IsSuccess,
    string Message,
    ServerBanPersistStatus PersistStatus = ServerBanPersistStatus.None);
