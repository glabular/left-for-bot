using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class KickSelectionStoreTests
{
    [Fact]
    public void TryClaim_UsesLatestListPerChat_WithoutReply()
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
            store.TryClaim(11, 1, out _, out var otherChat, out var missingError));
        Assert.Equal(KickListLookupStatus.Missing, otherChat);
        Assert.Contains("/kick", missingError, StringComparison.Ordinal);

        Assert.True(
            store.TryClaim(10, 2, out var entry, out var found, out _));
        Assert.Equal(KickListLookupStatus.Found, found);
        Assert.Equal("STEAM_1:0:2", entry!.ClassicSteamId);
        Assert.Equal("Beta", entry.DisplayName);
    }

    [Fact]
    public void TryClaim_ConsumesSnapshot_SecondClaimIsAlreadyUsed()
    {
        var store = new KickSelectionStore();
        store.SetEntries(
            10,
            new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:1", "Alpha"),
            });

        Assert.True(store.TryClaim(10, 1, out _, out _, out _));
        Assert.False(
            store.TryClaim(10, 1, out _, out var used, out var error));
        Assert.Equal(KickListLookupStatus.AlreadyUsed, used);
        Assert.Contains("использован", error, StringComparison.OrdinalIgnoreCase);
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

        Assert.True(store.TryClaim(10, 1, out var entry, out _, out _));
        Assert.Equal("STEAM_1:0:9", entry!.ClassicSteamId);
    }

    [Fact]
    public void TryClaim_ExpiresAfterTtl()
    {
        var time = new FakeTimeProvider(DateTimeOffset.Parse("2026-01-01T12:00:00Z"));
        var store = new KickSelectionStore(time);
        store.SetEntries(
            10,
            new Dictionary<int, KickSelectionEntry>
            {
                [1] = new KickSelectionEntry("STEAM_1:0:1", "Alpha"),
            });

        time.Advance(KickSelectionStore.SelectionTtl + TimeSpan.FromSeconds(1));

        Assert.False(
            store.TryClaim(10, 1, out _, out var expired, out _));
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
