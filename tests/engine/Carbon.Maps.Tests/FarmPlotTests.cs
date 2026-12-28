// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Contracts.Maps.Farming;
using Carbon.Maps.Farming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Everything that can happen to a plot, on an empty, a growing, a ripe and a broken one.</summary>
public sealed class FarmPlotTests
{
    private const long Start = 1_000_000L;
    private const long Later = Start + 100;
    private const long Grow = 20 * 60;

    private static readonly FarmingRules s_rules = FarmingRules.LoadFromJson(
        File.ReadAllText(Path.Combine(RepositoryPaths.Root, "resources", "config", "farming.json")));

    public enum Field
    {
        Empty,
        Growing,
        Ripe,
        Broken,
    }

    [Theory]
    [InlineData(Field.Empty, true, CropKind.Carrot, 0L)]
    [InlineData(Field.Growing, false, CropKind.Wheat, 600L)]
    [InlineData(Field.Ripe, false, CropKind.Wheat, Grow)]
    [InlineData(Field.Broken, false, CropKind.Wheat, 600L)]
    public void Plant_TakesOnlyAnEmptyPlot(Field field, bool done, CropKind crop, long grown)
    {
        FarmPlot plot = Stand(field);

        plot.Plant(CropKind.Carrot, At(Later)).Should().Be(done);

        plot.Crop.Should().Be(crop);
        plot.GrownAt(At(Later)).Should().Be(grown);
        plot.PlantedAt.Should().Be(done ? Later : 0L);
    }

    [Theory]
    [InlineData(Field.Empty, true)]
    [InlineData(Field.Growing, false)]
    [InlineData(Field.Ripe, false)]
    [InlineData(Field.Broken, false)]
    public void TakesSeed_OnlyWhenEmptyAndSound(Field field, bool takes) => Stand(field).TakesSeed.Should().Be(takes);

    [Theory]
    [InlineData(Field.Empty, true)]
    [InlineData(Field.Growing, true)]
    [InlineData(Field.Ripe, true)]
    [InlineData(Field.Broken, false)]
    public void Water_WetsASoundPlot(Field field, bool done)
    {
        FarmPlot plot = Stand(field);

        plot.Water(At(Later)).Should().Be(done);

        plot.WateredUntil.Should().Be(done ? Later + s_rules.WaterSeconds : 0L);
    }

    [Fact]
    public void Water_OnASprinkledPlot_IsRefused()
    {
        FarmPlot plot = Stand(Field.Growing);
        plot.SetSprinkled(true, At(Start));

        plot.Water(At(Later)).Should().BeFalse();

        plot.WateredUntil.Should().Be(0L);
    }

    [Theory]
    [InlineData(Field.Empty, false, CropKind.None)]
    [InlineData(Field.Growing, false, CropKind.Wheat)]
    [InlineData(Field.Ripe, true, CropKind.None)]
    [InlineData(Field.Broken, false, CropKind.Wheat)]
    public void Harvest_TakesOnlyARipeCrop(Field field, bool done, CropKind left)
    {
        FarmPlot plot = Stand(field);

        plot.Ripen(At(Later)).Should().Be(done);
        plot.Harvest(At(Later)).Should().Be(done);

        plot.Crop.Should().Be(left);
    }

    [Theory]
    [InlineData(Field.Empty, false, CropKind.None)]
    [InlineData(Field.Growing, true, CropKind.None)]
    [InlineData(Field.Ripe, true, CropKind.None)]
    [InlineData(Field.Broken, false, CropKind.Wheat)]
    public void Clear_PullsAStandingCrop(Field field, bool done, CropKind left)
    {
        FarmPlot plot = Stand(field);

        plot.Clear(At(Later)).Should().Be(done);

        plot.Crop.Should().Be(left);
        plot.GrownSeconds.Should().Be(left == CropKind.None ? 0L : 600L);
    }

    [Theory]
    [InlineData(Field.Empty, true)]
    [InlineData(Field.Growing, true)]
    [InlineData(Field.Ripe, true)]
    [InlineData(Field.Broken, false)]
    public void Break_StopsTheGrowthWhereItIs(Field field, bool done)
    {
        FarmPlot plot = Stand(field);
        long grown = plot.GrownAt(At(Later));

        plot.Break(At(Later)).Should().Be(done);

        plot.IsBroken.Should().BeTrue();
        plot.GrownAt(At(Later + 10_000)).Should().Be(grown);
    }

    [Theory]
    [InlineData(Field.Empty, false)]
    [InlineData(Field.Growing, false)]
    [InlineData(Field.Ripe, false)]
    [InlineData(Field.Broken, true)]
    public void StandAgain_RaisesOnlyARuin_WithoutTheTimeInRuins(Field field, bool done)
    {
        FarmPlot plot = Stand(field);
        long grown = plot.GrownAt(At(Later));

        plot.StandAgain(Later).Should().Be(done);

        plot.IsBroken.Should().BeFalse();
        plot.GrownAt(At(Later)).Should().Be(grown);
    }

    [Theory]
    [InlineData(Field.Empty)]
    [InlineData(Field.Growing)]
    [InlineData(Field.Ripe)]
    [InlineData(Field.Broken)]
    public void SetRoofed_CountsTheRainBeforeTheRoof(Field field)
    {
        FarmPlot plot = Stand(field);
        long grown = plot.GrownAt(Rain(Later));

        plot.SetRoofed(true, Rain(Later)).Should().BeTrue();
        plot.SetRoofed(true, Rain(Later)).Should().BeFalse();

        plot.Roofed.Should().BeTrue();
        plot.GrownAt(Rain(Later + 10_000)).Should().Be(grown);
    }

    [Theory]
    [InlineData(Field.Empty, 0L)]
    [InlineData(Field.Growing, 650L)]
    [InlineData(Field.Ripe, Grow)]
    [InlineData(Field.Broken, 600L)]
    public void SetSprinkled_GrowsTheCropOnlyWhileItReaches(Field field, long grown)
    {
        FarmPlot plot = Stand(field);

        plot.SetSprinkled(true, At(Start)).Should().BeTrue();
        plot.SetSprinkled(true, At(Start)).Should().BeFalse();
        plot.SetSprinkled(false, At(Start + 50)).Should().BeTrue();

        plot.GrownAt(At(Start + 10_000)).Should().Be(grown);
    }

    [Theory]
    [InlineData(Field.Empty)]
    [InlineData(Field.Growing)]
    [InlineData(Field.Ripe)]
    [InlineData(Field.Broken)]
    public void SkipGrowthUntil_CountsNothingBefore_AndNeverTurnsBack(Field field)
    {
        FarmPlot plot = Stand(field);
        plot.RecallSprinkled(true);
        long counted = plot.GrownSeconds;

        plot.SkipGrowthUntil(Later);
        plot.SkipGrowthUntil(Start);

        plot.SettledAt.Should().Be(Later);
        plot.GrownAt(At(Later)).Should().Be(counted);
    }

    [Fact]
    public void Settling_AfterTheClockIsSetBack_DoesNotCountAnIntervalTwice()
    {
        FarmPlot plot = Stand(Field.Growing);
        plot.Water(At(Start));
        plot.Water(At(Start + 100));
        plot.Water(At(Start + 50));

        plot.GrownAt(At(Start + 100)).Should().Be(700L);
    }

    [Theory]
    [InlineData(0L, 0L, 600L, 0L)]
    [InlineData(100L, 275L, 700L, 0L)]
    [InlineData(1_000L, 275L, 875L, 725L)]
    public void Pass_GrowsForAsLongAsTheSoilWaterLasts_AndDriesByAsMuch(long water, long slept, long grown, long wetLeft)
    {
        FarmPlot plot = Stand(Field.Growing);
        plot.Prepare(CropKind.Wheat, 600L, water == 0L ? 0L : Start + water, Start);

        plot.Pass(slept, At(Start)).Should().Be(water > 0L);

        plot.GrownAt(At(Start)).Should().Be(grown);
        plot.WateredUntil.Should().Be(water == 0L ? 0L : Start + wetLeft);
    }

    [Fact]
    public void Pass_OnASprinkledPlot_GrowsTheWholeTime_AndNeverPastRipe()
    {
        FarmPlot plot = new(3, 4, 7UL, Start, roofed: false, sprinkled: true);
        plot.Prepare(CropKind.Wheat, 600L, wateredUntil: 0L, Start);

        plot.Pass(275L, At(Start)).Should().BeTrue();
        plot.GrownAt(At(Start)).Should().Be(875L);

        _ = plot.Pass(10_000L, At(Start));
        plot.GrownAt(At(Start)).Should().Be(Grow);
    }

    [Theory]
    [InlineData(Field.Empty)]
    [InlineData(Field.Broken)]
    public void Pass_WithNothingGrowing_GrowsNothing(Field field)
    {
        FarmPlot plot = Stand(field);
        long grown = plot.GrownAt(At(Start));

        plot.Pass(275L, At(Start)).Should().BeFalse();

        plot.GrownAt(At(Start)).Should().Be(grown);
    }

    private static GrowthConditions At(long now) => new(s_rules, 0L, null, now);

    private static GrowthConditions Rain(long now) => new(s_rules, 600L, static _ => true, now);

    // Wheat, 600 seconds grown where it grows, with no water: nothing changes by itself.
    private static FarmPlot Stand(Field field)
    {
        FarmPlot plot = new(3, 4, 7UL, Start, roofed: false, sprinkled: false);
        if (field == Field.Empty)
        {
            return plot;
        }

        plot.Prepare(CropKind.Wheat, field == Field.Ripe ? Grow : 600L, wateredUntil: 0L, Start);
        if (field == Field.Broken)
        {
            _ = plot.Break(At(Start));
        }

        return plot;
    }
}
