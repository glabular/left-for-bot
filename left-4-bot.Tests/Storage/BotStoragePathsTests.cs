using left_4_bot.Storage;

namespace left_4_bot.Tests.Storage;

public sealed class BotStoragePathsTests
{
    private const string SampleRoot = @"D:\Left 4 Bot";

    [Fact]
    public void ResolveDatabasePath_WhenStorageRootSet_UsesConfiguredRoot()
    {
        var path = BotStoragePaths.ResolveDatabasePath(@"C:\app", SampleRoot);

        Assert.Equal(
            Path.GetFullPath(Path.Combine(SampleRoot, "data", "bot.db")),
            path);
    }

    [Fact]
    public void ResolveDatabasePath_WhenStorageRootUnset_UsesContentRoot()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), "left-4-bot-content-" + Guid.NewGuid());

        try
        {
            var path = BotStoragePaths.ResolveDatabasePath(contentRoot, storageRoot: null);

            Assert.Equal(
                Path.GetFullPath(Path.Combine(contentRoot, "data", "bot.db")),
                path);
        }
        finally
        {
            if (Directory.Exists(contentRoot))
            {
                Directory.Delete(contentRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void ResolveServerLogAndPlayStats_WhenStorageRootSet_UseLogsSubfolders()
    {
        var serverLogs = BotStoragePaths.ResolveServerLogInboxDirectory(
            "data/server-logs/inbox",
            SampleRoot);
        var playStats = BotStoragePaths.ResolvePlayStatsInboxDirectory(
            "data/playstats/inbox",
            SampleRoot);

        Assert.Equal(
            Path.GetFullPath(Path.Combine(SampleRoot, "logs", "server-logs")),
            serverLogs);
        Assert.Equal(
            Path.GetFullPath(Path.Combine(SampleRoot, "logs", "playstats")),
            playStats);
    }

    [Fact]
    public void ResolveServerLogAndPlayStats_WhenStorageRootUnset_UseFallbacks()
    {
        var workDir = Path.Combine(Path.GetTempPath(), "left-4-bot-cwd-" + Guid.NewGuid());
        Directory.CreateDirectory(workDir);

        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(workDir);

            var serverLogs = BotStoragePaths.ResolveServerLogInboxDirectory(
                "data/server-logs/inbox",
                storageRoot: "  ");
            var playStats = BotStoragePaths.ResolvePlayStatsInboxDirectory(
                "data/playstats/inbox",
                storageRoot: null);

            Assert.Equal(
                Path.GetFullPath(Path.Combine(workDir, "data", "server-logs", "inbox")),
                serverLogs);
            Assert.Equal(
                Path.GetFullPath(Path.Combine(workDir, "data", "playstats", "inbox")),
                playStats);
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            if (Directory.Exists(workDir))
            {
                Directory.Delete(workDir, recursive: true);
            }
        }
    }

    [Fact]
    public void RuntimeAndDesignTimeDatabasePaths_Match_ForSameRoot()
    {
        const string contentRoot = @"C:\bots\left-4-bot";

        var runtime = BotStoragePaths.ResolveDatabasePath(contentRoot, SampleRoot);
        var designTime = BotStoragePaths.ResolveDatabasePath(contentRoot, SampleRoot);

        Assert.Equal(runtime, designTime);
        Assert.Equal(
            Path.GetFullPath(Path.Combine(SampleRoot, "data", "bot.db")),
            runtime);
    }
}
