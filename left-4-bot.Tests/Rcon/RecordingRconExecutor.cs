using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

/// <summary>
/// Test double that records RCON commands and returns scripted responses in order.
/// </summary>
internal sealed class RecordingRconExecutor : IServerRconExecutor
{
    private readonly Queue<ServerRconResult> _responses = new();

    public List<string> Commands { get; } = [];

    public string? ConfigurationError { get; set; }

    public void Enqueue(bool isSuccess, string message) =>
        _responses.Enqueue(new ServerRconResult(isSuccess, message));

    public string? GetConfigurationError() => ConfigurationError;

    public Task<ServerRconResult> TryExecuteAsync(
        string command,
        CancellationToken cancellationToken = default)
    {
        Commands.Add(command);

        if (_responses.Count == 0)
        {
            throw new InvalidOperationException($"No scripted RCON response for command: {command}");
        }

        return Task.FromResult(_responses.Dequeue());
    }
}
