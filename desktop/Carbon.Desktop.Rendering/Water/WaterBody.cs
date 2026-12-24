// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The body of the water a diver looks through at the bed: a blue laid over the deep tiles, under everything that
/// stands in them. The deep floor's own texture is nearly black, and light can only multiply what is there; this gives
/// the light something to show and every creature a ground to stand out against. It is lit like the rest of the scene,
/// so <see cref="DepthLight"/> still decides how dark a depth is. Shallows, banks and land keep their own colours.
/// </summary>
internal static class WaterBody
{
    private const byte Opacity = 200;

    // By day the blue grows paler with depth, though never so fast that a step down ends up lighter; at night, where
    // the light no longer falls far, it grows darker instead.
    private static readonly Vector3 s_deepDay = new(78f, 142f, 172f);
    private static readonly Vector3 s_abyssDay = new(146f, 252f, 255f);
    private static readonly Vector3 s_deepNight = new(90f, 161f, 184f);
    private static readonly Vector3 s_abyssNight = new(72f, 141f, 176f);

    /// <summary>Gets the colour laid over the water's bed; transparent unless diving.</summary>
    /// <param name="water">The local player's water view.</param>
    /// <param name="night">How far into the night it is: 0 by day, 1 at midnight.</param>
    /// <param name="nightVision">Night vision holds the light up, so the night's colours are used: the day's would pale the abyss.</param>
    /// <returns>The colour.</returns>
    public static ColorRgba ColorFor(in WaterView water, float night, bool nightVision)
    {
        if (water.SwimState != SwimState.Diving)
        {
            return default;
        }

        float down = DepthLight.ShareOfDeep(water.Depth);
        // Squared by day: the blue pales only where the light has already fallen far.
        Vector3 day = Vector3.Lerp(s_deepDay, s_abyssDay, down * down);
        Vector3 dusk = Vector3.Lerp(s_deepNight, s_abyssNight, down);
        // The night's blue has taken over well before midnight: dusk's light is already too weak for the day's to fall.
        Vector3 color = Vector3.Lerp(day, dusk, nightVision ? 1f : Math.Clamp(night * 2f, 0f, 1f));
        return new ColorRgba((byte)MathF.Round(color.X), (byte)MathF.Round(color.Y), (byte)MathF.Round(color.Z), Opacity);
    }

    /// <summary>
    /// Lays the water over the tiles in view that are themselves deep; nothing unless diving. Shallower water keeps its
    /// own colour, so nothing jumps at the border when the diver crosses it.
    /// </summary>
    /// <param name="batch">The world geometry batch, between the terrain and what stands on it.</param>
    /// <param name="water">The local player's water view.</param>
    /// <param name="night">How far into the night it is.</param>
    /// <param name="nightVision">Whether night vision is active.</param>
    /// <param name="world">The terrain.</param>
    /// <param name="view">The visible world rectangle.</param>
    public static void Draw(GeometryBatch batch, in WaterView water, float night, bool nightVision, ChunkWorld2D world, in RectangleF view)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        ColorRgba color = ColorFor(in water, night, nightVision);
        if (color.A == 0)
        {
            return;
        }

        float tile = world.TileSize;
        int firstX = (int)MathF.Floor(view.X / tile);
        int lastX = (int)MathF.Floor(view.Right / tile);
        int lastY = (int)MathF.Floor(view.Bottom / tile);
        for (int y = (int)MathF.Floor(view.Y / tile); y <= lastY; y++)
        {
            // One rectangle per run of deep tiles in a row, so open water costs one per row.
            int start = firstX;
            for (int x = firstX; x <= lastX + 1; x++)
            {
                if (x <= lastX && world.GetWaterDepthAt(new Vector2((x + 0.5f) * tile, (y + 0.5f) * tile)) >= WaterDepth.DeepFrom)
                {
                    continue;
                }

                if (x > start)
                {
                    batch.FillRectangle(new RectangleF(start * tile, y * tile, (x - start) * tile, tile), color);
                }

                start = x + 1;
            }
        }
    }
}
