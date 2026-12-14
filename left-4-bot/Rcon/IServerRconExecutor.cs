namespace left_4_bot.Rcon;

/// <summary>
/// Executes RCON commands against the configured game server.
/// </summary>
public interface IServerRconExecutor
{
    /// <summary>
    /// Returns a configuration error message when RCON is not ready; otherwise <see langword="null"/>.
    /// </summary>
    string? GetConfigurationError();

    /// <summary>
    /// Sends a single RCON command and returns the transport outcome.
    /// </summary>
    /// <param name="command">Command text to send.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Transport success flag and the raw server response or error text.</returns>
    Task<ServerRconResult> TryExecuteAsync(
        string command,
        CancellationToken cancellationToken = default);
}
