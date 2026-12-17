using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class ServerBanDurationClassifierTests
{
    [Theory]
    [InlineData(null, ServerBanDurationKind.Unknown)]
    [InlineData("", ServerBanDurationKind.Unknown)]
    [InlineData("   ", ServerBanDurationKind.Unknown)]
    [InlineData("weird", ServerBanDurationKind.Unknown)]
    [InlineData("навсегда", ServerBanDurationKind.Permanent)]
    [InlineData("permanent", ServerBanDurationKind.Permanent)]
    [InlineData("Permanent", ServerBanDurationKind.Permanent)]
    [InlineData("1.000 min", ServerBanDurationKind.Temporary)]
    [InlineData("60.000 min", ServerBanDurationKind.Temporary)]
    [InlineData("45.0 min", ServerBanDurationKind.Temporary)]
    public void Classify_MapsKnownLabels(string? label, ServerBanDurationKind expected)
    {
        Assert.Equal(expected, ServerBanDurationClassifier.Classify(label));
    }
}
