// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.Vendor;
using Carbon.Items.Repair;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class RepairVenueRuleTests
{
    private static readonly RepairStationTiers s_stations = new()
    {
        Workbench = 1,
        ForgeAnvil = 2,
        Blacksmith = 3,
        StationReachTiles = 5,
        BlacksmithReach = 175f,
    };

    private static readonly Vector2 s_origin = new(16f, 16f);

    [Fact]
    public void TierOf_AnvilAndWorkbenchInReach_TheAnvilCountsBeforeTheWorkbench()
    {
        ChunkWorld2D world = Flat();
        world.Buildings.ForcePlaceStructure(1, 0, StructureKind.Workbench);
        AtStation(world).Should().Be(1);

        world.Buildings.ForcePlaceStructure(3, 0, StructureKind.ForgeAnvil);

        AtStation(world).Should().Be(2, "a farther anvil still beats a nearer workbench");
    }

    [Fact]
    public void TierOf_Blacksmith_AsksForAForgeArtisanAtTheSmithsReachOnly()
    {
        ChunkWorld2D world = Flat();
        world.Buildings.ForcePlaceStructure(1, 0, StructureKind.ForgeAnvil);

        RepairVenueRule.TierOf(RepairVenue.Blacksmith, s_stations, world.Hand, s_origin, static (_, radius, asked) =>
            asked == NpcCapabilities.ForgeArtisan && radius == 175f).Should().Be(3);
        RepairVenueRule.TierOf(RepairVenue.Blacksmith, s_stations, world.Hand, s_origin, static (_, _, _) => false)
            .Should().Be(0, "an anvil is not a smith");
        RepairVenueRule.TierOf(RepairVenue.Station, s_stations, world.Hand, s_origin, static (_, _, _) => true)
            .Should().Be(2, "a smith is not a station");
    }

    [Theory]
    [InlineData(StructureKind.ForgeAnvil, 5, 2)]
    [InlineData(StructureKind.ForgeAnvil, 6, 0)]
    [InlineData(StructureKind.Workbench, 5, 1)]
    [InlineData(StructureKind.Workbench, 6, 0)]
    public void TierOf_StationTilesAway_IsReachedUpToTheConfiguredTiles(StructureKind kind, int tilesAway, int tier)
    {
        ChunkWorld2D world = Flat();
        world.Buildings.ForcePlaceStructure(tilesAway, 0, kind);

        AtStation(world).Should().Be(tier);
    }

    [Theory]
    [InlineData(StructureKind.ForgeAnvil)]
    [InlineData(StructureKind.Workbench)]
    public void TierOf_StationBehindAWall_IsNotReached(StructureKind kind)
    {
        ChunkWorld2D world = Flat();
        world.Buildings.ForcePlaceStructure(2, 0, kind);
        world.Buildings.ForcePlaceStructure(1, 0, StructureKind.StoneWall);

        AtStation(world).Should().Be(0);
    }

    [Fact]
    public void TierOf_NothingAskedFor_IsZero()
    {
        ChunkWorld2D world = Flat();
        world.Buildings.ForcePlaceStructure(1, 0, StructureKind.ForgeAnvil);

        RepairVenueRule.TierOf(RepairVenue.None, s_stations, world.Hand, s_origin, static (_, _, _) => true).Should().Be(0);
    }

    private static int AtStation(ChunkWorld2D world) =>
        RepairVenueRule.TierOf(RepairVenue.Station, s_stations, world.Hand, s_origin, static (_, _, _) => false);

    // Level, open ground round the origin: nothing stands between a hand and what is built there.
    private static ChunkWorld2D Flat()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        for (int y = -2; y <= 2; y++)
        {
            for (int x = -2; x <= 8; x++)
            {
                _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.RemoveAll(static _ => true);
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, 0));
            }
        }

        return world;
    }
}
