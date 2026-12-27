// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Networking.World;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The client predicts reach exactly as the server checks it: a forge anvil counts within
/// <c>InteractionReach.Station</c> (5) tiles.
/// </summary>
public sealed class ClientReachTests
{
    private const float TileSize = 32f;

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void IsAnvilInReach_AnvilTilesAway_CountsWithinTheServersFiveTiles(int tilesAway, bool expected)
    {
        ChunkWorld2D world = Flat();
        world.Buildings.ForcePlaceStructure(tilesAway, 0, StructureKind.ForgeAnvil);

        StationSession.IsAnvilInReach(world.Hand, new Vector2(0.5f * TileSize, 0.5f * TileSize)).Should().Be(expected);
    }

    [Fact]
    public void IsAnvilInReach_Workbench_DoesNotCount()
    {
        ChunkWorld2D world = Flat();
        world.Buildings.ForcePlaceStructure(1, 0, StructureKind.Workbench);

        StationSession.IsAnvilInReach(world.Hand, new Vector2(0.5f * TileSize, 0.5f * TileSize)).Should().BeFalse();
    }

    private static ChunkWorld2D Flat()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: TileSize);
        _ = world.Chunks.GetOrCreate(0, 0).Props.RemoveAll(static _ => true);
        for (int y = 0; y <= 2; y++)
        {
            for (int x = 0; x <= 8; x++)
            {
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, 0));
            }
        }

        return world;
    }
}
