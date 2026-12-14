using left_4_bot.Persistence;
using left_4_bot.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;

namespace left_4_bot.Tests.Persistence;

public sealed class BotCommandUsageRankingBuilderTests
{
    [Fact]
    public void Build_ReturnsEmpty_WhenNoUsages()
    {
        var ranking = BotCommandUsageRankingBuilder.Build([]);

        Assert.True(ranking.IsEmpty);
        Assert.Equal(
            "Пока нет данных об использовании команд.",
            BotCommandUsageReportFormatter.Format(ranking));
    }

    [Fact]
    public void Build_ExcludesBotstatsAndCapsTopFiveCommands()
    {
        var usages = new List<BotCommandUsage>();

        AddCalls(usages, "stat", userId: 1, "Аня", count: 10);
        AddCalls(usages, "call", userId: 1, "Аня", count: 9);
        AddCalls(usages, "map", userId: 1, "Аня", count: 8);
        AddCalls(usages, "help", userId: 1, "Аня", count: 7);
        AddCalls(usages, "balance", userId: 1, "Аня", count: 6);
        AddCalls(usages, "link", userId: 1, "Аня", count: 5);
        AddCalls(usages, "botstats", userId: 1, "Аня", count: 100);

        var ranking = BotCommandUsageRankingBuilder.Build(usages);

        Assert.Equal(5, ranking.Commands.Count);
        Assert.Equal(
            ["stat", "call", "map", "help", "balance"],
            ranking.Commands.Select(command => command.Command).ToArray());
        Assert.DoesNotContain(ranking.Commands, command => command.Command == "link");
        Assert.DoesNotContain(ranking.Commands, command => command.Command == "botstats");
    }

    [Fact]
    public void Build_UsesFullCommandTotal_AndCapsTopThreeCallers()
    {
        var usages = new List<BotCommandUsage>();
        AddCalls(usages, "stat", userId: 1, "Вася", count: 50);
        AddCalls(usages, "stat", userId: 2, "Петя", count: 30);
        AddCalls(usages, "stat", userId: 3, "Маша", count: 20);
        AddCalls(usages, "stat", userId: 4, "Коля", count: 10);

        var ranking = BotCommandUsageRankingBuilder.Build(usages);
        var stat = Assert.Single(ranking.Commands);

        Assert.Equal(110, stat.TotalCalls);
        Assert.Equal(3, stat.TopCallers.Count);
        Assert.Equal(
            [1L, 2L, 3L],
            stat.TopCallers.Select(caller => caller.TelegramUserId).ToArray());
        Assert.Equal(50 + 30 + 20, stat.TopCallers.Sum(caller => caller.CallCount));
        Assert.True(stat.TotalCalls > stat.TopCallers.Sum(caller => caller.CallCount));
    }

    [Fact]
    public void Build_BreaksTiesByCommandNameAndUserId()
    {
        var usages = new List<BotCommandUsage>();
        AddCalls(usages, "zeta", userId: 2, "Б", count: 6);
        AddCalls(usages, "alpha", userId: 9, "Я", count: 2);
        AddCalls(usages, "alpha", userId: 3, "В", count: 2);
        AddCalls(usages, "alpha", userId: 1, "А", count: 2);

        var ranking = BotCommandUsageRankingBuilder.Build(usages);

        Assert.Equal(["alpha", "zeta"], ranking.Commands.Select(c => c.Command).ToArray());
        Assert.Equal(6, ranking.Commands[0].TotalCalls);
        Assert.Equal(6, ranking.Commands[1].TotalCalls);
        Assert.Equal(
            [1L, 3L, 9L],
            ranking.Commands[0].TopCallers.Select(caller => caller.TelegramUserId).ToArray());
    }

    [Fact]
    public void Build_UsesLatestDisplayName_AndFallbackWhenEmpty()
    {
        var usages = new List<BotCommandUsage>
        {
            new()
            {
                TelegramUserId = 7,
                DisplayName = "Старое",
                Command = "call",
                CalledAt = DateTimeOffset.FromUnixTimeSeconds(100),
            },
            new()
            {
                TelegramUserId = 7,
                DisplayName = "Новое",
                Command = "call",
                CalledAt = DateTimeOffset.FromUnixTimeSeconds(200),
            },
            new()
            {
                TelegramUserId = 8,
                DisplayName = "",
                Command = "call",
                CalledAt = DateTimeOffset.FromUnixTimeSeconds(150),
            },
        };

        var ranking = BotCommandUsageRankingBuilder.Build(usages);
        var call = Assert.Single(ranking.Commands);

        Assert.Equal("Новое", call.TopCallers[0].DisplayName);
        Assert.Equal("Пользователь #8", call.TopCallers[1].DisplayName);
    }

    [Fact]
    public void Format_MatchesExpectedLayout()
    {
        var ranking = new BotCommandUsageAllTimeRanking(
        [
            new BotCommandUsageCommandStat(
                "stat",
                421,
                [
                    new BotCommandUsageCallerStat(1, "Вася", 256),
                    new BotCommandUsageCallerStat(2, "Петя", 120),
                    new BotCommandUsageCallerStat(3, "Маша", 49),
                ]),
            new BotCommandUsageCommandStat(
                "restart",
                45,
                [
                    new BotCommandUsageCallerStat(4, "Миша", 28),
                ]),
        ]);

        var text = BotCommandUsageReportFormatter.Format(ranking);

        Assert.Equal(
            """
            Топ вызовов команд за всё время

            /stat — 421
            • Вася — 256
            • Петя — 120
            • Маша — 49

            /restart — 45
            • Миша — 28
            """.Replace("\r\n", "\n"),
            text.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task GetAllTimeRankingAsync_ReadsFromDatabase()
    {
        using var db = new SqliteTestDb();
        await using var context = db.Factory.CreateDbContext();

        context.BotCommandUsages.AddRange(
            new BotCommandUsage
            {
                TelegramUserId = 1,
                DisplayName = "Аня",
                Command = "map",
                CalledAt = DateTimeOffset.UtcNow,
            },
            new BotCommandUsage
            {
                TelegramUserId = 1,
                DisplayName = "Аня",
                Command = "botstats",
                CalledAt = DateTimeOffset.UtcNow,
            });
        await context.SaveChangesAsync();

        var service = new BotCommandUsageService(
            db.Factory,
            NullLogger<BotCommandUsageService>.Instance);

        var ranking = await service.GetAllTimeRankingAsync(CancellationToken.None);
        var map = Assert.Single(ranking.Commands);
        Assert.Equal("map", map.Command);
        Assert.Equal(1, map.TotalCalls);
    }

    private static void AddCalls(
        List<BotCommandUsage> usages,
        string command,
        long userId,
        string displayName,
        int count)
    {
        for (var i = 0; i < count; i++)
        {
            usages.Add(new BotCommandUsage
            {
                TelegramUserId = userId,
                DisplayName = displayName,
                Command = command,
                CalledAt = DateTimeOffset.FromUnixTimeSeconds(1_000 + usages.Count),
            });
        }
    }
}
