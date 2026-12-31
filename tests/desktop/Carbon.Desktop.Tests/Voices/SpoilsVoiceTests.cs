// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Audio.Voices.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class SpoilsVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Update_GoldAndABiggerBagTogether_IsTheGoldAlone()
    {
        SpoilsVoice voice = new(_stage.Audio);
        HeroPurse before = new(10, 0, 3, 1);

        voice.Update(before with { Gold = 20, BagItems = 4 }, before, default);

        _stage.Heard().Should().ContainSingle().Which.Should().StartWith("loot_gold");
    }

    [Theory]
    [InlineData(5L, "trade_buy")]
    [InlineData(15L, "trade_sell")]
    public void Update_GoldAtTheTraders_IsAPurchaseOrASale(long gold, string clip)
    {
        SpoilsVoice voice = new(_stage.Audio);
        HeroPurse before = new(10, 0, 0, 1);

        voice.Update(before with { Gold = gold }, before, new WindowResults { Open = true, Trader = true });

        _stage.Heard().Should().Equal(clip);
    }
}
