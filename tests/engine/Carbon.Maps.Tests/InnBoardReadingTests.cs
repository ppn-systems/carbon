// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>What an inn's board points to (ADR-212 D5).</summary>
public sealed class InnBoardReadingTests
{
    [Theory]
    [InlineData(0, -100, 0, 100)]
    [InlineData(100, -100, 1, 150)]
    [InlineData(100, 0, 2, 100)]
    [InlineData(100, 100, 3, 150)]
    [InlineData(0, 100, 4, 100)]
    [InlineData(-100, 100, 5, 150)]
    [InlineData(-100, 0, 6, 100)]
    [InlineData(-100, -100, 7, 150)]
    [InlineData(300, -100, 2, 300)]
    [InlineData(10, -10, 1, 50)]
    public void Waymark_ToATile_TellsTheCompassWayAndTheDistanceToTheNearestFifty(int east, int south, int bearing, int tiles)
    {
        Waymark mark = new(true, 1000 + east, 2000 + south, PointOfInterestKind.None);

        mark.Bearing(1000, 2000).Should().Be(bearing);
        mark.Tiles(1000, 2000).Should().Be(tiles);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(1337UL)]
    public void At_AnInn_PointsToTheNearestVillageAndCaveMouth(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        generator.Places[0].TryFindNearest(0, 0, 4, out PlaceSite inn).Should().BeTrue();

        BoardReading reading = BoardReading.At(generator, inn.TileX, inn.TileY);

        generator.Landmarks.TryFindNearestVillage(inn.TileX, inn.TileY, BoardReading.VillageSiteRadius, out PointOfInterest village)
            .Should().BeTrue();
        reading.Village.Should().Be(new Waymark(true, village.TileX, village.TileY, village.Type));
        generator.Caves.TryFindNearest(inn.TileX, inn.TileY, BoardReading.CaveCellRadius, out Caverns.CaveEntranceSite mouth).Should().BeTrue();
        reading.Cave.Should().Be(new Waymark(true, mouth.TileX, mouth.TileY, PointOfInterestKind.None));
    }

    [Fact]
    public void At_WithNothingInReach_PointsToNothing()
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(1UL);
        int x = Enumerable.Range(0, 64).Select(step => step * 256).First(tile => !generator.Caves.TryFindNearest(tile, 0, 0, out _));

        // No village site at all, and of caves only the cell stood in, which has none.
        BoardReading reading = BoardReading.At(generator, x, 0, villageSiteRadius: -1, caveCellRadius: 0);

        reading.Village.Found.Should().BeFalse();
        reading.Cave.Found.Should().BeFalse();
    }
}
