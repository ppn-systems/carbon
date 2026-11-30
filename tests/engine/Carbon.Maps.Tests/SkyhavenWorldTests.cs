// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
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
    }

    [Fact]
    public void SkyhavenGenerator_CreatesWalkableIslandWithSkyAbyssBoundaryAndDockBalloon()
    {
        SkyhavenGenerator generator = new();
        ChunkWorld2D world = new(generator);
        SkyhavenLayout.MaterializeSkyhaven(world, generator.Structures);

        generator.SampleTile(0, 0).Biome.Should().Be(BiomeType.BeachSand);
        generator.SampleTile(0, 0).IsSolid.Should().BeFalse();

        generator.SampleTile(0, 20).Biome.Should().Be(BiomeType.BeachSand);
        generator.SampleTile(0, 20).IsSolid.Should().BeFalse();

        generator.SampleTile(50, 50).Biome.Should().Be(BiomeType.SkyAbyss);
        generator.SampleTile(50, 50).IsSolid.Should().BeTrue();

        world.Buildings.TryGetStructure(0, 20, out StructureTile dock).Should().BeTrue();
        dock.Type.Should().Be(StructureType.AirshipBalloon);
    }

    [Fact]
    public void OverworldSpawnBalloon_PlacesAirshipBalloonNearSpawn()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator);
        (int sx, int sy) = world.SpawnTile;

        SkyhavenLayout.MaterializeOverworldSpawnBalloon(world, generator.Structures, (sx, sy));

        world.Buildings.TryGetStructure(sx + 4, sy, out StructureTile balloon).Should().BeTrue();
        balloon.Type.Should().Be(StructureType.AirshipBalloon);
    }
}
