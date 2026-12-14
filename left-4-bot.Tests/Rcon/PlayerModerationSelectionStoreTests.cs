using left_4_bot.Rcon;
using left_4_bot.ServerLogs;

namespace left_4_bot.Tests.Rcon;

public sealed class PlayerModerationSelectionStoreTests
{
    [Fact]
    public void TryGetBanCandidate_RequiresPriorList_AndOneBasedIndex()
    {
        var store = new PlayerModerationSelectionStore();

        Assert.False(store.TryGetBanCandidate(1, out _, out var missingListError));
        Assert.Contains("/ban", missingListError, StringComparison.Ordinal);

        store.SetBanCandidates(
        [
            new RecentPlayerEntry("A", "STEAM_1:0:1"),
            new RecentPlayerEntry("B", "STEAM_1:0:2"),
        ]);

        Assert.False(store.TryGetBanCandidate(0, out _, out var zeroError));
        Assert.Contains("от 1", zeroError, StringComparison.OrdinalIgnoreCase);

        Assert.False(store.TryGetBanCandidate(3, out _, out var rangeError));
        Assert.Contains("Номера 3 нет в списке", rangeError, StringComparison.Ordinal);
        Assert.Contains("посмотреть список", rangeError, StringComparison.Ordinal);

        Assert.True(store.TryGetBanCandidate(2, out var entry, out _));
        Assert.Equal("B", entry!.Name);
        Assert.Equal("STEAM_1:0:2", entry.ClassicSteamId);
    }

    [Fact]
    public void TryGetUnbanEntry_UsesOneListPerChat_WithoutMessageId()
    {
        var store = new PlayerModerationSelectionStore();

        Assert.False(store.TryGetUnbanEntry(10, 1, out _, out var missingStatus, out var missingError));
        Assert.Equal(UnbanListLookupStatus.Missing, missingStatus);
        Assert.Contains("Списка банов ещё нет", missingError, StringComparison.OrdinalIgnoreCase);

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:9", "Nick", "навсегда"),
            });

        Assert.True(store.TryGetUnbanEntry(10, 1, out var entry, out var foundStatus, out _));
        Assert.Equal(UnbanListLookupStatus.Found, foundStatus);
        Assert.Equal("STEAM_1:0:9", entry!.ClassicSteamId);
        Assert.Equal("Nick", entry.DisplayName);

        Assert.False(store.TryGetUnbanEntry(11, 1, out _, out var otherChatStatus, out _));
        Assert.Equal(UnbanListLookupStatus.Missing, otherChatStatus);
    }

    [Fact]
    public void SetUnbanEntries_ReplacesPreviousSnapshotInSameChat()
    {
        var store = new PlayerModerationSelectionStore();

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:1", "OldOne", "навсегда"),
            });

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:2", "NewOne", "навсегда"),
                [2] = new UnbanSelectionEntry("STEAM_1:0:3", "AlsoNew", "навсегда"),
            });

        Assert.True(store.TryGetUnbanEntry(10, 1, out var entry, out _, out _));
        Assert.Equal("STEAM_1:0:2", entry!.ClassicSteamId);
        Assert.True(store.TryGetUnbanEntry(10, 2, out var second, out _, out _));
        Assert.Equal("STEAM_1:0:3", second!.ClassicSteamId);
        Assert.Equal(1, store.ActiveUnbanListCount);
    }

    [Fact]
    public void ConsumeUnbanList_MakesNextLookupAlreadyUsed()
    {
        var store = new PlayerModerationSelectionStore();

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:1", "A", "навсегда"),
                [2] = new UnbanSelectionEntry("STEAM_1:0:2", "B", "навсегда"),
            });

        Assert.True(store.TryGetUnbanEntry(10, 1, out var first, out _, out _));
        Assert.Equal("STEAM_1:0:1", first!.ClassicSteamId);

        store.ConsumeUnbanList(10);

        Assert.False(store.TryGetUnbanEntry(10, 2, out _, out var status, out var error));
        Assert.Equal(UnbanListLookupStatus.AlreadyUsed, status);
        Assert.Contains("уже использован", error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, store.ActiveUnbanListCount);
    }

    [Fact]
    public void InvalidIndex_DoesNotConsumeList()
    {
        var store = new PlayerModerationSelectionStore();

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:1", "A", "навсегда"),
            });

        Assert.False(store.TryGetUnbanEntry(10, 9, out _, out var status, out var error));
        Assert.Equal(UnbanListLookupStatus.InvalidIndex, status);
        Assert.Contains("Номера 9 нет", error, StringComparison.Ordinal);

        Assert.True(store.TryGetUnbanEntry(10, 1, out var entry, out var foundStatus, out _));
        Assert.Equal(UnbanListLookupStatus.Found, foundStatus);
        Assert.Equal("STEAM_1:0:1", entry!.ClassicSteamId);
    }

    [Fact]
    public void MultiPageNumbers_AreStoredInOneChatSnapshot()
    {
        var store = new PlayerModerationSelectionStore();

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:1", "A", "навсегда"),
                [2] = new UnbanSelectionEntry("STEAM_1:0:2", "B", "навсегда"),
                [3] = new UnbanSelectionEntry("STEAM_1:0:3", "C", "навсегда"),
            });

        Assert.True(store.TryGetUnbanEntry(10, 3, out var entry, out _, out _));
        Assert.Equal("STEAM_1:0:3", entry!.ClassicSteamId);
    }

    [Fact]
    public void TryGetBanCandidate_ExpiresAfterTtl()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 8, 8, 12, 0, 0, TimeSpan.Zero));
        var store = new PlayerModerationSelectionStore(time);

        store.SetBanCandidates([new RecentPlayerEntry("A", "STEAM_1:0:1")]);

        time.UtcNowValue = time.UtcNowValue.Add(PlayerModerationSelectionStore.SelectionTtl);
        Assert.True(store.TryGetBanCandidate(1, out var stillValid, out _));
        Assert.Equal("A", stillValid!.Name);

        time.UtcNowValue = time.UtcNowValue.AddSeconds(1);
        Assert.False(store.TryGetBanCandidate(1, out _, out var expiredError));
        Assert.Contains("/ban", expiredError, StringComparison.Ordinal);
        Assert.Contains("без параметров", expiredError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryGetUnbanEntry_ExpiresAfterTtl()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 8, 8, 12, 0, 0, TimeSpan.Zero));
        var store = new PlayerModerationSelectionStore(time);

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:9", "Nick", "навсегда"),
            });

        time.UtcNowValue = time.UtcNowValue.AddMinutes(11);
        Assert.False(store.TryGetUnbanEntry(10, 1, out _, out var status, out var expiredError));
        Assert.Equal(UnbanListLookupStatus.Expired, status);
        Assert.Contains("устарел", expiredError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, store.ActiveUnbanListCount);
    }

    [Fact]
    public void SetUnbanEntries_AfterConsume_RestoresActiveList()
    {
        var store = new PlayerModerationSelectionStore();

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:1", "A", "навсегда"),
            });
        store.ConsumeUnbanList(10);

        store.SetUnbanEntries(
            10,
            new Dictionary<int, UnbanSelectionEntry>
            {
                [1] = new UnbanSelectionEntry("STEAM_1:0:2", "B", "навсегда"),
            });

        Assert.True(store.TryGetUnbanEntry(10, 1, out var entry, out var status, out _));
        Assert.Equal(UnbanListLookupStatus.Found, status);
        Assert.Equal("STEAM_1:0:2", entry!.ClassicSteamId);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        public ManualTimeProvider(DateTimeOffset utcNow) => UtcNowValue = utcNow;

        public DateTimeOffset UtcNowValue { get; set; }

        public override DateTimeOffset GetUtcNow() => UtcNowValue;
    }
}
