// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Economy;
using Carbon.Maps.Farming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client counts between two pushes of a plot (ADR-103 D4, D5).</summary>
public sealed class FarmPlotStoreTests
{
    private static readonly FarmingRules s_rules = FarmingRules.LoadFromJson(
        File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "farming.json")));

    private static readonly long s_grow = s_rules.GrowSeconds(CropKind.Wheat);

    [Fact]
    public void RainThatRipenedACrop_KeepsItRipeWhenItClears()
    {
        FarmPlotStore store = DryPlot();
        store.SetRaining(true, 0);
        store.SetRaining(false, s_grow);

        store.TryGet(1, 2, s_grow + 100, out FarmPlotView view).Should().BeTrue();

        view.Stage.Should().Be(FarmingRules.RipeStage);
    }

    [Fact]
    public void DryTimeBeforeRain_DoesNotCountWhenRainStarts()
    {
        FarmPlotStore store = DryPlot();
        store.SetRaining(true, s_grow * 2);

        store.TryGet(1, 2, (s_grow * 2) + 1, out FarmPlotView view).Should().BeTrue();

        view.Stage.Should().Be(0);
    }

    private static FarmPlotStore DryPlot()
    {
        FarmPlotStore store = new() { Rules = s_rules };
        using FarmPlotsChangedEvent packet = new();
        packet.TileXs = [1];
        packet.TileYs = [2];
        packet.Crops = [(byte)CropKind.Wheat];
        packet.PlotFlags = [0];
        packet.GrownSeconds = [0];
        packet.WateredSeconds = [0];
        store.Apply(packet, 0);
        return store;
    }
}
