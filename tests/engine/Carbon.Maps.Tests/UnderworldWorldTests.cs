// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The underworld as a world (ADR-227 D5, D6, D13): its chunks, its shafts and what is made ahead of a walker.</summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class UnderworldWorldTests
{
    private const ulong Seed = 1337UL;

    [Fact]
    public void Populate_InEitherOrder_MakesTheSameChunk()
    {
        UnderworldWorldGenerator first = new(Seed);
        UnderworldWorldGenerator second = new(Seed);
        (int X, int Y)[] chunks = [(0, 0), (1, 0), (-9, 4), (10, 10), (3, -7)];

        Chunk2D[] forward = [.. Array.ConvertAll(chunks, c => first.GenerateChunk(c.X, c.Y))];
        Chunk2D[] backward = new Chunk2D[chunks.Length];
        for (int i = chunks.Length - 1; i >= 0; i--)
        {
            backward[i] = second.GenerateChunk(chunks[i].X, chunks[i].Y);
        }

        for (int i = 0; i < chunks.Length; i++)
        {
            for (int y = 0; y < Chunk2D.Size; y++)
            {
                for (int x = 0; x < Chunk2D.Size; x++)
                {
                    forward[i].GetTile(x, y).Should().Be(backward[i].GetTile(x, y));
                }
            }

            forward[i].Props.Should().Equal(backward[i].Props);
        }
    }

    [Fact]
    public void Populate_AWarmChunkAgain_AllocatesNothing()
    {
        UnderworldWorldGenerator world = new(Seed);
        Chunk2D chunk = new(0, 0);

        AllocationResult window = AllocationProbe.Measure(8, warmupIterations: 16, i => world.PopulateChunk(chunk, i % 4, 2));

        window.Bytes.Should().Be(0);
    }

    [Fact]
    public void Shaft_OfEveryMine_IsTheTileOfItsAscent()
    {
        CavernWorldGenerator mines = new(Seed);
        UnderworldWorldGenerator below = new(Seed);
        int found = 0;
        for (int cellY = -2; cellY <= 2; cellY++)
        {
            for (int cellX = -2; cellX <= 2; cellX++)
            {
                bool mine = mines.TryGetDeepShaft(cellX, cellY, out (int TileX, int TileY) shaft);

                below.TryGetDeepShaft(cellX, cellY, out (int TileX, int TileY) ascent).Should().Be(mine);
                mine.Should().Be(mines.Caves.GetCell(cellX, cellY).Exists, "every mine has one shaft");
                ascent.Should().Be(shaft);
                found += mine ? 1 : 0;
            }
        }

        found.Should().BeGreaterThan(8);
    }

    [Fact]
    public void Streaming_TheCellOfAMine_BuildsTheShaftAboveAndTheAscentBelow()
    {
        CavernWorldGenerator mines = new(Seed);
        UnderworldWorldGenerator below = new(Seed);
        mines.Caves.TryFindNearest(0, 0, maxCellRadius: 9, out CaveEntranceSite site).Should().BeTrue();
        mines.TryGetDeepShaft(site.CellX, site.CellY, out (int TileX, int TileY) tile).Should().BeTrue();

        StructureKind above = BuiltAt(new ChunkWorld2D(mines), tile);
        StructureKind under = BuiltAt(new ChunkWorld2D(below), tile);

        above.Should().Be(StructureKind.DeepShaft);
        under.Should().Be(StructureKind.DeepAscent);
    }

    [Fact]
    public void Props_OverManyChunks_LeaveWaysOpenAndLandingsBareAndStandOnDryGround()
    {
        UnderworldRig rig = new(Seed);
        UnderworldWorldGenerator world = new(Seed);
        int solid = 0;
        for (int chunkY = -12; chunkY < 12; chunkY++)
        {
            for (int chunkX = -12; chunkX < 12; chunkX++)
            {
                foreach (MapProp prop in world.GenerateChunk(chunkX, chunkY).Props)
                {
                    int x = (chunkX * Chunk2D.Size) + prop.LocalTileX;
                    int y = (chunkY * Chunk2D.Size) + prop.LocalTileY;
                    UnderworldTile ground = rig.Ground.SampleTile(x, y);
                    ground.IsSolid.Should().BeFalse();
                    ground.Soil.Should().NotBe(UnderworldSoil.ShallowWater);
                    rig.Ground.IsLanding(x, y).Should().BeFalse();
                    if (prop.IsSolid)
                    {
                        solid++;
                        ground.Soil.Should().Be(UnderworldSoil.Floor, "nothing solid stands on a way");
                    }
                }
            }
        }

        solid.Should().BeGreaterThan(500);
    }

    [Fact]
    public void Props_OfTheShore_GrowBesideItsWater()
    {
        UnderworldRig rig = new(Seed);
        UnderworldWorldGenerator world = new(Seed);
        int reeds = 0;
        int beside = 0;
        for (int chunkY = -12; chunkY < 12; chunkY++)
        {
            for (int chunkX = -12; chunkX < 12; chunkX++)
            {
                foreach (MapProp prop in world.GenerateChunk(chunkX, chunkY).Props)
                {
                    if (prop.Type != MapPropKind.LightReeds)
                    {
                        continue;
                    }

                    int x = (chunkX * Chunk2D.Size) + prop.LocalTileX;
                    int y = (chunkY * Chunk2D.Size) + prop.LocalTileY;
                    reeds++;
                    (int X, int Y)[] sides = [(2, 0), (-2, 0), (0, 2), (0, -2)];
                    if (sides.Any(side => rig.Ground.SampleTile(x + side.X, y + side.Y).Soil
                            is UnderworldSoil.ShallowWater or UnderworldSoil.DeepWater))
                    {
                        beside++;
                    }
                }
            }
        }

        reeds.Should().BeGreaterThan(20);
        beside.Should().BeGreaterThan(reeds / 2, "reeds of light grow at the water");
    }

    [Fact]
    public void Props_ThatGrowBesideWater_NeverStandOnAWay()
    {
        UnderworldRig rig = new(Seed);
        int floor = 0;
        int way = 0;
        for (int y = -12 * Chunk2D.Size; y < 12 * Chunk2D.Size; y++)
        {
            for (int x = -12 * Chunk2D.Size; x < 12 * Chunk2D.Size; x++)
            {
                UnderworldTile tile = rig.Ground.SampleTile(x, y);
                if (!UnderworldScatter.TryPlaceByWater(Seed, x, y, in tile, 32f, rig.Ground, out _))
                {
                    continue;
                }

                floor += tile.Soil == UnderworldSoil.Floor ? 1 : 0;
                way += tile.Soil == UnderworldSoil.Way ? 1 : 0;
            }
        }

        floor.Should().BeGreaterThan(20);
        way.Should().Be(0);
    }

    [Fact]
    public void RegionAt_AWaterTile_StillNamesItsLand()
    {
        UnderworldWorldGenerator world = new(Seed);
        int water = 0;
        for (int y = -600; y < 600; y += 7)
        {
            for (int x = -600; x < 600; x += 7)
            {
                if (WaterWading.IsWater(world.SampleTile(x, y).Biome))
                {
                    water++;
                    world.RegionAt(x, y).Should().BeOneOf(
                        BiomeKind.GlowcapForest, BiomeKind.SunlessShore, BiomeKind.CrystalForest);
                }
            }
        }

        water.Should().BeGreaterThan(100);
    }

    [Fact]
    public void Walking_OnAtFullSpeed_MeetsNoCellThatWasNotMadeAhead()
    {
        const int Radius = 3;
        UnderworldWorldGenerator world = new(Seed);
        IAheadGenerator ahead = world;
        int crossed = 0;
        for (int centre = 0; centre < 60; centre++)
        {
            if (centre > 0)
            {
                for (int y = -Radius; y <= Radius; y++)
                {
                    (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(centre + Radius, y);
                    world.Cells.HasCell(cellX, cellY).Should().BeTrue(
                        "the chunk {0},{1} is about to load, and its cell was asked for a step ago", centre + Radius, y);
                    crossed++;
                    foreach (UnderworldYardSites ruins in world.Places.Cast<UnderworldYardSites>())
                    {
                        (int ruinX, int ruinY) = ruins.Grid.CellOfTile((centre + Radius) * Chunk2D.Size, y * Chunk2D.Size);
                        ruins.HasCell(ruinX, ruinY).Should().BeTrue(
                            "the ground of chunk {0},{1} asks for the {2} of cell {3},{4}", centre + Radius, y, ruins.Kind, ruinX, ruinY);
                    }
                }
            }

            ahead.PrewarmSites(centre, 0, Radius, stream: 1);
            System.Threading.SpinWait.SpinUntil(() => world.Prewarmer.IsIdle, TimeSpan.FromSeconds(30)).Should().BeTrue();
        }

        crossed.Should().BeGreaterThan(300);
        ahead.StopBackgroundBuilds(TimeSpan.FromSeconds(5)).Should().BeTrue();
    }

    private static StructureKind BuiltAt(ChunkWorld2D world, (int TileX, int TileY) tile)
    {
        CavePortalStreamer streamer = new(world);
        _ = streamer.EnsureCellForChunk(Chunk2D.ToChunkCoord(tile.TileX), Chunk2D.ToChunkCoord(tile.TileY));
        return world.Buildings.TryGetStructure(tile.TileX, tile.TileY, out StructureTile built) ? built.Type : StructureKind.None;
    }
}
