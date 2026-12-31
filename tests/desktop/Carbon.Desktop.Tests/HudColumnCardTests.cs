// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Desktop.Hud.Activities.Bosses;
using Carbon.Desktop.Hud.Activities.Bounties;
using Carbon.Desktop.Hud.Activities.Quests;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Status.StatusEffects;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The right-hand column reads as one column: every card shares its left and right edge.</summary>
public sealed class HudColumnCardTests
{
    [Theory]
    [InlineData(1280)]
    [InlineData(1920)]
    public void EveryCard_SharesTheColumnsEdges(int width)
    {
        RectangleF column = HudColumnLayout.GetCardRect(width, 300f, 50f);
        column.Width.Should().Be(232f);
        column.Right.Should().Be(width - 16f);

        RectangleF[] cards =
        [
            HudColumnLayout.GetClockRect(width, showMinimap: true),
            HudColumnLayout.GetStatusStripRect(width, showMinimap: true, rows: 1),
            QuestTrackerWidget.Rect(width, 300f),
            BountyTrackerWidget.Rect(width, 300f),
            TreasureTrackerWidget.Rect(width, 300f),
            WorldBossWidget.Rect(width, 300f, WorldBossPhase.Active),
        ];

        foreach (RectangleF card in cards)
        {
            card.X.Should().Be(column.X, "card {0}", card);
            card.Right.Should().Be(column.Right, "card {0}", card);
        }

        HudColumnLayout.GetMinimapMapRect(width).Center.X.Should().Be(column.Center.X, "the map is centred in the column");
    }

    [Fact]
    public void StatusStrip_FiveIconsFillTheColumnAndStayInsideIt()
    {
        const int Width = 1280;
        StatusEffectStripLayout.IconsPerRow(Width).Should().Be(5);
        RectangleF column = HudColumnLayout.GetCardRect(Width, 0f, 1f);
        for (int i = 0; i < 5; i++)
        {
            RectangleF icon = StatusEffectStripLayout.Icon(i, Width, showMinimap: true);
            icon.Width.Should().Be(38f);
            icon.X.Should().BeGreaterThanOrEqualTo(column.X);
            icon.Right.Should().BeLessThanOrEqualTo(column.Right);
        }
    }

    [Fact]
    public void MinimapStrips_StayOnTheCircle()
    {
        RectangleF map = HudColumnLayout.GetMinimapMapRect(1280);
        int count = MinimapDisc.StripCount(in map);
        count.Should().Be(90);
        float radius = map.Width * 0.5f;
        for (int i = 0; i < count; i++)
        {
            RectangleF strip = MinimapDisc.Strip(in map, i);
            float dy = strip.Y + 1f - map.Center.Y;
            float dx = strip.Right - map.Center.X;
            float distance = MathF.Sqrt((dx * dx) + (dy * dy));
            distance.Should().BeApproximately(radius, 1f, "strip {0} ends on the rim, which the bezel covers", i);
        }
    }
}
