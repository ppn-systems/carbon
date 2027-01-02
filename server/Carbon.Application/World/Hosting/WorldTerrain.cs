// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;

namespace Carbon.Application.World.Hosting;

/// <summary>Makes the terrain of a world and what stands on it before anybody builds.</summary>
internal static class WorldTerrain
{
    /// <summary>The generator of the world; a world under the ground takes the entrances of the ground above it.</summary>
    public static IWorldGenerator Generator(AuthoritativeWorldDependencies world, CaveEntranceResolver? sharedCaves) =>
        WorldGeneratorFactory.Create(world.GeneratorKind, world.WorldSeed, world.Frequency, world.TileSize, world.StructureCatalog, sharedCaves);

    /// <summary>The chunks of the world, with the balloons of Skyhaven where it has them.</summary>
    public static ChunkWorld2D Ground(IWorldGenerator generator, AuthoritativeWorldDependencies world)
    {
        ChunkWorld2D ground = new(generator, world.TileSize, world.Frequency);
        if (string.Equals(world.GeneratorKind, WorldGeneratorKinds.Skyhaven, StringComparison.OrdinalIgnoreCase))
        {
            SkyhavenLayout.MaterializeSkyhaven(ground, world.StructureCatalog);
        }
        else if (world.WorldKind == WorldKind.Overworld)
        {
            SkyhavenLayout.MaterializeOverworldSpawnBalloon(ground, world.StructureCatalog, ground.SpawnTile);
        }

        return ground;
    }
}
