// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Elements.Notices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The realm breakthrough moment: a timed banner with the Dark Fantasy realm title.</summary>
public sealed class LevelUpBannerTests
{
    [Fact]
    public void Show_ThenStep_StaysForItsTimeThenHides()
    {
        LevelUpBannerWidget banner = new();
        banner.IsVisible.Should().BeFalse();

        banner.Show(8, "dreadlord_of_dusk");
        banner.Step(LevelUpBannerWidget.DelaySeconds + LevelUpBannerWidget.ShowSeconds - 0.1f);
        banner.IsVisible.Should().BeTrue();
        banner.Title.Should().Contain(GameText.PowerRealmName("dreadlord_of_dusk"));

        banner.Step(0.2f);
        banner.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void Show_LetsTheMomentAtTheHeroStartFirst()
    {
        LevelUpBannerWidget banner = new();
        banner.Show(3, "ironblood_wanderer");

        banner.Step(LevelUpBannerWidget.DelaySeconds - 0.1f);
        banner.IsVisible.Should().BeFalse();

        banner.Step(0.2f);
        banner.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void Show_HeldAgainEveryFrame_DoesNotRestartTheTimeline()
    {
        LevelUpBannerWidget banner = new();
        banner.Show(3, "ironblood_wanderer", hold: true);
        banner.Step(LevelUpBannerWidget.DelaySeconds + 0.5f);

        banner.Show(3, "ironblood_wanderer", hold: true);

        banner.Age.Should().Be(0.5f);
    }

    [Fact]
    public void PointsLine_NamesTheInventoryKey()
    {
        LevelUpBannerWidget banner = new();
        banner.Show(2, "ash_initiate");
        string line = banner.PointsLine(0, 0);
        string expectedKey = GameText.KeyName(GameAction.Inventory);
        line.Should().Contain(expectedKey, "the inventory key opens the Character tab");
    }

    [Fact]
    public void MainHud_DrawList_IncludesTheLevelUpBanner() =>
        HudLists.Of(c => c.MainHud).Should().Contain(typeof(LevelUpBannerElement));
}
