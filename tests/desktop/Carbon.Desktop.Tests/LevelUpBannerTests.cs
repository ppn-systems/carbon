// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Tests;

/// <summary>The level-up moment: a timed banner with the new level and the points waiting to be spent.</summary>
public sealed class LevelUpBannerTests
{
    [Fact]
    public void Show_ThenStep_StaysForItsTimeThenHides()
    {
        LevelUpBannerWidget banner = new();
        banner.IsVisible.Should().BeFalse();

        banner.Show(12);
        banner.Step(LevelUpBannerWidget.ShowSeconds - 0.1f);
        banner.IsVisible.Should().BeTrue();
        banner.Title.Should().Contain("12");

        banner.Step(0.2f);
        banner.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void PointsLine_WithPoints_NamesBothCountsAndTheKey()
    {
        LevelUpBannerWidget banner = new();
        string line = banner.PointsLine(3, 1);
        string expectedKey = GameText.Get(ControlBindings.Inventory.KeyLabel);
        line.Should().Contain("+3").And.Contain("+1").And.Contain(expectedKey, "the inventory key opens the Character tab");
    }

    [Fact]
    public void PointsLine_NothingToSpend_IsEmpty() =>
        new LevelUpBannerWidget().PointsLine(0, 0).Should().BeEmpty("the banner then shows only the level");

    [Fact]
    public void MainHud_DrawList_IncludesTheLevelUpBanner() =>
        HudComposition.MainHud.ToArray().Should().Contain(HudElement.LevelUpBanner);
}
