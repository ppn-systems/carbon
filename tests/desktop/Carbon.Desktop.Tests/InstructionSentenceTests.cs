// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Banners;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class InstructionSentenceTests
{
    [Fact]
    public void LevelUpSubtitle_ShowsTheKeyAsAGlyph()
    {
        LevelUpBannerWidget banner = new();

        banner.PointsLine(statPoints: 1, skillPoints: 1).Should().MatchRegex(@"\[[^\]]+\]$");
    }

    [Theory]
    [InlineData("trade_basket.empty_cart")]
    [InlineData("trade_basket.empty_sell")]
    [InlineData("skill_master.idle_hint")]
    [InlineData("lucky_wheel.status_idle")]
    public void InstructionString_IsGoneFromTheLocale(string key) =>
        GameText.Get(key).Should().Be(key);
}
