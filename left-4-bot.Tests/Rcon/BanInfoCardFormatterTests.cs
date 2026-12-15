using left_4_bot.Persistence;
using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class BanInfoCardFormatterTests
{
    [Theory]
    [InlineData("навсегда", "∞")]
    [InlineData("permanent", "∞")]
    [InlineData("Permanent", "∞")]
    [InlineData("30 min", "30 min")]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    public void FormatDurationForDisplay_MapsPermanentAndTrims(
        string? durationLabel,
        string? expected)
    {
        Assert.Equal(expected, BanInfoCardFormatter.FormatDurationForDisplay(durationLabel));
    }

    [Fact]
    public void FormatHeaderHtml_IncludesNameDurationBanTimeAndOperator_OmitsSteamId()
    {
        var metadata = new BanMetadata
        {
            ClassicSteamId = "STEAM_1:0:1",
            Reason = "токсик",
            BannedByTelegramUserId = 42,
            BannedAt = new DateTimeOffset(2026, 12, 15, 14, 30, 0, TimeSpan.Zero),
        };

        var header = BanInfoCardFormatter.FormatHeaderHtml(
            "Alpha",
            "STEAM_1:0:1",
            "навсегда",
            metadata,
            bannedByHtml: "@moderator");

        Assert.DoesNotContain("Карточка бана", header, StringComparison.Ordinal);
        Assert.StartsWith("Игрок: ", header, StringComparison.Ordinal);
        Assert.Contains("Срок: ∞", header, StringComparison.Ordinal);
        Assert.Contains("Забанен: 15.12.2026 17:30 МСК", header, StringComparison.Ordinal);
        Assert.Contains("Кто забанил: @moderator", header, StringComparison.Ordinal);
        Assert.DoesNotContain("UTC", header, StringComparison.Ordinal);
        Assert.DoesNotContain("Steam ID", header, StringComparison.Ordinal);
        Assert.DoesNotContain("STEAM_1:0:1", header, StringComparison.Ordinal);
        Assert.DoesNotContain("Записан ботом", header, StringComparison.Ordinal);
        Assert.Contains("Причина: токсик", header, StringComparison.Ordinal);
        Assert.Contains("steamcommunity.com/profiles/", header, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatHeaderHtml_WithoutMetadata_OmitsBanTimeAndOperator()
    {
        var header = BanInfoCardFormatter.FormatHeaderHtml(
            "Beta",
            "STEAM_1:0:2",
            "навсегда",
            metadata: null);

        Assert.Contains("Срок: ∞", header, StringComparison.Ordinal);
        Assert.DoesNotContain("Забанен:", header, StringComparison.Ordinal);
        Assert.DoesNotContain("Кто забанил", header, StringComparison.Ordinal);
        Assert.DoesNotContain("Steam ID", header, StringComparison.Ordinal);
        Assert.Contains("Причина: не указана", header, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, "nick", "Name", null)]
    [InlineData(-1, "nick", "Name", null)]
    [InlineData(42, "moderator", "Ignored Name", "@moderator")]
    [InlineData(42, "@moderator", "Ignored Name", "@moderator")]
    public void FormatBannedByHtml_PrefersUsernameOverDisplayName(
        long telegramUserId,
        string? username,
        string? displayName,
        string? expected)
    {
        Assert.Equal(
            expected,
            BanInfoCardFormatter.FormatBannedByHtml(telegramUserId, username, displayName));
    }

    [Fact]
    public void FormatBannedByHtml_WithoutUsername_UsesDisplayNameLink()
    {
        var html = BanInfoCardFormatter.FormatBannedByHtml(
            99,
            telegramUsername: null,
            bannedByDisplayName: "Max Admin");
        Assert.Equal("<a href=\"tg://user?id=99\">Max Admin</a>", html);
    }

    [Fact]
    public void FormatBannedByHtml_WithoutUsernameOrDisplayName_UsesTelegramUserIdLink()
    {
        var html = BanInfoCardFormatter.FormatBannedByHtml(99, telegramUsername: null);
        Assert.Equal("<a href=\"tg://user?id=99\">99</a>", html);
    }

    [Fact]
    public void FormatBannedByHtml_EscapesDisplayNameHtml()
    {
        var html = BanInfoCardFormatter.FormatBannedByHtml(
            7,
            telegramUsername: null,
            bannedByDisplayName: "<b>x</b>");
        Assert.Equal("<a href=\"tg://user?id=7\">&lt;b&gt;x&lt;/b&gt;</a>", html);
    }

    [Fact]
    public void FormatReasonBody_UsesStoredReasonOrPlaceholder()
    {
        Assert.Equal(
            "полный текст",
            BanInfoCardFormatter.FormatReasonBody(new BanMetadata { Reason = "полный текст" }));
        Assert.Equal(
            "не указана",
            BanInfoCardFormatter.FormatReasonBody(new BanMetadata { Reason = null }));
        Assert.Equal(
            "не указана",
            BanInfoCardFormatter.FormatReasonBody(metadata: null));
    }

    [Fact]
    public void FormatHeaderHtml_EscapesReasonHtml()
    {
        var header = BanInfoCardFormatter.FormatHeaderHtml(
            "Alpha",
            "STEAM_1:0:1",
            "навсегда",
            new BanMetadata { Reason = "<b>x</b>" });

        Assert.Contains("Причина: &lt;b&gt;x&lt;/b&gt;", header, StringComparison.Ordinal);
    }
}
