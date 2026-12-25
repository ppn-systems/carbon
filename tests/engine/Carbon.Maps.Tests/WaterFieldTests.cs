// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Hydrology;
using Carbon.Maps.Hydrology.Rivers;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class WaterFieldTests
{
    [Fact]
    public void StoreDistance_TwoStamps_KeepsTheSmallerWhateverTheOrder()
    {
        WaterField field = WaterField.CreateDry(0, 0);

        field.StoreDistance(0, 1f);
        field.StoreDistance(0, 3f);
        field.StoreDistance(1, 3f);
        field.StoreDistance(1, 1f);

        WaterField.DistanceOf(field.Distances[0]).Should().Be(1f);
        WaterField.DistanceOf(field.Distances[1]).Should().Be(1f);
    }

    [Fact]
    public void StoreDistance_AtTheStampLimit_LeavesTheTileDry()
    {
        WaterField field = WaterField.CreateDry(0, 0);

        field.StoreDistance(0, WaterField.MaxStampedDistance);

        WaterField.DistanceOf(field.Distances[0]).Should().Be(float.MaxValue);
    }

    [Fact]
    public void StoreDistance_BetweenTwoSteps_RoundsDownToASixteenth()
    {
        WaterField field = WaterField.CreateDry(0, 0);

        field.StoreDistance(0, 2.24f);

        WaterField.DistanceOf(field.Distances[0]).Should().Be(35f / 16f);
    }

    [Fact]
    public void StoreDepth_TwoStamps_KeepsTheDeeperAndStopsAtTheDeepest()
    {
        WaterField field = WaterField.CreateDry(0, 0);

        field.StoreDepth(0, WaterDepth.MaxInlandDepth);
        field.StoreDepth(0, 0.1f);
        field.StoreDepth(1, 2f * WaterDepth.MaxInlandDepth);

        field.Depths[0].Should().Be(255);
        field.Depths[1].Should().Be(255);
    }
}
