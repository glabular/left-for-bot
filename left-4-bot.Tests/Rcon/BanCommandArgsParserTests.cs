using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class BanCommandArgsParserTests
{
    [Theory]
    [InlineData("5", "5", null)]
    [InlineData("5 токсик", "5", "токсик")]
    [InlineData("5  токсик  ", "5", "токсик")]
    [InlineData("STEAM_1:0:1", "STEAM_1:0:1", null)]
    [InlineData("STEAM_1:0:1 reason with spaces", "STEAM_1:0:1", "reason with spaces")]
    [InlineData("76561198014791253 ff + toxic", "76561198014791253", "ff + toxic")]
    public void TrySplitTargetAndReason_SplitsFirstTokenAndRemainder(
        string args,
        string expectedTarget,
        string? expectedReason)
    {
        Assert.True(BanCommandArgsParser.TrySplitTargetAndReason(args, out var target, out var reason));
        Assert.Equal(expectedTarget, target);
        Assert.Equal(expectedReason, reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TrySplitTargetAndReason_Blank_ReturnsFalse(string args)
    {
        Assert.False(BanCommandArgsParser.TrySplitTargetAndReason(args, out var target, out var reason));
        Assert.Equal(string.Empty, target);
        Assert.Null(reason);
    }

    [Fact]
    public void TrySplitTargetAndReason_TargetOnlyTrailingWhitespace_ReasonNull()
    {
        Assert.True(BanCommandArgsParser.TrySplitTargetAndReason("12   ", out var target, out var reason));
        Assert.Equal("12", target);
        Assert.Null(reason);
    }
}
