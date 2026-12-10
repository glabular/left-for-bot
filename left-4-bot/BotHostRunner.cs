using left_4_bot.Call;
using left_4_bot.Handlers;
using left_4_bot.L4D2;
using left_4_bot.Persistence;
using left_4_bot.Rcon;
using left_4_bot.ServerLogs;
using left_4_bot.Spy;
using left_4_bot.Storage;
using left_4_bot.TelegramClient;
using left_4_bot.Whois;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace left_4_bot;

public static class BotHostRunner
{
    public static async Task RunAsync(BotSettings settings)
    {
        var builder = Host.CreateApplicationBuilder();

        builder.Configuration.AddJsonFile(
            "appsettings.Local.json",
            optional: true,
            reloadOnChange: false);
        builder.Configuration.AddUserSecrets(typeof(Program).Assembly);
        builder.Services.Configure<GoldenPoolOptions>(
            builder.Configuration.GetSection("GoldenPool"));
        builder.Services.AddSingleton<GoldenPoolService>();
        builder.Services.AddSingleton<GoldenPoolEditLimiter>();
        builder.Services.Configure<CallListOptions>(
            builder.Configuration.GetSection(CallListOptions.SectionName));
        builder.Services.AddSingleton<CallListService>();
        builder.Services.Configure<BotStorageOptions>(
            builder.Configuration.GetSection(BotStorageOptions.SectionName));
        builder.Services.AddServerLogSync(builder.Configuration);
        builder.Services.AddRcon(builder.Configuration);
        builder.Services.AddWhois(builder.Configuration);
        builder.Services.AddSpy();
        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton<TelegramConnectionMonitor>();
        builder.Services.AddSingleton<ITelegramBotClient>(sp =>
            new ThrottlingTelegramBotClient(
                new TelegramBotClient(settings.Token),
                sp.GetRequiredService<ILogger<ThrottlingTelegramBotClient>>()));
        builder.Services.AddHostedService<TelegramBotHostedService>();
        builder.Services.AddSingleton<UpdateHandler>();
        builder.Services.AddSingleton<BotUsernameProvider>();
        builder.Services.AddSingleton<HeavyCommandGate>();
        builder.Services.AddSingleton<GroupCommandHandler>();

        var contentRoot = builder.Environment.ContentRootPath;
        var storageRoot = builder.Configuration
            .GetSection(BotStorageOptions.SectionName)
            .Get<BotStorageOptions>()
            ?.Root;
        var dbPath = BotStoragePaths.ResolveDatabasePath(contentRoot, storageRoot);
        builder.Services.AddBotPersistence(dbPath);

        var host = builder.Build();

        System.Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
        };

        var startupLogger = host.Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("BotHostRunner");
        var serverLogOptions = host.Services.GetRequiredService<IOptions<ServerLogSyncOptions>>().Value;
        var botStorageOptions = host.Services.GetRequiredService<IOptions<BotStorageOptions>>().Value;
        var serverLogInbox = BotStoragePaths.ResolveServerLogInboxDirectory(
            serverLogOptions.LocalInboxDirectory,
            botStorageOptions.Root);
        var playStatsInbox = BotStoragePaths.ResolvePlayStatsInboxDirectory(
            serverLogOptions.LocalPlayStatsInboxDirectory,
            botStorageOptions.Root);
        startupLogger.LogInformation("Database path: {DatabasePath}", dbPath);
        startupLogger.LogInformation("Server log inbox: {ServerLogInbox}", serverLogInbox);
        startupLogger.LogInformation("Playstats inbox: {PlayStatsInbox}", playStatsInbox);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<BotDbContext>>();
            await using var db = await dbFactory.CreateDbContextAsync();
            await db.Database.MigrateAsync();
        }

        await host.RunAsync();
    }
}
