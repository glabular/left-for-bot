using System.Text;
using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class KickCallbackDataTests
{
    [Fact]
    public void Format_And_TryParse_RoundTrip()
    {
        var payload = KickCallbackData.Format("deadbeefcafebabe", 12);

        Assert.True(KickCallbackData.TryParse(payload, out var listId, out var index));
        Assert.Equal("deadbeefcafebabe", listId);
        Assert.Equal(12, index);
        Assert.True(Encoding.UTF8.GetByteCount(payload) <= 64);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kick:v2:abc:1")]
    [InlineData("kick:v1:")]
    [InlineData("kick:v1:abc")]
    [InlineData("kick:v1::1")]
    [InlineData("kick:v1:abc:0")]
    [InlineData("kick:v1:abc:x")]
    public void TryParse_RejectsInvalidPayloads(string? payload)
    {
        Assert.False(KickCallbackData.TryParse(payload, out _, out _));
    }
}
