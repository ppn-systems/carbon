// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class SkyhavenWorldTests
{
    [Fact]
    public void WorldTemplateCatalog_LoadsSkyhavenAndOverworld()
    {
        WorldTemplateCatalog catalog = WorldTemplateCatalog.LoadEmbedded();

        catalog.StarterDefault.WorldId.Should().Be("skyhaven");
        catalog.StarterDefault.WorldKind.Should().Be(WorldKind.TownHub);
        catalog.StarterDefault.Portals.Should().ContainSingle(p => p.TargetWorldId == "overworld");

        catalog.TryGet("overworld", out WorldTemplate? overworld).Should().BeTrue();
        overworld!.WorldKind.Should().Be(WorldKind.Overworld);
        overworld.Portals.Should().ContainSingle(p => p.TargetWorldId == "skyhaven");

        catalog.TryGet("caverns", out WorldTemplate? caverns).Should().BeTrue();
        caverns!.WorldKind.Should().Be(WorldKind.Dungeon);
        caverns.GeneratorKind.Should().Be("cavern");
    }

    [Fact]
    public void SkyhavenGenerator_CreatesWalkableIslandWithSkyAbyssBoundaryAndDockBalloon()
    {
        SkyhavenGenerator generator = new();
        ChunkWorld2D world = new(generator);
        SkyhavenLayout.MaterializeSkyhaven(world, generator.Structures);

        generator.SampleTile(0, 0).Biome.Should().Be(BiomeKind.BeachSand);
        generator.SampleTile(0, 0).IsSolid.Should().BeFalse();

        generator.SampleTile(0, 41).Biome.Should().Be(BiomeKind.BeachSand);
        generator.SampleTile(0, 41).IsSolid.Should().BeFalse();

        generator.SampleTile(70, 70).Biome.Should().Be(BiomeKind.SkyAbyss);
        generator.SampleTile(70, 70).IsSolid.Should().BeTrue();

        world.Buildings.TryGetStructure(0, 41, out StructureTile dock).Should().BeTrue();
        dock.Type.Should().Be(StructureKind.AirshipBalloon);
        world.Records.TryGetRecord(0, 41, out StructureRecord dockRecord).Should().BeTrue();
        dockRecord.FloorBeneath.Should().Be(StructureKind.StoneFloor);
        world.Buildings.TryGetStructure(0, 40, out StructureTile pierNorth).Should().BeTrue();
        pierNorth.Type.Should().Be(StructureKind.StoneFloor);
        world.Buildings.TryGetStructure(-1, 41, out StructureTile harborWest).Should().BeTrue();
        harborWest.Type.Should().Be(StructureKind.StoneFloor);
    }

    [Fact]
    public void SkyhavenRedesign_HasThreeElevationTiersFurnacesAndEnrichedArchipelagoProps()
    {
        SkyhavenGenerator generator = new();
        ChunkWorld2D world = new(generator);
        SkyhavenLayout.MaterializeSkyhaven(world, generator.Structures);

        // Northern Sacred Spring sits at height 3 above the height-2 Crescent Jade Lake
        MapTile spring = generator.SampleTile(0, -34);
        spring.Biome.Should().Be(BiomeKind.ShallowWater);
        spring.HeightLevel.Should().Be(3);

        MapTile lake = generator.SampleTile(0, -33);
        lake.Biome.Should().Be(BiomeKind.ShallowWater);
        lake.HeightLevel.Should().Be(2);

        // Royal Smithy keeps (-19, 14) open next to MasterBlacksmith and houses Furnaces + 2x1 Workbench
        world.Buildings.TryGetStructure(-19, 14, out StructureTile openFloor).Should().BeTrue();
        openFloor.Category.Should().Be(StructureCategory.Floor);
        world.Buildings.TryGetStructure(-23, 12, out StructureTile furnace).Should().BeTrue();
        furnace.Type.Should().Be(StructureKind.Furnace);
        world.Buildings.TryGetStructure(-25, 17, out StructureTile workbenchSecondTile).Should().BeTrue();
        workbenchSecondTile.Type.Should().Be(StructureKind.Workbench);

        // Enriched props are materialized across Skyhaven chunks with valid visual specs
        HashSet<MapPropKind> foundProps = [];
        for (int cy = -3; cy <= 2; cy++)
        {
            for (int cx = -3; cx <= 2; cx++)
            {
                Chunk2D chunk = world.Chunks.GetOrCreate(cx, cy);
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    foundProps.Add(chunk.Props[i].Type);
                }
            }
        }

        foundProps.Should().Contain(MapPropKind.WillowTree);
        foundProps.Should().Contain(MapPropKind.BirchTree);
        foundProps.Should().Contain(MapPropKind.AncientShrine);
        foundProps.Should().Contain(MapPropKind.CrystalCluster);
        foundProps.Should().Contain(MapPropKind.GlacialCrystal);
    }

    [Fact]
    public void OverworldSpawnBalloon_PlacesAirshipBalloonNearSpawn()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator);
        (int sx, int sy) = world.SpawnTile;

        SkyhavenLayout.MaterializeOverworldSpawnBalloon(world, generator.Structures, (sx, sy));

        bool foundBalloon = false;
        int bx = 0;
        int by = 0;
        for (int dy = -12; dy <= 12 && !foundBalloon; dy++)
        {
            for (int dx = -12; dx <= 12; dx++)
            {
                if (world.Buildings.TryGetStructure(sx + dx, sy + dy, out StructureTile balloon)
                    && balloon.Type == StructureKind.AirshipBalloon)
                {
                    foundBalloon = true;
                    bx = sx + dx;
                    by = sy + dy;
                    break;
                }
            }
        }

        foundBalloon.Should().BeTrue();
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (world.Buildings.TryGetStructure(bx + dx, by + dy, out StructureTile padTile))
                {
                    padTile.Type.Should().NotBe(StructureKind.PlankDeck);
                }
            }
        }

        if (world.Records.TryGetRecord(bx, by, out StructureRecord record))
        {
            record.FloorBeneath.Should().Be(StructureKind.None);
        }
    }
}
