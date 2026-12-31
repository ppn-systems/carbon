// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// The nearest-cave search leaves out what cannot hold anything nearer than the best it found, and still answers
/// as a search of every cell within its radius does.
/// </summary>
public sealed class CaveSearchTests
{
    private const ulong Seed = 1337UL;
    private const int LargestRadius = 8;

    [Fact]
    public void TryFindNearest_AnyStartAndRadius_GivesTheSiteOfASearchOfEveryCell()
    {
        CaveEntranceResolver caves = new ProceduralWorldGenerator(Seed).Caves;
        List<(int X, int Y)> starts =
        [
            (0, 0),
            (CaveEntranceResolver.CellSize - 1, CaveEntranceResolver.CellSize - 1),
            (CaveEntranceResolver.CellSize, CaveEntranceResolver.CellSize),
            (-1, -1),
            (-CaveEntranceResolver.CellSize, 2 * CaveEntranceResolver.CellSize),
            (20_000, -31_000),
            (-17_321, -5_123),
        ];

        // Halfway between two entrances both are as near, so which one answers is part of the result.
        starts.AddRange(HalfwayBetweenEntrances(caves));

        foreach ((int x, int y) in starts)
        {
            for (int radius = 0; radius <= LargestRadius; radius++)
            {
                CaveEntranceSite expected = SearchEveryCell(caves, x, y, radius);

                bool found = caves.TryFindNearest(x, y, radius, out CaveEntranceSite nearest);

                found.Should().Be(expected.Exists, "start ({0}, {1}), radius {2}", x, y, radius);
                nearest.Should().Be(expected, "start ({0}, {1}), radius {2}", x, y, radius);
            }
        }
    }

    [Fact]
    public void TryFindNearest_FromTheOrigin_ResolvesOnlyTheCellsThatCouldMatter()
    {
        const int Radius = 6;
        CaveEntranceSite best = SearchEveryCell(new ProceduralWorldGenerator(Seed).Caves, 0, 0, Radius);
        best.Exists.Should().BeTrue();
        long bestDistSq = DistanceSq(best.TileX, best.TileY, 0, 0);
        int bestRing = Math.Max(Math.Abs(best.CellX), Math.Abs(best.CellY));
        CaveEntranceResolver caves = new ProceduralWorldGenerator(Seed).Caves;

        caves.TryFindNearest(0, 0, Radius, out CaveEntranceSite nearest).Should().BeTrue();

        nearest.Should().Be(best);
        int resolved = 0;
        for (int cellY = -Radius; cellY <= Radius; cellY++)
        {
            for (int cellX = -Radius; cellX <= Radius; cellX++)
            {
                if (!caves.HasCell(cellX, cellY))
                {
                    continue;
                }

                resolved++;

                // Up to the ring of the answer the search has not yet found its best.
                if (Math.Max(Math.Abs(cellX), Math.Abs(cellY)) > bestRing)
                {
                    NearestPossibleDistanceSq(cellX, cellY, 0, 0).Should().BeLessThan(bestDistSq, "cell ({0}, {1})", cellX, cellY);
                }
            }
        }

        resolved.Should().BeLessThan(((2 * Radius) + 1) * ((2 * Radius) + 1));
    }

    private static CaveEntranceSite SearchEveryCell(CaveEntranceResolver caves, int fromX, int fromY, int radius)
    {
        (int centerX, int centerY) = CaveEntranceResolver.CellOfTile(fromX, fromY);
        CaveEntranceSite best = default;
        long bestDistSq = long.MaxValue;
        for (int ring = 0; ring <= radius; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                    {
                        continue;
                    }

                    CaveEntranceSite site = caves.GetCell(centerX + dx, centerY + dy);
                    if (site.Exists && DistanceSq(site.TileX, site.TileY, fromX, fromY) < bestDistSq)
                    {
                        best = site;
                        bestDistSq = DistanceSq(site.TileX, site.TileY, fromX, fromY);
                    }
                }
            }
        }

        return best;
    }

    private static List<(int X, int Y)> HalfwayBetweenEntrances(CaveEntranceResolver caves)
    {
        List<CaveEntranceSite> sites = [];
        for (int cellY = -2; cellY <= 2; cellY++)
        {
            for (int cellX = -2; cellX <= 2; cellX++)
            {
                CaveEntranceSite site = caves.GetCell(cellX, cellY);
                if (site.Exists)
                {
                    sites.Add(site);
                }
            }
        }

        List<(int X, int Y)> halfway = [];
        for (int first = 0; first < sites.Count; first++)
        {
            for (int second = first + 1; second < sites.Count; second++)
            {
                int sumX = sites[first].TileX + sites[second].TileX;
                int sumY = sites[first].TileY + sites[second].TileY;
                if (int.IsEvenInteger(sumX) && int.IsEvenInteger(sumY))
                {
                    halfway.Add((sumX / 2, sumY / 2));
                }
            }
        }

        halfway.Should().NotBeEmpty();
        return halfway;
    }

    /// <summary>An entrance lies at least the margin inside its cell (the far edge is exclusive).</summary>
    private static long NearestPossibleDistanceSq(int cellX, int cellY, int fromX, int fromY)
    {
        int lowX = (cellX * CaveEntranceResolver.CellSize) + CaveEntranceResolver.CellMargin;
        int lowY = (cellY * CaveEntranceResolver.CellSize) + CaveEntranceResolver.CellMargin;
        int span = CaveEntranceResolver.CellSize - (2 * CaveEntranceResolver.CellMargin);
        return DistanceSq(Math.Clamp(fromX, lowX, lowX + span - 1), Math.Clamp(fromY, lowY, lowY + span - 1), fromX, fromY);
    }

    private static long DistanceSq(int x, int y, int fromX, int fromY)
    {
        long dx = x - (long)fromX;
        long dy = y - (long)fromY;
        return (dx * dx) + (dy * dy);
    }
}
