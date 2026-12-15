using left_4_bot.Persistence;
using left_4_bot.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace left_4_bot.Tests.Persistence;

public sealed class BanMetadataServiceTests
{
    [Fact]
    public async Task UpsertAsync_InsertsAndReplacesRow()
    {
        using var db = new SqliteTestDb();
        var service = CreateService(db);

        Assert.True(await service.UpsertAsync(
            "STEAM_0:0:1",
            "  toxic  ",
            bannedByTelegramUserId: 42,
            bannedByDisplayName: "  Max Admin  ",
            CancellationToken.None));

        await using (var context = await db.Factory.CreateDbContextAsync())
        {
            var row = Assert.Single(await context.BanMetadata.ToListAsync());
            Assert.Equal("STEAM_1:0:1", row.ClassicSteamId);
            Assert.Equal("toxic", row.Reason);
            Assert.Equal(42, row.BannedByTelegramUserId);
            Assert.Equal("Max Admin", row.BannedByDisplayName);
        }

        Assert.True(await service.UpsertAsync(
            "STEAM_1:0:1",
            reason: null,
            bannedByTelegramUserId: 99,
            bannedByDisplayName: null,
            CancellationToken.None));

        await using (var context = await db.Factory.CreateDbContextAsync())
        {
            var row = Assert.Single(await context.BanMetadata.ToListAsync());
            Assert.Null(row.Reason);
            Assert.Equal(99, row.BannedByTelegramUserId);
            Assert.Null(row.BannedByDisplayName);
        }
    }

    [Fact]
    public async Task UpsertAsync_TruncatesDisplayNameTo128()
    {
        using var db = new SqliteTestDb();
        var service = CreateService(db);
        var longName = new string('A', 200);

        Assert.True(await service.UpsertAsync(
            "STEAM_1:0:1",
            reason: null,
            bannedByTelegramUserId: 1,
            bannedByDisplayName: longName,
            CancellationToken.None));

        await using var context = await db.Factory.CreateDbContextAsync();
        var row = Assert.Single(await context.BanMetadata.ToListAsync());
        Assert.Equal(new string('A', 128), row.BannedByDisplayName);
    }

    [Fact]
    public async Task DeleteAsync_RemovesExistingRow_AndIsIdempotentWhenMissing()
    {
        using var db = new SqliteTestDb();
        var service = CreateService(db);

        Assert.True(await service.UpsertAsync(
            "STEAM_1:0:7",
            "reason",
            bannedByTelegramUserId: 1,
            bannedByDisplayName: "Admin",
            CancellationToken.None));

        Assert.True(await service.DeleteAsync("STEAM_1:0:7", CancellationToken.None));
        Assert.True(await service.DeleteAsync("STEAM_1:0:7", CancellationToken.None));

        await using var context = await db.Factory.CreateDbContextAsync();
        Assert.Empty(await context.BanMetadata.ToListAsync());
    }

    [Fact]
    public async Task GetBySteamIdsAsync_ReturnsOnlyRequestedCanonicalIds()
    {
        using var db = new SqliteTestDb();
        var service = CreateService(db);

        await service.UpsertAsync("STEAM_1:0:1", "a", 1, "One", CancellationToken.None);
        await service.UpsertAsync("STEAM_1:0:2", "b", 2, "Two", CancellationToken.None);
        await service.UpsertAsync("STEAM_1:0:3", "c", 3, "Three", CancellationToken.None);

        var map = await service.GetBySteamIdsAsync(
            ["STEAM_0:0:2", "STEAM_1:0:9", "STEAM_1:0:1"],
            CancellationToken.None);

        Assert.Equal(2, map.Count);
        Assert.Equal("a", map["STEAM_1:0:1"].Reason);
        Assert.Equal("b", map["STEAM_1:0:2"].Reason);
        Assert.False(map.ContainsKey("STEAM_1:0:3"));
    }

    [Fact]
    public async Task UpsertAsync_EnforcesUniqueSteamId()
    {
        using var db = new SqliteTestDb();
        var service = CreateService(db);

        await service.UpsertAsync("STEAM_1:1:5", "first", 1, "First", CancellationToken.None);
        await service.UpsertAsync("STEAM_0:1:5", "second", 2, "Second", CancellationToken.None);

        await using var context = await db.Factory.CreateDbContextAsync();
        var rows = await context.BanMetadata.ToListAsync();
        Assert.Single(rows);
        Assert.Equal("STEAM_1:1:5", rows[0].ClassicSteamId);
        Assert.Equal("second", rows[0].Reason);
        Assert.Equal("Second", rows[0].BannedByDisplayName);
    }

    private static BanMetadataService CreateService(SqliteTestDb db) =>
        new(db.Factory, NullLogger<BanMetadataService>.Instance);
}
