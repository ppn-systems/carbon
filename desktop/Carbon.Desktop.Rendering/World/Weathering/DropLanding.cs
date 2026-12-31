// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// What a drop does where it lands, from the sky or from an eave: a ring on open water, a ring in a puddle, or else a
/// splash on the ground, which a bridge deck is.
/// </summary>
internal static class DropLanding
{
    /// <summary>Draws the landing at <paramref name="at"/>.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="world">The land.</param>
    /// <param name="puddles">The puddles, if any are asked.</param>
    /// <param name="at">Where the drop lands.</param>
    /// <param name="cell">The size of a splash's cell.</param>
    /// <param name="ringAge">The age of a ring, 0..1.</param>
    /// <param name="splashAge">The age of a splash on the ground, 0..1; above 1 it is gone.</param>
    public static void Draw(
        GeometryBatch batch, ChunkWorld2D world, PuddleLayer? puddles, Vector2 at, float cell, float ringAge, float splashAge)
    {
        ArgumentNullException.ThrowIfNull(world);
        Vector2 origin = WildPixels.Snap(at, cell);
        int tx = (int)MathF.Floor(at.X / world.TileSize);
        int ty = (int)MathF.Floor(at.Y / world.TileSize);
        if (WaterWading.IsWater(world.Ground.PeekTile(tx, ty).Biome) && !world.Buildings.Bridges.IsBridgeAt(tx, ty))
        {
            RainSplashes.DrawRing(batch, origin, ringAge, cell);
        }
        else if (puddles is not null && puddles.TryFind(at, out PuddleSpot spot, out PuddleShape water))
        {
            RainSplashes.DrawPuddleRing(batch, in spot, water, at, ringAge);
        }
        else if (splashAge < 1f)
        {
            RainSplashes.DrawDrop(batch, origin, splashAge, cell);
        }
    }
}
