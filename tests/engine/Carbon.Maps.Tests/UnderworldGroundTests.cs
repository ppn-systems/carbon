// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The ground of the underworld (ADR-227 D5, D6): its landings, the ways that join them, and its four lands.</summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class UnderworldGroundTests
{
    private const int Size = CaveEntranceResolver.CellSize;

    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    public void Landing_OfEveryCell_IsLevelOpenFloorUnderItsMinesShaft(ulong seed)
    {
        UnderworldRig rig = new(seed);
        int ascents = 0;
        for (int cy = -2; cy <= 2; cy++)
        {
            for (int cx = -2; cx <= 2; cx++)
            {
                UnderworldCell cell = rig.Cells.GetCell(cx, cy);
                DeepShaftSite shaft = rig.Shafts.GetCell(cx, cy);
                cell.HasAscent.Should().Be(shaft.Exists);
                if (shaft.Exists)
                {
                    ascents++;
                    (cell.HubX, cell.HubY).Should().Be((shaft.TileX, shaft.TileY), "the ascent stands under the shaft");
                }

                for (int dy = -UnderworldGround.LandingTiles; dy <= UnderworldGround.LandingTiles; dy++)
                {
                    for (int dx = -UnderworldGround.LandingTiles; dx <= UnderworldGround.LandingTiles; dx++)
                    {
                        UnderworldTile tile = rig.Ground.SampleTile(cell.HubX + dx, cell.HubY + dy);
                        (tile.Soil, tile.HeightLevel).Should().Be((UnderworldSoil.Way, 0));
                    }
                }
            }
        }

        ascents.Should().BeGreaterThan(5);
    }

    // Only the ways count here, so this fails when a gate no longer joins two cells.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(987654321UL)]
    [InlineData(7UL)]
    [InlineData(99UL)]
    [InlineData(20260101UL)]
    public void Ways_AcrossSeveralCells_LeadFromOneHubToEveryOther(ulong seed)
    {
        UnderworldRig rig = new(seed);
        const int First = -1;
        const int Cells = 3;
        const int Span = Cells * Size;
        bool[] way = new bool[Span * Span];
        for (int y = 0; y < Span; y++)
        {
            for (int x = 0; x < Span; x++)
            {
                way[(y * Span) + x] = rig.Ground.SampleTile((First * Size) + x, (First * Size) + y).Soil == UnderworldSoil.Way;
            }
        }

        bool[] reached = Flood(way, Span, At(rig.Cells.GetCell(0, 0)));

        for (int cy = First; cy < First + Cells; cy++)
        {
            for (int cx = First; cx < First + Cells; cx++)
            {
                reached[At(rig.Cells.GetCell(cx, cy))].Should().BeTrue("the hub of cell {0},{1} is joined", cx, cy);
            }
        }

        static int At(in UnderworldCell cell) => ((cell.HubY - (First * Size)) * Span) + cell.HubX - (First * Size);
    }

    // The generator promises the floor within a way's half width and on every landing, and nothing past it: the ragged
    // widening comes and goes, so a lake may begin at the very next tile.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(987654321UL)]
    [InlineData(7UL)]
    [InlineData(99UL)]
    [InlineData(20260101UL)]
    public void Ways_AndTheLandingsUnderTheAscents_HoldNoLavaThoughItMayLieRightBesideThem(ulong seed)
    {
        UnderworldRig rig = new(seed);
        List<(int X, int Y)> lava = [];
        int walked = 0;
        for (int cy = -2; cy <= 2; cy++)
        {
            for (int cx = -2; cx <= 2; cx++)
            {
                UnderworldCell cell = rig.Cells.GetCell(cx, cy);
                for (int y = cy * Size; y < (cy + 1) * Size; y++)
                {
                    for (int x = cx * Size; x < (cx + 1) * Size; x++)
                    {
                        Vector2 middle = new(x + 0.5f, y + 0.5f);
                        bool promised = rig.Ground.IsLanding(x, y) ||
                            cell.Ways.Any(way => way.Passes(middle, UnderworldGround.WayHalfWidth));
                        if (!promised)
                        {
                            continue;
                        }

                        walked++;
                        if (rig.Ground.SampleTile(x, y).Soil == UnderworldSoil.Lava)
                        {
                            lava.Add((x, y));
                        }
                    }
                }
            }
        }

        walked.Should().BeGreaterThan(5000);
        lava.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(7UL)]
    public void LavaShore_FromAnyLavaTile_FindsAnEdgeWithinReach(ulong seed)
    {
        ChunkWorld2D world = new(new UnderworldWorldGenerator(seed), tileSize: 32f);
        int sampled = 0;
        List<(int X, int Y)> stranded = [];
        for (int y = -600; y < 600; y += 5)
        {
            for (int x = -600; x < 600; x += 5)
            {
                if (!world.Ground.PeekTile(x, y).IsLava)
                {
                    continue;
                }

                sampled++;
                Vector2 middle = TileSpace.Middle(x, y, world.TileSize);
                if (LavaShore.IsInLava(world, LavaShore.Ashore(world, middle)))
                {
                    stranded.Add((x, y));
                }
            }
        }

        sampled.Should().BeGreaterThan(200);
        stranded.Should().BeEmpty();
    }

    [Fact]
    public void Gate_OfABorder_IsWideAndOpenOnBothSidesOfIt()
    {
        UnderworldRig rig = new(1337UL);
        for (int cell = -3; cell <= 3; cell++)
        {
            int west = (int)UnderworldGate.West(1337UL, cell, 2).Y;
            int north = (int)UnderworldGate.North(1337UL, cell, 2).X;
            for (int along = -2; along <= 2; along++)
            {
                for (int across = -1; across <= 0; across++)
                {
                    rig.Ground.SampleTile((cell * Size) + across, west + along).Soil.Should().Be(UnderworldSoil.Way);
                    rig.Ground.SampleTile(north + along, (2 * Size) + across).Soil.Should().Be(UnderworldSoil.Way);
                }
            }
        }
    }

    [Fact]
    public void SampleTile_InAnyOrder_GivesTheSameGround()
    {
        UnderworldRig forth = new(4242UL);
        UnderworldRig back = new(4242UL);
        List<(int X, int Y)> tiles = [];
        for (int i = 0; i < 4096; i++)
        {
            tiles.Add(((i * 37 % 1300) - 650, (i * 91 % 1300) - 650));
        }

        List<UnderworldTile> expected = tiles.ConvertAll(t => forth.Ground.SampleTile(t.X, t.Y));
        tiles.Reverse();
        List<UnderworldTile> actual = tiles.ConvertAll(t => back.Ground.SampleTile(t.X, t.Y));
        actual.Reverse();

        actual.Should().Equal(expected);
    }

    [Fact]
    public void Lands_OverAWideArea_AreAllThereAndHoldTheirOwnGround()
    {
        UnderworldRig rig = new(1337UL);
        int[] lands = new int[4];
        int[] soils = new int[Enum.GetValues<UnderworldSoil>().Length];
        int tiles = 0;
        for (int y = -2000; y < 2000; y += 7)
        {
            for (int x = -2000; x < 2000; x += 7)
            {
                UnderworldRegion land = rig.Ground.Regions.RegionAt(x, y);
                lands[(int)land]++;
                tiles++;
            }
        }

        for (int y = -640; y < 640; y += 2)
        {
            for (int x = -640; x < 640; x += 2)
            {
                UnderworldTile tile = rig.Ground.SampleTile(x, y);
                soils[(int)tile.Soil]++;
                tile.Region.Should().Be(rig.Ground.Regions.RegionAt(x, y));
            }
        }

        foreach (int land in lands)
        {
            land.Should().BeGreaterThan(tiles / 10, "no land is a rarity");
        }

        soils.Should().OnlyContain(count => count > 0);
    }

    [Fact]
    public void Lakes_OfEachLand_AreWaterOrLavaAsTheLandAsks()
    {
        UnderworldRig rig = new(1337UL);
        int[] tiles = new int[4];
        int[] water = new int[4];
        int[] lava = new int[4];
        for (int y = -1600; y < 1600; y += 4)
        {
            for (int x = -1600; x < 1600; x += 4)
            {
                UnderworldTile tile = rig.Ground.SampleTile(x, y);
                int land = (int)tile.Region;
                tiles[land]++;
                water[land] += tile.Soil is UnderworldSoil.ShallowWater or UnderworldSoil.DeepWater ? 1 : 0;
                lava[land] += tile.Soil == UnderworldSoil.Lava ? 1 : 0;
            }
        }

        double shore = Share(water, tiles, UnderworldRegion.SunlessShore);
        Share(water, tiles, UnderworldRegion.SeaOfFire).Should().Be(0);
        Share(lava, tiles, UnderworldRegion.SeaOfFire).Should().BeGreaterThan(0.08);
        foreach (UnderworldRegion land in (ReadOnlySpan<UnderworldRegion>)
            [UnderworldRegion.GlowcapForest, UnderworldRegion.SunlessShore, UnderworldRegion.CrystalForest])
        {
            Share(water, tiles, land).Should().BeGreaterThan(0.03, "{0} has lakes", land);
            Share(lava, tiles, land).Should().BeInRange(0.001, 0.03, "{0} has a few small pools", land);
        }

        shore.Should().BeGreaterThan(2 * Share(water, tiles, UnderworldRegion.GlowcapForest), "the largest lakes lie there");
        shore.Should().BeGreaterThan(2 * Share(water, tiles, UnderworldRegion.CrystalForest));
    }

    // A circle's rim, counted in tile sides, is 4.5 times the root of its area; bays, spits and islands make it longer.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(7UL)]
    public void Lakes_OfTheUnderworld_AreUnevenInShape(ulong seed)
    {
        UnderworldRig rig = new(seed);
        const int Span = 900;
        bool[] water = new bool[Span * Span];
        for (int y = 0; y < Span; y++)
        {
            for (int x = 0; x < Span; x++)
            {
                water[(y * Span) + x] = rig.Ground.SampleTile(x - (Span / 2), y - (Span / 2)).Soil
                    is UnderworldSoil.ShallowWater or UnderworldSoil.DeepWater;
            }
        }

        bool[] seen = new bool[water.Length];
        List<double> unevenness = [];
        for (int at = 0; at < water.Length; at++)
        {
            if (!water[at] || seen[at])
            {
                continue;
            }

            bool[] body = Flood(water, Span, at);
            int area = 0;
            int rim = 0;
            bool whole = true;
            for (int i = 0; i < body.Length; i++)
            {
                if (!body[i])
                {
                    continue;
                }

                seen[i] = true;
                area++;
                int x = i % Span;
                int y = i / Span;
                if (x == 0 || y == 0 || x == Span - 1 || y == Span - 1)
                {
                    whole = false;
                    continue;
                }

                rim += (water[i - 1] ? 0 : 1) + (water[i + 1] ? 0 : 1) + (water[i - Span] ? 0 : 1) + (water[i + Span] ? 0 : 1);
            }

            if (whole && area >= 300)
            {
                unevenness.Add(rim / Math.Sqrt(area));
            }
        }

        unevenness.Should().NotBeEmpty();
        unevenness.Average().Should().BeGreaterThan(5.4);
    }

    // A lake cut off by the border would put deep water right against the Sea of Fire.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    public void Lakes_BesideTheSeaOfFire_EndInAShoreOfTheirOwn(ulong seed)
    {
        UnderworldRig rig = new(seed);
        const int Reach = 2;
        int deepNear = 0;
        for (int y = -1200; y < 1200; y += 3)
        {
            for (int x = -1200; x < 1200; x += 3)
            {
                if (rig.Ground.SampleTile(x, y).Soil != UnderworldSoil.DeepWater)
                {
                    continue;
                }

                for (int dy = -Reach; dy <= Reach; dy++)
                {
                    for (int dx = -Reach; dx <= Reach; dx++)
                    {
                        deepNear += rig.Ground.Regions.RegionAt(x + dx, y + dy) == UnderworldRegion.SeaOfFire ? 1 : 0;
                    }
                }
            }
        }

        deepNear.Should().Be(0);
    }

    // A dry tile walled in by water or by lava is a hole in a lake. Round lakes that overlap leave a few; a shore that jumps
    // along the Sea of Fire leaves many times more.
    [Fact]
    public void Lakes_OverAWideArea_HaveHardlyAHoleInThem()
    {
        UnderworldRig rig = new(1337UL);
        const int Span = 1200;
        const int Overlaps = 10;
        bool[] filled = new bool[Span * Span];
        for (int y = 0; y < Span; y++)
        {
            for (int x = 0; x < Span; x++)
            {
                filled[(y * Span) + x] = rig.Ground.SampleTile(x - (Span / 2), y - (Span / 2)).Soil
                    is UnderworldSoil.ShallowWater or UnderworldSoil.DeepWater or UnderworldSoil.Lava;
            }
        }

        int holes = 0;
        for (int y = 1; y < Span - 1; y++)
        {
            for (int x = 1; x < Span - 1; x++)
            {
                int at = (y * Span) + x;
                holes += !filled[at] && filled[at - 1] && filled[at + 1] && filled[at - Span] && filled[at + Span] ? 1 : 0;
            }
        }

        holes.Should().BeLessThanOrEqualTo(Overlaps);
    }

    private static double Share(int[] of, int[] tiles, UnderworldRegion land) => (double)of[(int)land] / tiles[(int)land];

    [Fact]
    public void SampleTile_OfAKnownCell_AllocatesNothing()
    {
        UnderworldRig rig = new(1337UL);
        _ = rig.Cells.GetCell(0, 0);

        AllocationResult window = AllocationProbe.Measure(8, warmupIterations: 16, i =>
        {
            for (int y = 0; y < Chunk2D.Size; y++)
            {
                for (int x = 0; x < Chunk2D.Size; x++)
                {
                    _ = rig.Ground.SampleTile((i * Chunk2D.Size) + x, y);
                }
            }
        });

        window.Bytes.Should().Be(0);
    }

    private static bool[] Flood(bool[] open, int span, int from)
    {
        bool[] reached = new bool[open.Length];
        reached[from] = open[from];
        Queue<int> next = new([from]);
        while (next.TryDequeue(out int at))
        {
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(-1, 0), (1, 0), (0, -1), (0, 1)])
            {
                int x = (at % span) + dx;
                int y = (at / span) + dy;
                if ((uint)x < span && (uint)y < span && open[(y * span) + x] && !reached[(y * span) + x])
                {
                    reached[(y * span) + x] = true;
                    next.Enqueue((y * span) + x);
                }
            }
        }

        return reached;
    }
}
