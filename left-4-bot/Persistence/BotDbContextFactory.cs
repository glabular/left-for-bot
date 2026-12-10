using left_4_bot.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace left_4_bot.Persistence;

public sealed class BotDbContextFactory : IDesignTimeDbContextFactory<BotDbContext>
{
    public BotDbContext CreateDbContext(string[] args)
    {
        var contentRoot = Directory.GetCurrentDirectory();
        var configuration = new ConfigurationBuilder()
            .SetBasePath(contentRoot)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        var storageRoot = configuration
            .GetSection(BotStorageOptions.SectionName)
            .Get<BotStorageOptions>()
            ?.Root;
        var dbPath = BotStoragePaths.ResolveDatabasePath(contentRoot, storageRoot);
        var options = new DbContextOptionsBuilder<BotDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;
        return new BotDbContext(options);
    }
}
