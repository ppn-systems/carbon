// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-136 D6: the world's own pieces have an owner, so no player may change them.</summary>
public sealed class GeneratedOwnershipTests
{
    [Fact]
    public void MaterializeSkyhaven_EveryTileItPlaces_BelongsToTheVillage()
    {
        SkyhavenGenerator generator = new(structures: TestStructures.Shipped);
        ChunkWorld2D world = new(generator);

        SkyhavenLayout.MaterializeSkyhaven(world, TestStructures.Shipped);

        NotTheVillages(world).Should().BeEmpty();
    }

    [Fact]
    public void MaterializeOverworldSpawnBalloon_TheBalloon_BelongsToTheVillage()
    {
        ProceduralWorldGenerator generator = new(1337UL, structures: TestStructures.Shipped);
        ChunkWorld2D world = new(generator);

        SkyhavenLayout.MaterializeOverworldSpawnBalloon(world, TestStructures.Shipped, world.SpawnTile);

        world.Buildings.PlacedStructures.Should().NotBeEmpty();
        NotTheVillages(world).Should().BeEmpty();
    }

    private static List<(int X, int Y)> NotTheVillages(ChunkWorld2D world) =>
        [.. world.Buildings.PlacedStructures
            .Where(p => !world.Construction.TryGetRecord(p.Key.X, p.Key.Y, out StructureRecord record) || record.OwnerId != StructureOwners.Village)
            .Select(p => p.Key)];
}
