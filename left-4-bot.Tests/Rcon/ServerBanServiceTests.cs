using left_4_bot.Rcon;
using Microsoft.Extensions.Logging.Abstractions;

namespace left_4_bot.Tests.Rcon;

public sealed class ServerBanServiceTests
{
    [Fact]
    public async Task UnbanBySteamIdAsync_SendsRemoveidWithRawSteamId_NotSlot()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(
            true,
            """
            Banid  #      userid
                 7 STEAM_0:1:11111111 : permanent
                 3 STEAM_1:0:22222222 : permanent
            """);
        rcon.Enqueue(true, "Removing ban...");
        rcon.Enqueue(
            true,
            """
            Banid  #      userid
                 3 STEAM_1:0:22222222 : permanent
            """);
        rcon.Enqueue(true, "Wrote banned_user.cfg");

        var service = CreateService(rcon);
        var result = await service.UnbanBySteamIdAsync("STEAM_1:1:11111111", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ServerBanPersistStatus.WriteCommandSucceeded, result.PersistStatus);
        Assert.Equal(
            ["listid", "removeid STEAM_0:1:11111111", "listid", "writeid"],
            rcon.Commands);
        Assert.DoesNotContain(rcon.Commands, c => c.StartsWith("removeid 7", StringComparison.Ordinal));
        Assert.DoesNotContain(rcon.Commands, c => c == "removeid 7");
    }

    [Fact]
    public async Task UnbanBySteamIdAsync_WhenTargetMissing_DoesNotSendRemoveid()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(
            true,
            """
            Banid  #      userid
                 1 STEAM_1:0:22222222 : permanent
            """);

        var service = CreateService(rcon);
        var result = await service.UnbanBySteamIdAsync("STEAM_1:1:11111111", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("не в бане", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["listid"], rcon.Commands);
    }

    [Fact]
    public async Task UnbanBySteamIdAsync_WhenStillPresentAfterRemove_DoesNotWriteid()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");
        rcon.Enqueue(true, "ok");
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");

        var service = CreateService(rcon);
        var result = await service.UnbanBySteamIdAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("всё ещё есть", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["listid", "removeid STEAM_1:0:1", "listid"], rcon.Commands);
    }

    [Fact]
    public async Task UnbanBySteamIdAsync_WhenListidUnreliableAfterRemove_DoesNotClaimSuccess()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");
        rcon.Enqueue(true, "ok");
        rcon.Enqueue(true, "");

        var service = CreateService(rcon);
        var result = await service.UnbanBySteamIdAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("подтвердить", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
    }

    [Fact]
    public async Task UnbanBySteamIdAsync_WhenWriteidFails_ReportsPersistFailure()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");
        rcon.Enqueue(true, "ok");
        rcon.Enqueue(true, "UserID list empty.");
        rcon.Enqueue(false, "write failed");

        var service = CreateService(rcon);
        var result = await service.UnbanBySteamIdAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ServerBanPersistStatus.WriteCommandFailed, result.PersistStatus);
        Assert.Contains("writeid", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BanAsync_SendsBanidZero_AndRequiresPermanentListid()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "UserID list empty.");
        rcon.Enqueue(true, "Banid added.");
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");
        rcon.Enqueue(true, "Wrote banned_user.cfg");

        var service = CreateService(rcon);
        var result = await service.BanAsync("STEAM_0:0:1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ServerBanPersistStatus.WriteCommandSucceeded, result.PersistStatus);
        Assert.Equal(
            ["listid", "banid 0 STEAM_1:0:1 kick", "listid", "writeid"],
            rcon.Commands);
    }

    [Fact]
    public async Task BanAsync_WhenListidShowsTimedBan_DoesNotClaimPermanentSuccess()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "UserID list empty.");
        rcon.Enqueue(true, "Banid added.");
        rcon.Enqueue(true, "0 STEAM_1:0:1 : 60.000 min");

        var service = CreateService(rcon);
        var result = await service.BanAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("permanent", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
    }

    [Fact]
    public async Task BanAsync_WhenAlreadyInListid_DoesNotSendBanid()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");

        var service = CreateService(rcon);
        var result = await service.BanAsync("STEAM_0:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("уже в бане", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["listid"], rcon.Commands);
        Assert.DoesNotContain(rcon.Commands, c => c.StartsWith("banid", StringComparison.Ordinal));
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
    }

    [Fact]
    public async Task BanAsync_WhenReplyLooksAlreadyBannedButListidMissing_DoesNotClaimAlreadyBanned()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "UserID list empty.");
        rcon.Enqueue(true, "Player already banned / уже в списке.");
        rcon.Enqueue(true, "UserID list empty.");

        var service = CreateService(rcon);
        var result = await service.BanAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("не подтверждён", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("уже в бане", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            ["listid", "banid 0 STEAM_1:0:1 kick", "listid"],
            rcon.Commands);
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
    }

    [Fact]
    public async Task BanAsync_WhenReplyLooksAlreadyBannedButListidConfirms_WritesId()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "UserID list empty.");
        rcon.Enqueue(true, "Player already banned / уже в списке.");
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");
        rcon.Enqueue(true, "Wrote banned_user.cfg");

        var service = CreateService(rcon);
        var result = await service.BanAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ServerBanPersistStatus.WriteCommandSucceeded, result.PersistStatus);
        Assert.Equal(
            ["listid", "banid 0 STEAM_1:0:1 kick", "listid", "writeid"],
            rcon.Commands);
    }

    [Fact]
    public async Task BanOneMinuteAsync_SendsBanidOne_WithoutWriteidOrRemoveid()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "UserID list empty.");
        rcon.Enqueue(true, "Banid added.");
        rcon.Enqueue(true, "0 STEAM_1:0:1 : 1.000 min");
        rcon.Enqueue(
            true,
            """
            hostname: Test
            players : 0 (18 max)
            # userid name uniqueid connected ping loss state rate
            #end
            """);

        var service = CreateService(rcon);
        var result = await service.BanOneMinuteAsync("STEAM_0:0:1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ServerBanPersistStatus.None, result.PersistStatus);
        Assert.Equal(
            ["listid", "banid 1 STEAM_1:0:1 kick", "listid", "status"],
            rcon.Commands);
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
        Assert.DoesNotContain(rcon.Commands, c => c == "writeip");
        Assert.DoesNotContain(rcon.Commands, c => c.StartsWith("removeid", StringComparison.Ordinal));
        Assert.DoesNotContain(rcon.Commands, c => c.StartsWith("removeip", StringComparison.Ordinal));
        Assert.DoesNotContain(rcon.Commands, c => c.Contains("Toxic", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BanOneMinuteAsync_WhenAlreadyBanned_DoesNotSendBanid()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");

        var service = CreateService(rcon);
        var result = await service.BanOneMinuteAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("уже в бане", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["listid"], rcon.Commands);
        Assert.DoesNotContain(rcon.Commands, c => c.StartsWith("banid", StringComparison.Ordinal));
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
    }

    [Fact]
    public async Task BanOneMinuteAsync_WhenListidShowsPermanent_DoesNotClaimTimedSuccess()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "UserID list empty.");
        rcon.Enqueue(true, "Banid added.");
        rcon.Enqueue(true, "0 STEAM_1:0:1 : permanent");

        var service = CreateService(rcon);
        var result = await service.BanOneMinuteAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("временн", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            ["listid", "banid 1 STEAM_1:0:1 kick", "listid"],
            rcon.Commands);
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
        Assert.DoesNotContain(rcon.Commands, c => c == "status");
    }

    [Fact]
    public async Task UnbanBySteamIdAsync_WhenTemporary_DoesNotSendRemoveid()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "0 STEAM_1:0:1 : 1.000 min");

        var service = CreateService(rcon);
        var result = await service.UnbanBySteamIdAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("временный", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["listid"], rcon.Commands);
        Assert.DoesNotContain(rcon.Commands, c => c.StartsWith("removeid", StringComparison.Ordinal));
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
    }

    [Fact]
    public async Task UnbanBySteamIdAsync_WhenDurationUnknown_DoesNotSendRemoveid()
    {
        var rcon = new RecordingRconExecutor();
        rcon.Enqueue(true, "0 STEAM_1:0:1");

        var service = CreateService(rcon);
        var result = await service.UnbanBySteamIdAsync("STEAM_1:0:1", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("неизвестен", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["listid"], rcon.Commands);
        Assert.DoesNotContain(rcon.Commands, c => c.StartsWith("removeid", StringComparison.Ordinal));
        Assert.DoesNotContain(rcon.Commands, c => c == "writeid");
    }

    private static ServerBanService CreateService(RecordingRconExecutor rcon) =>
        new(rcon, NullLogger<ServerBanService>.Instance);
}
