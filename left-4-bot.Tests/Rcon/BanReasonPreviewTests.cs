using System.Globalization;
using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class BanReasonPreviewTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Truncate_Blank_ReturnsNull(string? reason)
    {
        Assert.Null(BanReasonPreview.Truncate(reason));
    }

    [Fact]
    public void Truncate_CollapsesWhitespace()
    {
        Assert.Equal("a b c", BanReasonPreview.Truncate("a   b\n\tc"));
    }

    [Fact]
    public void Truncate_ShortReason_Unchanged()
    {
        const string reason = "короткая причина";
        Assert.Equal(reason, BanReasonPreview.Truncate(reason));
    }

    [Fact]
    public void Truncate_LongReason_FitsMaxVisibleLengthWithEllipsis()
    {
        var reason = new string('а', BanReasonPreview.MaxVisibleLength + 20);
        var preview = BanReasonPreview.Truncate(reason);

        Assert.NotNull(preview);
        Assert.Equal(BanReasonPreview.MaxVisibleLength, preview!.Length);
        Assert.EndsWith("…", preview, StringComparison.Ordinal);
        Assert.Equal(
            new string('а', BanReasonPreview.MaxVisibleLength - 1) + "…",
            preview);
    }

    [Fact]
    public void Truncate_DoesNotSplitEmojiTextElement()
    {
        var reason = string.Concat(Enumerable.Repeat("🙂", BanReasonPreview.MaxVisibleLength + 5));
        var preview = BanReasonPreview.Truncate(reason);

        Assert.NotNull(preview);
        Assert.EndsWith("…", preview, StringComparison.Ordinal);
        Assert.Equal(BanReasonPreview.MaxVisibleLength, new StringInfo(preview!).LengthInTextElements);
        Assert.Equal(
            string.Concat(Enumerable.Repeat("🙂", BanReasonPreview.MaxVisibleLength - 1)) + "…",
            preview);
    }
}
