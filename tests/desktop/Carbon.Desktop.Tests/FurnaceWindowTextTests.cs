// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Rendering.Hud.Smelting;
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
        FurnaceModalWidget.SecondsLeft(lit, s_at).Should().Be(3);
        FurnaceModalWidget.SecondsLeft(lit, s_at.AddSeconds(2.5)).Should().Be(1, "the smelt advances on the client clock between pushes");
    }

    [Fact]
    public void SecondsLeft_ColdFurnace_ShowsNothing() =>
        FurnaceModalWidget.SecondsLeft(View(isLit: false, progress: 2f, smelt: 5f), s_at).Should().Be(-1);

    [Fact]
    public void Captions_SitBesideTheSlotsAndTheHintInsideTheCard()
    {
        FurnaceLayout.SideCaptionRect(FurnaceLayout.InputRect(0f, 0f)).Right.Should().BeLessThanOrEqualTo(FurnaceLayout.InputRect(0f, 0f).X);
        FurnaceLayout.HintRect(0f, 0f).Y.Should().BeGreaterThanOrEqualTo(FurnaceLayout.FuelRect(0f, 0f).Bottom, "the how-to line must not cover the fuel slot");
        FurnaceLayout.HintRect(0f, 0f).Bottom.Should().BeLessThanOrEqualTo(FurnaceLayout.FurnaceCard(0f, 0f).Bottom);
        FurnaceLayout.BagCard(0f, 0f).Y.Should().BeGreaterThan(FurnaceLayout.FurnaceCard(0f, 0f).Bottom);
        FurnaceLayout.BagCard(0f, 0f).Bottom.Should().BeLessThanOrEqualTo(FurnaceLayout.PanelH);
    }

    private static FurnaceView View(bool isLit, float progress, float smelt) =>
        new(0, 0, 1, 5, 2, 3, 0, 0, 4, 8, progress, smelt, isLit, s_at);
}
