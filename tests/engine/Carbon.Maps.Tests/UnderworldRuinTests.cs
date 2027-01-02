// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Carbon.Maps.Underworld;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// The ruins of the underworld (ADR-227 D12): there are some, each is walked into, and none stands on a way, a lake or lava,
/// but for the great temple of a lair, whose gates leave the ways through it open.
/// </summary>
public sealed class UnderworldRuinTests
{
    // Wide enough to hold any ruin and ways past it.
    private const int Window = 48;

    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(987654321UL)]
    public void Ruins_OverManyCells_AreOfBothKindsInEveryLayout(ulong seed)
    {
        UnderworldRig rig = new(seed);
        foreach (UnderworldRuinSites kind in rig.Ground.Ruins.OfType<UnderworldRuinSites>())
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

    // Flooded over the chunks the generator makes, veins and all: walls, furniture and solid props closed.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(987654321UL)]
    public void EveryChestAndWriting_IsReachedOnFootFromAWay(ulong seed)
    {
        UnderworldRig rig = new(seed);
        UnderworldWorldGenerator world = new(seed);
        foreach (UnderworldYardSites kind in rig.Ground.Ruins)
        {
            foreach (PlaceSite site in SitesOf(kind, CellsFor(kind, 4)))
            {
                List<VillagePlacement> pieces = [];
                kind.Expand(in site, pieces);
                Reached(rig, world, kind, in site, pieces).Should().BeTrue("the {0} at {1},{2} is walked into", kind.Kind, site.TileX, site.TileY);
            }
        }
    }

    [Theory]
    [InlineData(1337UL)]
    [InlineData(987654321UL)]
    public void NothingOfARuin_StandsOnAWayOrALanding(ulong seed)
    {
        UnderworldRig rig = new(seed);
        foreach (UnderworldYardSites kind in rig.Ground.Ruins)
        {
            foreach (PlaceSite site in SitesOf(kind, CellsFor(kind, 6)))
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
        foreach (UnderworldRuinSites kind in rig.Ground.Ruins.OfType<UnderworldRuinSites>())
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
    [InlineData(987654321UL)]
    public void Ruins_OfDifferentKinds_NeverShareATile(ulong seed)
    {
        UnderworldRig rig = new(seed);
        foreach (UnderworldYardSites kind in rig.Ground.Ruins)
        {
            foreach (PlaceSite site in SitesOf(kind, CellsFor(kind, 8)))
            {
                List<VillagePlacement> pieces = [];
                kind.Expand(in site, pieces);
                foreach (VillagePlacement piece in pieces)
                {
                    rig.Ground.Ruins.Where(other => other != kind).Should().NotContain(
                        other => other.IsYard(piece.X, piece.Y), "the {0} at {1},{2} is alone", kind.Kind, site.TileX, site.TileY);
                }
            }
        }
    }

    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    public void AGreatTemple_StandsRoundEveryLair_AndLeavesTheKeeperAndTheWalkRoundItFree(ulong seed)
    {
        UnderworldRig rig = new(seed);
        GreatTempleSites temples = rig.Ground.GreatTemples;
        HashSet<int> layouts = [];
        for (int cellY = -2; cellY < 2; cellY++)
        {
            for (int cellX = -2; cellX < 2; cellX++)
            {
                bool lair = rig.Lairs.TryGet(cellX, cellY, out (int TileX, int TileY) tile);
                PlaceSite site = temples.GetCell(cellX, cellY);
                site.Exists.Should().Be(lair);
                if (!lair)
                {
                    continue;
                }

                (site.TileX, site.TileY).Should().Be(tile);
                _ = layouts.Add(site.Variant % RuinLayouts.CountOf(PlaceKind.GreatTemple));
                List<VillagePlacement> pieces = [];
                temples.Expand(in site, pieces);
                pieces.Should().Contain(p => p.Type == StructureKind.OldChest).And.Contain(p => p.Type == StructureKind.RunedStone);
                pieces.Count(p => p.Type == StructureKind.RuinedWall).Should().BeGreaterThan(30, "it is a large one");
                pieces.Should().OnlyContain(p => Apart(p, site) > UnderworldGround.LandingTiles, "the middle is the keeper's");
                pieces.Should().OnlyContain(p => Apart(p, site) <= 11);
                AssertTheWalkRoundIsLevel(rig, in site);
            }
        }

        layouts.Should().HaveCount(RuinLayouts.CountOf(PlaceKind.GreatTemple));
    }

    private static void AssertTheWalkRoundIsLevel(UnderworldRig rig, in PlaceSite site)
    {
        int reach = 11 + RuinLayouts.GreatYard;
        for (int dy = -reach; dy <= reach; dy++)
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) > 11)
                {
                    UnderworldTile ground = rig.Ground.SampleTile(site.TileX + dx, site.TileY + dy);
                    (ground.IsSolid || ground.HeightLevel != 0).Should().BeFalse("the walk round is level floor");
                }
            }
        }
    }

    private static int Apart(VillagePlacement piece, PlaceSite site) =>
        Math.Max(Math.Abs(piece.X - site.TileX), Math.Abs(piece.Y - site.TileY));

    // A lair cell is as wide as eight ruin cells, and costs the plans of several mines.
    private static int CellsFor(UnderworldYardSites kind, int cells) => kind is GreatTempleSites ? 2 : cells;

    private static IEnumerable<PlaceSite> SitesOf(UnderworldYardSites kind, int cells)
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

    private static bool Reached(UnderworldRig rig, UnderworldWorldGenerator world, UnderworldYardSites kind, in PlaceSite site, List<VillagePlacement> pieces)
    {
        int left = site.TileX - Window;
        int top = site.TileY - Window;
        HashSet<(int, int)> closed = [];
        List<(int X, int Y)> targets = [];
        foreach (VillagePlacement piece in pieces)
        {
            if (piece.Type is StructureKind.RuinedWall or StructureKind.OldChest or StructureKind.MinerCache or
                StructureKind.RunedStone or StructureKind.SupplyCrates or StructureKind.RoofPillar or StructureKind.AltarSlab or
                StructureKind.HomeHearth or StructureKind.RootColumn or StructureKind.EmberBowl or StructureKind.GatePillar or
                StructureKind.MinersShelter or StructureKind.LeftThing or StructureKind.KneelingFigure)
            {
                _ = closed.Add((piece.X, piece.Y));
            }

            if (piece.Type is StructureKind.OldChest or StructureKind.MinerCache or StructureKind.RunedStone)
            {
                targets.Add((piece.X, piece.Y));
            }
        }

        targets.Should().NotBeEmpty();
        Dictionary<(int X, int Y), MapTile> ground = [];
        for (int chunkY = Chunk2D.ToChunkCoord(top); chunkY <= Chunk2D.ToChunkCoord(top + (2 * Window)); chunkY++)
        {
            for (int chunkX = Chunk2D.ToChunkCoord(left); chunkX <= Chunk2D.ToChunkCoord(left + (2 * Window)); chunkX++)
            {
                Chunk2D chunk = world.GenerateChunk(chunkX, chunkY);
                for (int y = 0; y < Chunk2D.Size; y++)
                {
                    for (int x = 0; x < Chunk2D.Size; x++)
                    {
                        ground[((chunkX * Chunk2D.Size) + x, (chunkY * Chunk2D.Size) + y)] = chunk.GetTile(x, y);
                    }
                }

                foreach (MapProp prop in chunk.Props)
                {
                    int x = (chunkX * Chunk2D.Size) + prop.LocalTileX;
                    int y = (chunkY * Chunk2D.Size) + prop.LocalTileY;
                    kind.Covers(in site, x, y).Should().BeFalse("no {0} stands in the ruin at {1},{2}", prop.Type, x, y);
                    if (prop.IsSolid)
                    {
                        _ = closed.Add((x, y));
                    }
                }
            }
        }

        // From the way tiles that lie outside every yard.
        Queue<(int X, int Y)> open = new();
        HashSet<(int, int)> seen = [];
        for (int y = top; y <= top + (2 * Window); y++)
        {
            for (int x = left; x <= left + (2 * Window); x++)
            {
                if (!ground[(x, y)].IsSolid && !kind.Covers(in site, x, y) && !closed.Contains((x, y)) && rig.Ground.SampleTile(x, y).Soil == UnderworldSoil.Way)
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
                if (Math.Abs(next.X - left - Window) > Window || Math.Abs(next.Y - top - Window) > Window ||
                    closed.Contains(next) || ground[next].IsSolid || !seen.Add(next))
                {
                    continue;
                }

                open.Enqueue(next);
            }
        }

        // The keeper's place of a great temple is walked to as well.
        if (kind is GreatTempleSites && !seen.Contains((site.TileX, site.TileY)))
        {
            return false;
        }

        return targets.TrueForAll(t => seen.Contains((t.X + 1, t.Y)) || seen.Contains((t.X - 1, t.Y)) ||
            seen.Contains((t.X, t.Y + 1)) || seen.Contains((t.X, t.Y - 1)));
    }
}
