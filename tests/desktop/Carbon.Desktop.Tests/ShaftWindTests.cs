// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Gameplay.Audio;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the wind of a deep shaft comes from.</summary>
public sealed class ShaftWindTests
{
    private const float Tile = 32f;

    [Fact]
    public void A_mine_tells_where_its_shaft_is_and_the_surface_has_none()
    {
        CavernWorldGenerator mines = new(1337UL, 0.0008f, Tile);
        (int cellX, int cellY, int tileX, int tileY) = FirstShaft(mines);
        ChunkWorld2D world = new(mines, tileSize: Tile);

        Vector2? at = WorldSoundProbe.ShaftOf(world, tileX, tileY);

        at.Should().Be(new Vector2(tileX + 0.5f, tileY + 0.5f) * Tile, $"mine ({cellX}, {cellY}) has its shaft there");
        ChunkWorld2D surface = new(new ProceduralWorldGenerator(1337UL), tileSize: Tile);
        WorldSoundProbe.ShaftOf(surface, tileX, tileY).Should().BeNull();
    }

    private static (int CellX, int CellY, int TileX, int TileY) FirstShaft(CavernWorldGenerator mines)
    {
        for (int y = -20; y < 20; y++)
        {
            for (int x = -20; x < 20; x++)
            {
                if (mines.TryGetDeepShaft(x, y, out (int TileX, int TileY) at))
                {
                    return (x, y, at.TileX, at.TileY);
                }
            }
        }

        throw new System.InvalidOperationException("No mine with a shaft.");
    }
}
