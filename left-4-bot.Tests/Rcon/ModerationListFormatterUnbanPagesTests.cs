using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class ModerationListFormatterUnbanPagesTests
{
    [Fact]
    public void FormatUnbanEntryPages_SinglePage_ContainsAllNumbersAndOneShotHint()
    {
        var pages = ModerationListFormatter.FormatUnbanEntryPages(
        [
            new UnbanSelectionEntry("STEAM_1:0:1", "Alpha", "навсегда"),
            new UnbanSelectionEntry("STEAM_1:0:2", "Beta", "навсегда"),
        ]);

        Assert.Single(pages);
        Assert.Contains("1. ", pages[0].HtmlText, StringComparison.Ordinal);
        Assert.Contains("2. ", pages[0].HtmlText, StringComparison.Ordinal);
        Assert.Contains("[∞]", pages[0].HtmlText, StringComparison.Ordinal);
        Assert.Contains("/unban N", pages[0].HtmlText, StringComparison.Ordinal);
        Assert.Contains("Подробная карточка:", pages[0].HtmlText, StringComparison.Ordinal);
        Assert.Contains("/unban info N", pages[0].HtmlText, StringComparison.Ordinal);
        Assert.Contains("Снять бан:", pages[0].HtmlText, StringComparison.Ordinal);
        Assert.Contains("запросить снова", pages[0].HtmlText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Ответьте на это сообщение", pages[0].HtmlText, StringComparison.Ordinal);
        Assert.Equal(2, pages[0].SelectableEntries.Count);
        Assert.Equal("STEAM_1:0:1", pages[0].SelectableEntries[1].ClassicSteamId);
        Assert.Equal("STEAM_1:0:2", pages[0].SelectableEntries[2].ClassicSteamId);
    }

    [Fact]
    public void FormatUnbanEntryPages_FormatB_ShowsDurationAndReasonPreview()
    {
        var longReason = new string('x', BanReasonPreview.MaxVisibleLength + 10);
        var pages = ModerationListFormatter.FormatUnbanEntryPages(
        [
            new UnbanSelectionEntry("STEAM_1:0:1", "Alpha", "навсегда", "токсик"),
            new UnbanSelectionEntry("STEAM_1:0:2", "Beta", "30 min", longReason),
            new UnbanSelectionEntry("STEAM_1:0:3", "Gamma", "навсегда"),
        ]);

        Assert.Single(pages);
        var html = pages[0].HtmlText;
        Assert.Contains("[∞] — токсик", html, StringComparison.Ordinal);
        Assert.Contains("[30 min] — ", html, StringComparison.Ordinal);
        Assert.Contains("…", html, StringComparison.Ordinal);
        Assert.DoesNotContain(longReason, html, StringComparison.Ordinal);
        Assert.Contains("3. ", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Gamma</a> —", html, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatUnbanEntryPages_SplitsIntoMultiplePages_PreservesGlobalNumbers()
    {
        var entries = Enumerable.Range(1, 80)
            .Select(i => new UnbanSelectionEntry(
                $"STEAM_1:0:{i}",
                new string('N', 40) + i,
                "навсегда"))
            .ToList();

        var pages = ModerationListFormatter.FormatUnbanEntryPages(entries);

        Assert.True(pages.Count >= 2, "Expected the list to split across Telegram pages.");

        var allNumbers = pages.SelectMany(p => p.SelectableEntries.Keys).OrderBy(n => n).ToList();
        Assert.Equal(Enumerable.Range(1, allNumbers.Count), allNumbers);

        foreach (var page in pages)
        {
            Assert.True(page.HtmlText.Length <= 4096);
            Assert.Contains("запросить снова", page.HtmlText, StringComparison.OrdinalIgnoreCase);
            foreach (var number in page.SelectableEntries.Keys)
            {
                Assert.Contains(
                    number.ToString(System.Globalization.CultureInfo.InvariantCulture) + ". ",
                    page.HtmlText,
                    StringComparison.Ordinal);
            }
        }
    }
}
