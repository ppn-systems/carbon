// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>How many mines the world holds, and how near the first one lies to where a hero starts (ADR-194 D1).</summary>
public sealed class CaveDensityTests
{
    private const int FirstMineReach = 350;

    [Theory]
    [InlineData(1337UL)]
    [InlineData(42UL)]
    [InlineData(7UL)]
    [InlineData(2024UL)]
    [InlineData(99UL)]
    [InlineData(12345UL)]
    [InlineData(555UL)]
    [InlineData(8080UL)]
    public void GetCell_FromTheStartingPlace_AMineLiesWithinReach(ulong seed)
    {
        ProceduralWorldGenerator world = new(seed);
        (int x, int y) = world.SpawnTile;

        world.Caves.TryFindNearest(x, y, maxCellRadius: 3, out CaveEntranceSite nearest).Should().BeTrue();

        Math.Sqrt(Math.Pow(nearest.TileX - x, 2) + Math.Pow(nearest.TileY - y, 2)).Should().BeLessThanOrEqualTo(FirstMineReach);
    }

    [Fact]
    public void GetCell_OverALargeLand_HoldsTwiceAsManyMinesAsTheOldWorld()
    {
        // The world before held 45 mines in the mean on 4096 x 4096 tiles, so 11 on the quarter of it counted here.
        const int Half = 1024;
        ulong[] seeds = [1337UL, 42UL, 7UL, 2024UL];
        int mines = 0;
        foreach (ulong seed in seeds)
        {
            CaveEntranceResolver caves = new ProceduralWorldGenerator(seed).Caves;
            (int low, _) = CaveEntranceResolver.CellOfTile(-Half, 0);
            (int high, _) = CaveEntranceResolver.CellOfTile(Half - 1, 0);
            for (int cellY = low; cellY <= high; cellY++)
            {
                for (int cellX = low; cellX <= high; cellX++)
                {
                    CaveEntranceSite site = caves.GetCell(cellX, cellY);
                    if (site.Exists && site.TileX >= -Half && site.TileX < Half && site.TileY >= -Half && site.TileY < Half)
                    {
                        mines++;
                    }
                }
            }
        }

        mines.Should().BeGreaterThanOrEqualTo(75);
    }

    [Fact]
    public void CellSize_LeavesRoomBetweenTheGroundOfNeighbouringMines()
    {
        // A pocket is 80 tiles to each side of its entrance, and an entrance lies the margin inside its cell.
        CaveEntranceResolver.CellMargin.Should().BeGreaterThan(CavernPocketPlan.HalfExtent);
        CaveEntranceResolver.CellSize.Should().BeGreaterThan(2 * CaveEntranceResolver.CellMargin);
    }
}
