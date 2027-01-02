// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Activities.Bounties;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Inventory;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The right column ends above the hotbar: recipes shrink to their title, then the last card says what is missing.</summary>
public sealed class RightColumnFitTests
{
    private const float Recipe = 89f;
    private static readonly float s_floor = RightColumn.GetColumnFloor(1280, 720);

    [Fact]
    public void Floor_IsAboveTheHotbar() => s_floor.Should().BeLessThan(HotbarWidget.PlateRect(1280, 720).Y);

    [Fact]
    public void Room_ForEverything_ShowsEveryCardInFull()
    {
        RightColumnFit fit = Arranged(top: 100f, pins: 2, bounties: 2);

        fit.Pin(0).Should().Be(PinnedRecipeShape.Full);
        fit.Pin(1).Should().Be(PinnedRecipeShape.Full);
        fit.BountyRows.Should().Be(2);
        fit.WaitsShown.Should().BeTrue();
        fit.More.Should().Be(0);
    }

    [Fact]
    public void RecipeThatDoesNotFit_ShrinksToItsTitle()
    {
        RightColumnFit fit = Arranged(top: s_floor - 130f, pins: 2, bounties: 0);

        fit.Pin(0).Should().Be(PinnedRecipeShape.Full);
        fit.Pin(1).Should().Be(PinnedRecipeShape.Title);
        fit.More.Should().Be(0);
        (s_floor - 130f + fit.PinnedHeight).Should().BeLessThanOrEqualTo(s_floor);
    }

    [Theory]
    [InlineData(240f)]
    [InlineData(340f)]
    [InlineData(420f)]
    [InlineData(500f)]
    public void WhateverTheColumnsStart_NoCardReachesUnderTheFloor_AndTheRestIsCounted(float top)
    {
        RightColumnFit fit = Arranged(top, pins: 3, bounties: 3);

        (top + fit.PinnedHeight).Should().BeLessThanOrEqualTo(s_floor);
        int shown = 0;
        for (int i = 0; i < 3; i++)
        {
            shown += fit.Pin(i) == PinnedRecipeShape.Hidden ? 0 : 1;
        }

        int plate = fit.BountyRows == 3 && !fit.WaitsShown ? 1 : 0;
        fit.More.Should().Be(6 - shown - fit.BountyRows + plate);
        if (fit.BountyRows > 0)
        {
            (fit.BountyTop + (fit.BountyRows * 60f) - RightColumnLayout.Gap).Should().BeLessThanOrEqualTo(s_floor);
        }
    }

    [Fact]
    public void ADeadlineThatDoesNotFit_IsCounted()
    {
        RightColumnFit fit = Arranged(top: s_floor - 130f, pins: 0, bounties: 2);

        fit.BountyRows.Should().Be(2);
        fit.WaitsShown.Should().BeFalse();
        fit.More.Should().Be(1);
    }

    [Fact]
    public void NoRoomAtAll_TheCardAboveSaysHowManyMore()
    {
        RightColumnFit fit = Arranged(top: s_floor - 10f, pins: 1, bounties: 2);

        fit.PinnedHeight.Should().Be(0f);
        fit.BountyRows.Should().Be(0);
        fit.More.Should().Be(3);
        fit.NoteTop.Should().Be(306f);
    }

    private static RightColumnFit Arranged(float top, int pins, int bounties)
    {
        RightColumnFit fit = new();
        float[] heights = [Recipe, Recipe, Recipe];
        fit.SetPins(heights.AsSpan(0, pins));
        float[] rows = new float[bounties];
        rows.AsSpan().Fill(BountyTrackerWidget.CardHeight);
        fit.SetBounties(rows);
        fit.Arrange(top, s_floor, cardAboveTop: 300f);
        return fit;
    }
}
