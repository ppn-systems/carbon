// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Economy;
using Carbon.Maps.Farming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a plot says about itself: time to harvest, water left, or that it has stopped and why.</summary>
public sealed class FarmStatusTests
{
    private static readonly FarmingRules s_rules = FarmingRules.LoadFromJson(
        File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "farming.json")));

    [Theory]
    [InlineData(CropKind.Wheat, 0, false, false, "farm.status.stopped_dry")]
    [InlineData(CropKind.Wheat, 90, false, false, "farm.status.growing")]
    [InlineData(CropKind.Wheat, 0, false, true, "farm.status.rain")]
    [InlineData(CropKind.Wheat, 0, true, true, "farm.status.stopped_roof")]
    [InlineData(CropKind.None, 90, false, false, "farm.status.water")]
    [InlineData(CropKind.None, 0, false, false, "farm.status.dry_empty")]
    public void Plot_SaysHowItIsDoing(CropKind crop, int wateredSeconds, bool roofed, bool raining, string key)
    {
        FarmPlotView view = View(crop, grown: 0, wateredSeconds, roofed, raining);

        InteractionPromptWidget.StatusKey(in view).Should().Be(key);
    }

    [Theory]
    [InlineData(CropKind.Wheat, "farm.status.sprinkled")]
    [InlineData(CropKind.None, "farm.status.sprinkled_empty")]
    public void SprinkledPlot_StaysWetAndGrowsOn(CropKind crop, string key)
    {
        FarmPlotStore store = new() { Rules = s_rules };
        using FarmPlotsChangedEvent packet = new();
        packet.TileXs = [1];
        packet.TileYs = [2];
        packet.Crops = [(byte)crop];
        packet.PlotFlags = [FarmPlotsChangedEvent.FlagSprinkled];
        packet.GrownSeconds = [0];
        packet.WateredSeconds = [0];
        store.Apply(packet, 0);

        store.TryGet(1, 2, 24 * 3600, out FarmPlotView view).Should().BeTrue();

        view.Watered.Should().BeTrue("a day later the sprinkler still waters it");
        view.MinutesToHarvest.Should().Be(0);
        view.Stage.Should().Be(crop == CropKind.None ? 0 : FarmingRules.RipeStage);
        InteractionPromptWidget.StatusKey(view with { Stage = 0 }).Should().Be(key);
    }

    [Fact]
    public void Times_AreWholeMinutesRoundedUp()
    {
        FarmPlotView view = View(CropKind.Wheat, grown: 30, wateredSeconds: 61, roofed: false, raining: false);

        view.MinutesToHarvest.Should().Be(20);
        view.WaterMinutes.Should().Be(2);
    }

    private static FarmPlotView View(CropKind crop, int grown, int wateredSeconds, bool roofed, bool raining)
    {
        FarmPlotStore store = new() { Rules = s_rules };
        using FarmPlotsChangedEvent packet = new();
        packet.TileXs = [1];
        packet.TileYs = [2];
        packet.Crops = [(byte)crop];
        packet.PlotFlags = [(byte)(roofed ? FarmPlotsChangedEvent.FlagRoofed : 0)];
        packet.GrownSeconds = [grown];
        packet.WateredSeconds = [wateredSeconds];
        store.Apply(packet, 0);
        store.SetRaining(raining, 0);
        store.TryGet(1, 2, 0, out FarmPlotView view).Should().BeTrue();
        return view;
    }
}
