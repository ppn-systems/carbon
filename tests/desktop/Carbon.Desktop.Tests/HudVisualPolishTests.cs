// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Rendering.Hud.Chat;
using Carbon.Desktop.Rendering.Hud.Inventory;
using Carbon.Desktop.Rendering.Hud.Minimap;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The pure pieces of the HUD visual pass: the minimum text scale, the hotbar selection slide, chat unread pills that stay
/// inside their tab, and the minimap's night dimming.
/// </summary>
public sealed class HudVisualPolishTests
{
    [Theory]
    [InlineData(0.6f, 0.75f)]
    [InlineData(0.75f, 0.75f)]
    [InlineData(0.9f, 0.9f)]
    public void Readable_SmallScale_IsRaisedToTheCaptionSize(float requested, float expected) =>
        UiMetrics.Readable(requested).Should().Be(expected, "no HUD text may drop below 12 px at 1280x720");

    [Fact]
    public void StepSelection_FirstFrame_SnapsToTheTarget() =>
        HotbarWidget.StepSelection(float.NaN, 300f, 0.016f).Should().Be(300f, "there is no previous slot to slide from");

    [Fact]
    public void StepSelection_AfterASlotChange_MovesPartWayThenSettles()
    {
        float x = HotbarWidget.StepSelection(100f, 159f, 0.016f);
        x.Should().BeGreaterThan(100f).And.BeLessThan(159f, "one frame moves the ring only part of the way");

        for (int i = 0; i < 60; i++)
        {
            x = HotbarWidget.StepSelection(x, 159f, 0.016f);
        }

        x.Should().Be(159f, "the ring settles exactly on the selected slot within a second");
    }

    [Fact]
    public void StepSelection_LongFrameHitch_DoesNotOvershoot() =>
        HotbarWidget.StepSelection(100f, 159f, 5f).Should().BeLessThanOrEqualTo(159f);

    [Theory]
    [InlineData(4f)]
    [InlineData(14f)]
    [InlineData(30f)]
    public void GetBadgeRect_AnyCount_StaysInsideItsTabHorizontally(float textWidth)
    {
        RectangleF panel = new(16f, 500f, 340f, 196f);
        for (int t = 0; t < ChatTabs.Count; t++)
        {
            RectangleF tab = ChatPanelLayout.GetTabRect(in panel, (ChatTab)t);
            RectangleF pill = ChatPanelWidget.GetBadgeRect(in tab, textWidth);
            pill.X.Should().BeGreaterThanOrEqualTo(tab.X, "a badge must not reach the previous tab");
            pill.Right.Should().BeLessThanOrEqualTo(tab.Right, "a badge must not reach the next tab");
            pill.Y.Should().BeLessThan(tab.Y, "the pill sits over the tab's top corner, clear of the label");
        }
    }

    [Fact]
    public void GetDaylightTint_NoHour_KeepsTheMapFullBright() =>
        MinimapRadarWidget.GetDaylightTint(null).Should().Be(ColorRgba.White);

    [Fact]
    public void GetDaylightTint_Noon_IsWhite() =>
        MinimapRadarWidget.GetDaylightTint(12f).Should().Be(ColorRgba.White);

    [Fact]
    public void GetDaylightTint_Midnight_DimsEveryChannel()
    {
        ColorRgba night = MinimapRadarWidget.GetDaylightTint(0f);
        night.R.Should().BeLessThan(200);
        night.G.Should().BeLessThan(200);
        night.B.Should().BeLessThan(255, "the night tint is cool but still darker than full bright");
    }

    [Fact]
    public void GetDaylightTint_Midnight_KeepsHueAndLeavesTheBlueToTheWash()
    {
        ColorRgba night = MinimapRadarWidget.GetDaylightTint(0f);
        night.R.Should().Be(night.G, "a neutral dim keeps warm sand warm instead of greying it");
        night.G.Should().Be(night.B);
        MinimapRadarWidget.GetNightWash(0f).A.Should().BeInRange(60, 110, "night moves the map about a third of the way to blue");
        MinimapRadarWidget.GetNightWash(12f).A.Should().Be(0, "no wash by day");
    }

    [Fact]
    public void GetDaylightTint_Dusk_LiesBetweenDayAndNight()
    {
        ColorRgba night = MinimapRadarWidget.GetDaylightTint(0f);
        ColorRgba dusk = MinimapRadarWidget.GetDaylightTint(18f);
        dusk.R.Should().BeGreaterThan(night.R).And.BeLessThan(255);
    }
}
