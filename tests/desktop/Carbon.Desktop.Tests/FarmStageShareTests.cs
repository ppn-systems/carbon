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

/// <summary>How far into its growing stage the client counts a crop (prompt 187).</summary>
public sealed class FarmStageShareTests
{
    private static readonly FarmingRules s_rules = FarmingRules.LoadFromJson(
        File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "farming.json")));

    private static readonly int s_stage = s_rules.GrowSeconds(CropKind.Wheat) / FarmingRules.RipeStage;

    [Theory]
    [InlineData(0, 0, 0f)]
    [InlineData(0.5, 0, 0.5f)]
    [InlineData(1, 1, 0f)]
    [InlineData(2.5, 2, 0.5f)]
    [InlineData(3, 3, 0f)]
    [InlineData(4, 3, 0f)]
    public void TryGet_AtPartsOfTheGrowingTime_SaysHowFarTheStageIs(double stages, int stage, float share)
    {
        FarmPlotView view = At(Store(grown: (int)(stages * s_stage), water: 100_000), 0);

        view.Stage.Should().Be(stage);
        view.StageShare.Should().BeApproximately(share, 0.01f);
    }

    [Fact]
    public void TryGet_AnInstantBeforeTheNextStage_StaysBelowOne()
    {
        FarmPlotStore store = Store(grown: 0, water: 100_000);

        FarmPlotView view = At(store, (s_stage * FarmingRules.RipeStage) - 1e-9);

        view.Stage.Should().Be(2);
        view.StageShare.Should().BeLessThan(1f).And.BeGreaterThan(0.99f);
    }

    [Fact]
    public void TryGet_AfterTheSoilDries_StopsCounting()
    {
        FarmPlotStore store = Store(grown: 0, water: s_stage / 2);

        At(store, s_stage * 2).StageShare.Should().BeApproximately(0.5f, 0.01f);
    }

    [Fact]
    public void TryGet_InRainAndAfterIt_CountsWhatTheRainGave()
    {
        FarmPlotStore store = Store(grown: 0, water: 0);
        store.SetRaining(true, 0);
        store.SetRaining(false, s_stage * 1.5);

        FarmPlotView view = At(store, s_stage * 5);

        view.Stage.Should().Be(1);
        view.StageShare.Should().BeApproximately(0.5f, 0.01f);
    }

    [Fact]
    public void TryGet_AfterANewSowing_StartsOver()
    {
        FarmPlotStore store = Store(grown: s_stage * 2, water: 100_000);

        Push(store, grown: 0, water: 100_000, now: 10);

        At(store, 10).StageShare.Should().Be(0f);
    }

    private static FarmPlotView At(FarmPlotStore store, double now)
    {
        store.TryGet(1, 2, now, out FarmPlotView view).Should().BeTrue();
        return view;
    }

    private static FarmPlotStore Store(int grown, int water)
    {
        FarmPlotStore store = new() { Rules = s_rules };
        Push(store, grown, water, now: 0);
        return store;
    }

    private static void Push(FarmPlotStore store, int grown, int water, double now)
    {
        using FarmPlotsChangedEvent packet = new()
        {
            TileXs = [1],
            TileYs = [2],
            Crops = [(byte)CropKind.Wheat],
            PlotFlags = [0],
            GrownSeconds = [grown],
            WateredSeconds = [water],
        };
        store.Apply(packet, now);
    }
}
