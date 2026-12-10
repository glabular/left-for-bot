namespace left_4_bot.Storage;

/// <summary>
/// Resolves local storage paths for the SQLite database and downloaded server files.
/// When <see cref="BotStorageOptions.Root"/> is set, paths are built under that root;
/// otherwise the process content root or configured fallback directories are used.
/// </summary>
public static class BotStoragePaths
{
    /// <summary>
    /// Resolves the absolute path of the SQLite database file.
    /// </summary>
    /// <param name="contentRootPath">Application content root used when storage root is unset.</param>
    /// <param name="storageRoot">
    /// Optional storage root from <see cref="BotStorageOptions.Root"/>.
    /// Whitespace-only values are treated as unset.
    /// </param>
    /// <returns>Absolute path to <c>bot.db</c>.</returns>
    public static string ResolveDatabasePath(string contentRootPath, string? storageRoot = null)
    {
        var root = NormalizeRoot(storageRoot);
        if (root is not null)
        {
            return Path.GetFullPath(Path.Combine(root, "data", "bot.db"));
        }

        return Path.GetFullPath(Path.Combine(contentRootPath, "data", "bot.db"));
    }

    /// <summary>
    /// Resolves the local inbox directory for raw server <c>.log</c> files.
    /// </summary>
    /// <param name="fallbackDirectory">
    /// Relative or absolute fallback used when storage root is unset
    /// (typically <c>ServerLogs:LocalInboxDirectory</c>).
    /// </param>
    /// <param name="storageRoot">
    /// Optional storage root from <see cref="BotStorageOptions.Root"/>.
    /// </param>
    /// <returns>Absolute path of the server-log inbox.</returns>
    public static string ResolveServerLogInboxDirectory(
        string fallbackDirectory,
        string? storageRoot = null)
    {
        var root = NormalizeRoot(storageRoot);
        if (root is not null)
        {
            return Path.GetFullPath(Path.Combine(root, "logs", "server-logs"));
        }

        return Path.GetFullPath(fallbackDirectory);
    }

    /// <summary>
    /// Resolves the local inbox directory for playstats <c>.txt</c> files.
    /// </summary>
    /// <param name="fallbackDirectory">
    /// Relative or absolute fallback used when storage root is unset
    /// (typically <c>ServerLogs:LocalPlayStatsInboxDirectory</c>).
    /// </param>
    /// <param name="storageRoot">
    /// Optional storage root from <see cref="BotStorageOptions.Root"/>.
    /// </param>
    /// <returns>Absolute path of the playstats inbox.</returns>
    public static string ResolvePlayStatsInboxDirectory(
        string fallbackDirectory,
        string? storageRoot = null)
    {
        var root = NormalizeRoot(storageRoot);
        if (root is not null)
        {
            return Path.GetFullPath(Path.Combine(root, "logs", "playstats"));
        }

        return Path.GetFullPath(fallbackDirectory);
    }

    /// <summary>
    /// Returns a trimmed storage root, or <see langword="null"/> when the value is missing or blank.
    /// </summary>
    /// <param name="storageRoot">Configured storage root.</param>
    /// <returns>Normalized root path, or <see langword="null"/>.</returns>
    public static string? NormalizeRoot(string? storageRoot) =>
        string.IsNullOrWhiteSpace(storageRoot) ? null : storageRoot.Trim();
}
