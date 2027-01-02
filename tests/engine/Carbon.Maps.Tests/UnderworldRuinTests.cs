// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Carbon.Maps.Underworld;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The homes and camps of the underworld (ADR-227 D12): there are some, each is walked into, and none stands on a way, a lake or lava.</summary>
public sealed class UnderworldRuinTests
{
    private const int Cell = UnderworldRuinSites.Cell;

    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(987654321UL)]
    public void Ruins_OverManyCells_AreOfBothKindsInEveryLayout(ulong seed)
    {
        UnderworldRig rig = new(seed);
        foreach (UnderworldRuinSites kind in rig.Ground.Ruins)
        {
            HashSet<int> layouts = [];
            int found = 0;
            foreach (PlaceSite site in SitesOf(kind, 8))
            {
                found++;
                _ = layouts.Add(site.Variant % RuinLayouts.CountOf(kind.Kind));
            }

            found.Should().BeGreaterThan(20, "{0} are not rare", kind.Kind);
            layouts.Should().HaveCount(RuinLayouts.CountOf(kind.Kind));
        }
    }

    // Flooded over the ground alone, walls and furniture closed, from a way to every chest and writing.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(987654321UL)]
    public void EveryChestAndWriting_IsReachedOnFootFromAWay(ulong seed)
    {
        UnderworldRig rig = new(seed);
        foreach (UnderworldRuinSites kind in rig.Ground.Ruins)
        {
            foreach (PlaceSite site in SitesOf(kind, 4))
            {
                List<VillagePlacement> pieces = [];
                kind.Expand(in site, pieces);
                Reached(rig, kind, in site, pieces).Should().BeTrue("the {0} at {1},{2} is walked into", kind.Kind, site.TileX, site.TileY);
            }
        }
    }

    [Theory]
    [InlineData(1337UL)]
    [InlineData(987654321UL)]
    public void NothingOfARuin_StandsOnAWayOrALanding(ulong seed)
    {
        UnderworldRig rig = new(seed);
        foreach (UnderworldRuinSites kind in rig.Ground.Ruins)
        {
            foreach (PlaceSite site in SitesOf(kind, 6))
            {
                List<VillagePlacement> pieces = [];
                kind.Expand(in site, pieces);
                foreach (VillagePlacement piece in pieces)
                {
                    (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(piece.X, piece.Y);
                    UnderworldCell cell = rig.Cells.GetCell(cellX, cellY);
                    rig.Ground.IsLanding(piece.X, piece.Y).Should().BeFalse();
                    UnderworldGround.PassesAny(
                        in cell, new System.Numerics.Vector2(piece.X + 0.5f, piece.Y + 0.5f), UnderworldGround.WayHalfWidth)
                        .Should().BeFalse("{0} at {1},{2} would stand on a way", piece.Type, piece.X, piece.Y);
                }
            }
        }
    }

    // Asked of the lakes themselves: a yard is laid level, so the ground no longer tells what it covered.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(987654321UL)]
    public void NoRuin_IsLaidOverALakeOrLava(ulong seed)
    {
        UnderworldRig rig = new(seed);
        UnderworldLakes lakes = new(seed, rig.Ground.Regions);
        foreach (UnderworldRuinSites kind in rig.Ground.Ruins)
        {
            foreach (PlaceSite site in SitesOf(kind, 6))
            {
                for (int y = site.TileY - 9; y <= site.TileY + 9; y++)
                {
                    for (int x = site.TileX - 9; x <= site.TileX + 9; x++)
                    {
                        if (!kind.Covers(in site, x, y))
                        {
                            continue;
                        }

                        UnderworldRegion region = rig.Ground.Regions.RegionAt(x, y, out float seaBorder);
                        lakes.TryGet(x, y, region, seaBorder, out _).Should().BeFalse(
                            "the {0} at {1},{2} covers the lake at {3},{4}", kind.Kind, site.TileX, site.TileY, x, y);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(1337UL)]
    public void RuinsOfTheTwoKinds_NeverShareATile(ulong seed)
    {
        UnderworldRig rig = new(seed);
        UnderworldRuinSites homes = rig.Ground.Ruins[0];
        UnderworldRuinSites camps = rig.Ground.Ruins[1];
        foreach (PlaceSite site in SitesOf(camps, 8))
        {
            List<VillagePlacement> pieces = [];
            camps.Expand(in site, pieces);
            foreach (VillagePlacement piece in pieces)
            {
                homes.IsYard(piece.X, piece.Y).Should().BeFalse();
            }
        }
    }

    private static IEnumerable<PlaceSite> SitesOf(UnderworldRuinSites kind, int cells)
    {
        for (int y = -cells; y < cells; y++)
        {
            for (int x = -cells; x < cells; x++)
            {
                PlaceSite site = kind.GetCell(x, y);
                if (site.Exists)
                {
                    kind.Grid.CellOfTile(site.TileX, site.TileY).Should().Be((x, y));
                    yield return site;
                }
            }
        }
    }

    private static bool Reached(UnderworldRig rig, UnderworldRuinSites kind, in PlaceSite site, List<VillagePlacement> pieces)
    {
        (int cellX, int cellY) = kind.Grid.CellOfTile(site.TileX, site.TileY);
        int left = cellX * Cell;
        int top = cellY * Cell;
        HashSet<(int, int)> closed = [];
        List<(int X, int Y)> targets = [];
        foreach (VillagePlacement piece in pieces)
        {
            if (piece.Type is StructureKind.RuinedWall or StructureKind.OldChest or StructureKind.MinerCache or
                StructureKind.RunedStone or StructureKind.SupplyCrates)
            {
                _ = closed.Add((piece.X, piece.Y));
            }

            if (piece.Type is StructureKind.OldChest or StructureKind.MinerCache or StructureKind.RunedStone)
            {
                targets.Add((piece.X, piece.Y));
            }
        }

        targets.Should().NotBeEmpty();

        // From the way tiles of the cell that lie outside every yard.
        Queue<(int X, int Y)> open = new();
        HashSet<(int, int)> seen = [];
        for (int y = top; y < top + Cell; y++)
        {
            for (int x = left; x < left + Cell; x++)
            {
                if (rig.Ground.SampleTile(x, y).Soil == UnderworldSoil.Way && !kind.Covers(in site, x, y) && !closed.Contains((x, y)))
                {
                    open.Enqueue((x, y));
                    _ = seen.Add((x, y));
                }
            }
        }

        while (open.TryDequeue(out (int X, int Y) at))
        {
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                (int X, int Y) next = (at.X + dx, at.Y + dy);
                if (next.X < left || next.X >= left + Cell || next.Y < top || next.Y >= top + Cell || closed.Contains(next) ||
                    rig.Ground.SampleTile(next.X, next.Y).IsSolid || !seen.Add(next))
                {
                    continue;
                }

                open.Enqueue(next);
            }
        }

        return targets.TrueForAll(t => seen.Contains((t.X + 1, t.Y)) || seen.Contains((t.X - 1, t.Y)) ||
            seen.Contains((t.X, t.Y + 1)) || seen.Contains((t.X, t.Y - 1)));
    }
}
