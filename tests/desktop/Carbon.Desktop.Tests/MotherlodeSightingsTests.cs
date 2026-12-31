// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The mark of a motherlode on the map: made on sight, gone when spent (ADR-194 D10).</summary>
public sealed class MotherlodeSightingsTests
{
    private const ulong Seed = 1337UL;

    [Fact]
    public void Look_MarksTheLodeSeen_AndUnmarksItSpent()
    {
        CavernWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator);
        MotherlodeSite site = First(generator);
        ExploredChunks explored = new(new MapChanges());
        Vector2 far = At(site.TileX + MotherlodeSightings.SightTiles + 1, site.TileY, world);
        Vector2 near = At(site.TileX + 3, site.TileY, world);
        world.UpdateAroundPosition(near, chunkRadius: 2, evictionRadius: 8);

        MotherlodeSightings.Look(world, far, explored).Should().BeFalse("it is too far to make out");
        MotherlodeSightings.Look(world, near, explored).Should().BeTrue();
        MotherlodeSightings.Look(world, near, explored).Should().BeFalse("it is marked already");
        explored.Landmarks.Should().ContainSingle(l => l.Type == MapLandmarkKind.Motherlode);

        world.PropEdits.Strikes.TryDamagePropAt(site.TileX, site.TileY, float.MaxValue, byte.MaxValue, respawnAtTick: 0UL, out _)
            .Should().BeTrue();

        MotherlodeSightings.Look(world, near, explored).Should().BeTrue();
        explored.Landmarks.Where(l => l.Type == MapLandmarkKind.Motherlode).Should().BeEmpty();
    }

    private static Vector2 At(int tileX, int tileY, ChunkWorld2D world) =>
        new((tileX + 0.5f) * world.TileSize, (tileY + 0.5f) * world.TileSize);

    private static MotherlodeSite First(CavernWorldGenerator generator)
    {
        for (int cy = -8; cy <= 8; cy++)
        {
            for (int cx = -8; cx <= 8; cx++)
            {
                if (generator.MotherlodeOf(cx, cy) is { } site)
                {
                    return site;
                }
            }
        }

        throw new System.InvalidOperationException("The seed holds no motherlode.");
    }
}
