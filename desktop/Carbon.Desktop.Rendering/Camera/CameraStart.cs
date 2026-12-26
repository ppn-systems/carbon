// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Camera;

/// <summary>
/// Where the camera first stands in a world: on the hero, unless the options name a tile, or a biome to look for around the
/// spawn (a tile wins over a biome).
/// </summary>
public static class CameraStart
{
    private const int BiomeSearchTiles = 4000;

    /// <summary>Returns the point of the world, in pixels, the camera starts on.</summary>
    /// <param name="options">The options that may name a tile or a biome.</param>
    /// <param name="world">The world looked through for the biome.</param>
    /// <param name="hero">Where the hero stands.</param>
    public static Vector2 Of(DesktopOptions options, ChunkWorld2D world, Vector2 hero)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(world);

        if (options.FocusTileX.HasValue && options.FocusTileY.HasValue)
        {
            return new Vector2((options.FocusTileX.Value + 0.5f) * options.TileSize, (options.FocusTileY.Value + 0.5f) * options.TileSize);
        }

        if (options.FocusBiome is not BiomeKind biome)
        {
            return hero;
        }

        (int sx, int sy) = world.SpawnTile;
        if (world.Generator is ProceduralWorldGenerator generator && BiomeLocator.TryFind(generator, biome, sx, sy, BiomeSearchTiles, out int bx, out int by))
        {
            Console.WriteLine($"[Focus] {biome} at tile {bx},{by}");
            return new Vector2((bx + 0.5f) * world.TileSize, (by + 0.5f) * world.TileSize);
        }

        Console.WriteLine($"[Focus] No {biome} tile within {BiomeSearchTiles} tiles of spawn");
        return hero;
    }
}
