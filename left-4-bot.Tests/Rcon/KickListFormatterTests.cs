using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class KickListFormatterTests
{
    [Fact]
    public void FormatRoster_UsesApprovedCopyAndNumbers()
    {
        var html = KickListFormatter.FormatRoster(
        [
            new KickSelectionEntry("STEAM_1:0:48120391", "ToxicDuck"),
            new KickSelectionEntry("STEAM_1:1:90211457", "noob_slayer"),
        ]);

        Assert.Contains("Игроки на сервере, которых можно кикнуть:", html, StringComparison.Ordinal);
        Assert.Contains("steamcommunity.com/profiles/", html, StringComparison.Ordinal);
        Assert.Contains(">ToxicDuck</a>", html, StringComparison.Ordinal);
        Assert.Contains(">noob_slayer</a>", html, StringComparison.Ordinal);
        Assert.Contains("Нажмите кнопку с номером игрока.", html, StringComparison.Ordinal);
        Assert.Contains("Список актуален 1 минуту.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Использование: /kick N", html, StringComparison.Ordinal);
        Assert.DoesNotContain(" — STEAM_", html, StringComparison.Ordinal);
        Assert.DoesNotContain("STEAM_1:0:48120391", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ответь reply", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Кик + бан", html, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatRoster_StrikesOnlyKickedRows()
    {
        var html = KickListFormatter.FormatRoster(
            [
                new KickSelectionEntry("STEAM_1:0:48120391", "ToxicDuck"),
                new KickSelectionEntry("STEAM_1:1:90211457", "noob_slayer"),
            ],
            kickedOneBasedNumbers: new HashSet<int> { 1 });

        Assert.Contains("<s>1. ", html, StringComparison.Ordinal);
        Assert.Contains(">ToxicDuck</a></s>", html, StringComparison.Ordinal);
        Assert.Contains("2. ", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<s>2.", html, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatSuccess_UsesClickableNameWithoutRawSteamLine()
    {
        var html = KickListFormatter.FormatSuccess("ToxicDuck", "STEAM_1:0:48120391");

        Assert.StartsWith("Кикнут:", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Готово.", html, StringComparison.Ordinal);
        Assert.Contains("steamcommunity.com/profiles/", html, StringComparison.Ordinal);
        Assert.Contains(">ToxicDuck</a>", html, StringComparison.Ordinal);
        Assert.Contains("Бан: 1 минута", html, StringComparison.Ordinal);
        Assert.EndsWith(
            "Можно выбрать другого игрока из этого же списка.",
            html,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Steam ID:", html, StringComparison.Ordinal);
        Assert.DoesNotContain("STEAM_1:0:48120391", html, StringComparison.Ordinal);
        Assert.DoesNotContain("/kick N", html, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatSuccess_PutsTipAfterRconDetail()
    {
        var html = KickListFormatter.FormatSuccess(
            "ToxicDuck",
            "STEAM_1:0:48120391",
            "Dropped ToxicDuck from server (Kicked and banned)");

        Assert.Contains(
            "Dropped ToxicDuck from server (Kicked and banned)",
            html,
            StringComparison.Ordinal);
        Assert.EndsWith(
            "Можно выбрать другого игрока из этого же списка.",
            html,
            StringComparison.Ordinal);
        Assert.True(
            html.IndexOf("Dropped ToxicDuck", StringComparison.Ordinal)
            < html.IndexOf("Бан: 1 минута", StringComparison.Ordinal));
        Assert.True(
            html.IndexOf("Бан: 1 минута", StringComparison.Ordinal)
            < html.IndexOf("Можно выбрать другого", StringComparison.Ordinal));
    }

    [Fact]
    public void FormatAlreadyKicked_UsesClickableName()
    {
        var html = KickListFormatter.FormatAlreadyKicked("ToxicDuck", "STEAM_1:0:48120391");

        Assert.StartsWith("Игрок ", html, StringComparison.Ordinal);
        Assert.EndsWith(" уже кикнут.", html, StringComparison.Ordinal);
        Assert.Contains(">ToxicDuck</a>", html, StringComparison.Ordinal);
        Assert.Contains("steamcommunity.com/profiles/", html, StringComparison.Ordinal);
        Assert.DoesNotContain("STEAM_1:0:48120391", html, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatListExpiredRefresh_MatchesApprovedCopy()
    {
        Assert.Equal(
            "Список устарел.\nЗапрашиваю новый.",
            KickListFormatter.FormatListExpiredRefresh());
    }

    [Fact]
    public void FormatListUnavailable_MatchesApprovedCopy()
    {
        Assert.Equal(
            "Список больше недоступен. Отправьте /kick, чтобы получить новый.",
            KickListFormatter.FormatListUnavailable());
    }
}
