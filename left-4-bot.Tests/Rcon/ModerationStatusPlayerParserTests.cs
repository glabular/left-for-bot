using left_4_bot.Rcon;

namespace left_4_bot.Tests.Rcon;

public sealed class ModerationStatusPlayerParserTests
{
    [Fact]
    public void ParseDetailed_Blank_IsUnreliable()
    {
        var result = ModerationStatusPlayerParser.ParseDetailed("   ");

        Assert.False(result.IsReliable);
        Assert.Empty(result.Players);
    }

    [Fact]
    public void ParseDetailed_JunkWithoutStatusShape_IsUnreliable()
    {
        var result = ModerationStatusPlayerParser.ParseDetailed("rcon failure nonsense");

        Assert.False(result.IsReliable);
        Assert.Empty(result.Players);
    }

    [Fact]
    public void ParseDetailed_EmptyRosterWithHeader_IsReliableEmpty()
    {
        const string status =
            """
            hostname: Test Server
            map     : c1m1_hotel
            players : 0 (18 max)

            # userid name uniqueid connected ping loss state rate
            #end
            """;

        var result = ModerationStatusPlayerParser.ParseDetailed(status);

        Assert.True(result.IsReliable);
        Assert.Empty(result.Players);
    }

    [Fact]
    public void ParseDetailed_Players_DedupesByCanonicalAndSkipsBots()
    {
        const string status =
            """
            hostname: Test Server
            players : 3 (18 max)

            # userid name uniqueid connected ping loss state rate
            # 2 1 "ToxicDuck" STEAM_0:0:48120391 01:02 40 0 active 30000
            # 3 2 "ToxicAlias" STEAM_1:0:48120391 00:10 41 0 active 30000
            # 4 3 "BotBob" BOT 00:01 0 0 active 30000
            # 5 4 "Pending" STEAM_ID_PENDING 00:01 0 0 active 30000
            # 6 5 "noob_slayer" STEAM_1:1:90211457 00:20 55 0 active 30000
            """;

        var result = ModerationStatusPlayerParser.ParseDetailed(status);

        Assert.True(result.IsReliable);
        Assert.Equal(2, result.Players.Count);
        Assert.Equal("STEAM_1:0:48120391", result.Players[0].ClassicSteamId);
        Assert.Equal("ToxicDuck", result.Players[0].Name);
        Assert.Equal("STEAM_0:0:48120391", result.Players[0].RawSteamId);
        Assert.Equal("STEAM_1:1:90211457", result.Players[1].ClassicSteamId);

        Assert.Equal(
            1,
            ModerationStatusPlayerParser.CountByCanonicalSteamId(
                result.Players,
                "STEAM_1:0:48120391"));
        Assert.NotNull(
            ModerationStatusPlayerParser.FindUniqueByCanonicalSteamId(
                result.Players,
                "STEAM_1:1:90211457"));
    }
}
