using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class KickInlineKeyboardFactoryTests
{
    [Fact]
    public void Create_UsesFiveButtonsPerRow_AndCallbackData()
    {
        var keyboard = KickInlineKeyboardFactory.Create("abc123", playerCount: 7);

        Assert.Equal(2, keyboard.InlineKeyboard.Count());
        Assert.Equal(5, keyboard.InlineKeyboard.First().Count());
        Assert.Equal(2, keyboard.InlineKeyboard.Last().Count());

        var first = keyboard.InlineKeyboard.First().First();
        Assert.Equal(KickInlineKeyboardFactory.FormatNumberLabel(1), first.Text);
        Assert.Equal(KickCallbackData.Format("abc123", 1), first.CallbackData);
    }

    [Fact]
    public void Create_UsesCheckmark_ForKickedNumbers()
    {
        var keyboard = KickInlineKeyboardFactory.Create(
            "abc123",
            playerCount: 3,
            kickedOneBasedNumbers: new HashSet<int> { 2 });

        var buttons = keyboard.InlineKeyboard.Single().ToList();
        Assert.Equal(KickInlineKeyboardFactory.FormatNumberLabel(1), buttons[0].Text);
        Assert.Equal("✅", buttons[1].Text);
        Assert.Equal(KickCallbackData.Format("abc123", 2), buttons[1].CallbackData);
        Assert.Equal(KickInlineKeyboardFactory.FormatNumberLabel(3), buttons[2].Text);
    }

    [Theory]
    [InlineData(1, "1️⃣")]
    [InlineData(10, "🔟")]
    [InlineData(11, "1️⃣1️⃣")]
    public void FormatNumberLabel_UsesKeycapDigits(int number, string expected)
    {
        Assert.Equal(expected, KickInlineKeyboardFactory.FormatNumberLabel(number));
    }
}
