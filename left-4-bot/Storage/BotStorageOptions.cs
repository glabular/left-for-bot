namespace left_4_bot.Storage;

/// <summary>
/// Local storage settings for the SQLite database and downloaded server files,
/// bound from the <c>BotStorage</c> configuration section.
/// </summary>
public sealed class BotStorageOptions
{
    /// <summary>
    /// Name of the configuration section in appsettings.
    /// </summary>
    public const string SectionName = "BotStorage";

    /// <summary>
    /// Absolute or relative root directory that contains <c>data</c> and <c>logs</c>.
    /// When empty, the bot stores files under the application content root instead.
    /// </summary>
    public string Root { get; set; } = string.Empty;
}
