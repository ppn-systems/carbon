// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The balloons moored out in the country (ADR-187 D10 to D12).</summary>
public sealed class WildBalloonTests
{
    private const ulong Seed = 1337UL;

    private static readonly ProceduralWorldGenerator s_generator = new(Seed, structures: TestStructures.Shipped);

    private static readonly (int X, int Y)[] s_cells =
        [.. from y in Enumerable.Range(-2, 4) from x in Enumerable.Range(-2, 4) select (x, y)];

    [Fact]
    public void Cells_AskedInAnotherOrderByAnotherWorld_AnswerTheSame()
    {
        ProceduralWorldGenerator other = new(Seed, structures: TestStructures.Shipped);

        WildBalloonSite[] forward = [.. s_cells.Select(c => s_generator.Balloons.GetCell(c.X, c.Y))];
        WildBalloonSite[] backward = [.. s_cells.Reverse().Select(c => other.Balloons.GetCell(c.X, c.Y)).Reverse()];

        backward.Should().Equal(forward);
    }

    [Fact]
    public void Balloons_StandFarApartFromEachOtherAndFromTheSpawn()
    {
        List<(int X, int Y)> balloons = Sites();
        balloons.Count.Should().BeGreaterThan(s_cells.Length / 2, "a cell without a fit is the exception");
        balloons.Add(s_generator.SpawnTile);

        for (int i = 0; i < balloons.Count; i++)
        {
            for (int j = i + 1; j < balloons.Count; j++)
            {
                Distance(balloons[i], balloons[j]).Should().BeGreaterThanOrEqualTo(WildBalloonResolver.MinSpacing);
            }
        }
    }

    [Fact]
    public void Balloons_StandOnFlatDryGroundOutsideEveryVillageCaveAndRiver()
    {
        foreach ((int x, int y) in Sites())
        {
            byte level = s_generator.SampleTile(x, y).HeightLevel;
            for (int dy = -WildBalloonResolver.PadReach; dy <= WildBalloonResolver.PadReach; dy++)
            {
                for (int dx = -WildBalloonResolver.PadReach; dx <= WildBalloonResolver.PadReach; dx++)
                {
                    MapTile tile = s_generator.SampleTile(x + dx, y + dy);
                    tile.IsSolid.Should().BeFalse();
                    tile.HeightLevel.Should().Be(level);
                    tile.Biome.Should().NotBe(BiomeKind.ShallowWater).And.NotBe(BiomeKind.DeepOcean);
                }
            }

            s_generator.Landmarks.IsNearAny(x, y, WildBalloonResolver.VillageClearance).Should().BeFalse();
            s_generator.Caves.TryGetNearTile(x, y, WildBalloonResolver.CaveClearance, out _).Should().BeFalse();
            s_generator.Rivers.GetDistance(x, y).Should().BeGreaterThanOrEqualTo(WildBalloonResolver.RiverClearance);
        }
    }

    [Fact]
    public void Peek_OfACellNobodyAskedFor_FindsNothing_AndResolvesNothing()
    {
        WildBalloonResolver balloons = new ProceduralWorldGenerator(Seed, structures: TestStructures.Shipped).Balloons;
        (int x, int y) = Sites()[0];
        (int cellX, int cellY) = WildBalloonResolver.CellOfTile(x, y);

        balloons.TryPeekSiteIn(x, y, x, y, out _).Should().BeFalse();
        balloons.HasCell(cellX, cellY).Should().BeFalse();

        _ = balloons.GetCell(cellX, cellY);
        balloons.TryPeekSiteIn(x, y, x, y, out WildBalloonSite site).Should().BeTrue();
        (site.TileX, site.TileY).Should().Be((x, y));
        balloons.TryPeekSiteIn(x + 1, y, x + 32, y + 32, out _).Should().BeFalse();
    }

    [Fact]
    public async Task Prewarm_AsksForACellWellBeforeItsChunksLoad()
    {
        ProceduralWorldGenerator generator = new(Seed, structures: TestStructures.Shipped);
        (int x, int y) = Sites()[0];
        (int cellX, int cellY) = WildBalloonResolver.CellOfTile(x, y);
        // West of where the cell's balloon may stand: farther than the chunks reach, within the look ahead.
        int west = (cellX * WildBalloonResolver.CellTiles) + WildBalloonResolver.CellMargin - 250;
        int middle = (cellY * WildBalloonResolver.CellTiles) + (WildBalloonResolver.CellTiles / 2);

        generator.PrewarmSites(Chunk2D.ToChunkCoord(west), Chunk2D.ToChunkCoord(middle), chunkRadius: 4, stream: 0);
        foreach (Task running in generator.Sites.Running())
        {
            await Eventually.CompletesAsync(running, "the prewarm drains its queue").ConfigureAwait(true);
        }

        generator.Balloons.HasCell(cellX, cellY).Should().BeTrue();
    }

    [Fact]
    public void DistanceFromLand_ToTheNearestBalloon_IsAFewHundredTiles()
    {
        List<(int X, int Y)> balloons = Sites();
        balloons.Add(s_generator.SpawnTile);
        Random random = new(5);
        List<double> distances = [];

        // Only well inside the cells asked, so no nearer balloon can be missed.
        while (distances.Count < 200)
        {
            (int X, int Y) at = (random.Next(-WildBalloonResolver.CellTiles, WildBalloonResolver.CellTiles),
                random.Next(-WildBalloonResolver.CellTiles, WildBalloonResolver.CellTiles));
            if (s_generator.SampleTile(at.X, at.Y).Biome is not (BiomeKind.ShallowWater or BiomeKind.DeepOcean))
            {
                distances.Add(balloons.Min(b => Distance(at, b)));
            }
        }

        distances.Sort();
        distances[distances.Count / 2].Should().BeInRange(400d, 700d);
    }

    [Fact]
    public void AChunkWithABalloon_HasItOwnedByTheWorld_AndNothingGrowsInItsCamp()
    {
        (int x, int y) = Sites()[0];
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed, structures: TestStructures.Shipped));
        GeneratedSiteStreamer streamer = new(world);
        int chunkX = Chunk2D.ToChunkCoord(x);
        int chunkY = Chunk2D.ToChunkCoord(y);

        _ = streamer.EnsureAround(chunkX, chunkY, 1);
        _ = streamer.EnsureAround(chunkX, chunkY, 1);

        world.Buildings.TryGetStructure(x, y, out StructureTile standing).Should().BeTrue();
        standing.Type.Should().Be(StructureKind.AirshipBalloon);
        world.Records.TryGetRecord(x, y, out StructureRecord record).Should().BeTrue();
        record.OwnerId.Should().Be(StructureOwners.World);
        for (int dy = -WildBalloonResolver.CampReach; dy <= WildBalloonResolver.CampReach; dy++)
        {
            for (int dx = -WildBalloonResolver.CampReach; dx <= WildBalloonResolver.CampReach; dx++)
            {
                world.Props.HasActivePropAt(x + dx, y + dy).Should().BeFalse();
            }
        }
    }

    [Fact]
    public void Building_InTheCampOfABalloon_IsRefused()
    {
        (int x, int y) = Sites()[0];
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed, structures: TestStructures.Shipped));
        PlacementRule rule = PlacementRule.ForWorld(world, TestStructures.Shipped, new BuildPermissionTable());
        _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
        _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x + 8), Chunk2D.ToChunkCoord(y));

        rule.Validate(x + 1, y, StructureKind.WoodWall, StructureRotation.North).Should().Be(BuildOutcomeCode.ProtectedSettlement);
        rule.Validate(x, y + WildBalloonResolver.CampReach, StructureKind.WoodFloor, StructureRotation.North)
            .Should().Be(BuildOutcomeCode.ProtectedSettlement);
        rule.Validate(x, y + WildBalloonResolver.CampReach + 1, StructureKind.WoodFloor, StructureRotation.North)
            .Should().NotBe(BuildOutcomeCode.ProtectedSettlement);
    }

    private static List<(int X, int Y)> Sites() =>
        [.. s_cells.Select(c => s_generator.Balloons.GetCell(c.X, c.Y)).Where(s => s.Exists).Select(s => (s.TileX, s.TileY))];

    private static double Distance((int X, int Y) a, (int X, int Y) b) =>
        Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
