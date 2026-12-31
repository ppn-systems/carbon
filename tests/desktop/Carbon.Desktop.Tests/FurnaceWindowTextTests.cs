// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Economy.Smelting;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The furnace window's words: the seconds left on a smelt, and captions that never cover the slots.</summary>
public sealed class FurnaceWindowTextTests
{
    private static readonly DateTimeOffset s_at = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SecondsLeft_LitSmelt_RoundsTheRestUp()
    {
        FurnaceView lit = View(isLit: true, progress: 2f, smelt: 5f);
        FurnaceReadout.SecondsLeft(lit, s_at).Should().Be(3);
        FurnaceReadout.SecondsLeft(lit, s_at.AddSeconds(2.5)).Should().Be(1, "the smelt advances on the client clock between pushes");
    }

    [Fact]
    public void SecondsLeft_ColdFurnace_ShowsNothing() =>
        FurnaceReadout.SecondsLeft(View(isLit: false, progress: 2f, smelt: 5f), s_at).Should().Be(-1);

    [Fact]
    public void CellsCaptionsAndLines_SitInTheCardAndNeverOverEachOther()
    {
        FurnaceLayout layout = FurnaceLayout.For(1280, 720);
        RectangleF[] parts =
        [
            FurnaceLayout.CaptionOver(layout.Input), layout.Input, FurnaceLayout.CaptionOver(layout.Fuel), layout.Fuel,
            FurnaceLayout.CaptionOver(layout.Output), layout.Output, layout.Flame, layout.Gauge, layout.Status,
        ];

        layout.Window.Height.Should().Be(480f);
        layout.Window.Width.Should().Be(484f);
        layout.Status.Width.Should().BeGreaterThanOrEqualTo(281f, "the longest reason fits on one line");
        layout.BagRect(9).Y.Should().BeGreaterThan(layout.Card.Bottom);
        layout.BagRect(0).Bottom.Should().BeLessThanOrEqualTo(layout.Window.Bottom);
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].Y.Should().BeGreaterThanOrEqualTo(layout.Card.Y);
            parts[i].Bottom.Should().BeLessThanOrEqualTo(layout.Card.Bottom);
            for (int j = i + 1; j < parts.Length; j++)
            {
                (parts[i].X < parts[j].Right && parts[j].X < parts[i].Right && parts[i].Y < parts[j].Bottom && parts[j].Y < parts[i].Bottom).Should().BeFalse($"part {i} and part {j} are apart");
            }
        }
    }

    private static FurnaceView View(bool isLit, float progress, float smelt) =>
        new(0, 0, 1, 5, 2, 3, 0, 0, 4, 8, progress, smelt, isLit, s_at);
}
