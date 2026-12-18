using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class KickSelectionStoreTests
{
    [Fact]
    public void TryBegin_UsesLatestListPerChat_WithoutReply()
    {
        var store = new KickSelectionStore();
        store.SetEntries(
            chatId: 10,
            entriesByNumber: new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:1", "Alpha"),
                [2] = new KickSelectionEntry("STEAM_1:0:2", "Beta"),
            });

        Assert.False(
            store.TryBegin(11, 1, out _, out var otherChat, out var missingError));
        Assert.Equal(KickListLookupStatus.Missing, otherChat);
        Assert.Contains("/kick", missingError, StringComparison.Ordinal);

        Assert.True(
            store.TryBegin(10, 2, out var entry, out var found, out _));
        Assert.Equal(KickListLookupStatus.Found, found);
        Assert.Equal("STEAM_1:0:2", entry!.ClassicSteamId);
        Assert.Equal("Beta", entry.DisplayName);
    }

    [Fact]
    public void TryBegin_AllowsSecondPlayer_AfterFirstCompletes()
    {
        var store = new KickSelectionStore();
        store.SetEntries(
            10,
            new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:1", "Alpha"),
                [2] = new KickSelectionEntry("STEAM_1:0:2", "Beta"),
            });

        Assert.True(store.TryBegin(10, 1, out _, out _, out _));
        store.Complete(10, 1);

        Assert.True(
            store.TryBegin(10, 2, out var entry, out var found, out _));
        Assert.Equal(KickListLookupStatus.Found, found);
        Assert.Equal("STEAM_1:0:2", entry!.ClassicSteamId);
    }

    [Fact]
    public void TryBegin_ReportsAlreadyKicked_ForCompletedEntry()
    {
        var store = new KickSelectionStore();
        store.SetEntries(
            10,
            new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:1", "Alpha"),
            });

        Assert.True(store.TryBegin(10, 1, out _, out _, out _));
        store.Complete(10, 1);

        Assert.False(
            store.TryBegin(10, 1, out var entry, out var status, out _));
        Assert.Equal(KickListLookupStatus.AlreadyKicked, status);
        Assert.Equal("STEAM_1:0:1", entry!.ClassicSteamId);
        Assert.Equal("Alpha", entry.DisplayName);
    }

    [Fact]
    public void TryBegin_ReportsInProgress_UntilReleased()
    {
        var store = new KickSelectionStore();
        store.SetEntries(
            10,
            new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:1", "Alpha"),
            });

        Assert.True(store.TryBegin(10, 1, out _, out _, out _));
        Assert.False(
            store.TryBegin(10, 1, out _, out var inProgress, out var error));
        Assert.Equal(KickListLookupStatus.InProgress, inProgress);
        Assert.Contains("уже выполняется", error, StringComparison.OrdinalIgnoreCase);

        store.Release(10, 1);

        Assert.True(
            store.TryBegin(10, 1, out var entry, out var found, out _));
        Assert.Equal(KickListLookupStatus.Found, found);
        Assert.Equal("STEAM_1:0:1", entry!.ClassicSteamId);
    }

    [Fact]
    public void SetEntries_ReplacesPreviousSnapshotInSameChat()
    {
        var store = new KickSelectionStore();
        store.SetEntries(
            10,
            new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:1", "Old"),
            });
        store.SetEntries(
            10,
            new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:9", "New"),
            });

        Assert.True(store.TryBegin(10, 1, out var entry, out _, out _));
        Assert.Equal("STEAM_1:0:9", entry!.ClassicSteamId);
    }

    [Fact]
    public void TryBegin_ExpiresAtExactTtl()
    {
        var time = new FakeTimeProvider(DateTimeOffset.Parse("2026-01-01T12:00:00Z"));
        var store = new KickSelectionStore(time);
        store.SetEntries(
            10,
            new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:1", "Alpha"),
            });

        time.Advance(KickSelectionStore.SelectionTtl - TimeSpan.FromMilliseconds(1));
        Assert.True(store.TryBegin(10, 1, out _, out var stillValid, out _));
        Assert.Equal(KickListLookupStatus.Found, stillValid);
        store.Release(10, 1);

        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.False(
            store.TryBegin(10, 1, out _, out var expired, out _));
        Assert.Equal(KickListLookupStatus.Expired, expired);
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public FakeTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow += delta;
    }
}
