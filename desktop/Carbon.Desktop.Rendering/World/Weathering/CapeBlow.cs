// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// How hard the wind pushes a cape: a turn of its spring toward the east, more in a gust, never more than nine degrees,
/// and none under a roof, in a cave or in water.
/// </summary>
internal static class CapeBlow
{
    /// <summary>The furthest the wind turns a cape, in radians.</summary>
    public const float MostRadians = 9f * MathF.PI / 180f;

    // The share of the push a lull gives at full strength; a gust gives the rest and more.
    private const float Calm = 0.35f;
    private const float Gusting = 0.9f;

    /// <summary>Gets the push on the cape of someone whose feet are at <paramref name="feet"/>.</summary>
    public static float Radians(ChunkWorld2D world, Vector2 feet, in WindField wind, bool inWater)
    {
        ArgumentNullException.ThrowIfNull(world);
        int tx = (int)MathF.Floor(feet.X / world.TileSize);
        int ty = (int)MathF.Floor(feet.Y / world.TileSize);
        if (inWater || world.Buildings.Roofs.IsRoofedAt(tx, ty) || world.Ground.PeekTile(tx, ty).Biome == BiomeKind.Cavern)
        {
            return 0f;
        }

        return MostRadians * Math.Clamp(wind.Strength * (Calm + (Gusting * wind.Gust(feet))), 0f, 1f);
    }
}
