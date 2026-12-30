// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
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

    // Most tiles across a view that are painted; the widest screen shows far fewer.
    private const int MaxColumns = 256;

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
    /// Lays the water over the deep tiles in view, fading out within one tile of their border; nothing unless diving.
    /// Shallower water keeps its own colour, so nothing jumps when the diver crosses the border.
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
        int firstY = (int)MathF.Floor(view.Y / tile);
        int lastY = (int)MathF.Floor(view.Bottom / tile);
        // Three rows of "is this tile deep", one tile wider than the view on each side: above, this one and below.
        int width = Math.Min(lastX - firstX + 1, MaxColumns) + 2;
        Span<bool> above = stackalloc bool[MaxColumns + 2];
        Span<bool> here = stackalloc bool[MaxColumns + 2];
        Span<bool> below = stackalloc bool[MaxColumns + 2];
        ReadRow(world, above[..width], firstX - 1, firstY - 1);
        ReadRow(world, here[..width], firstX - 1, firstY);
        for (int y = firstY; y <= lastY; y++)
        {
            ReadRow(world, below[..width], firstX - 1, y + 1);
            DrawRow(batch, color, above[..width], here[..width], below[..width], new Vector2(firstX * tile, y * tile), tile);
            Span<bool> spent = above;
            above = here;
            here = below;
            below = spent;
        }
    }

    private static void ReadRow(ChunkWorld2D world, Span<bool> deep, int firstX, int y)
    {
        float tile = world.TileSize;
        for (int i = 0; i < deep.Length; i++)
        {
            deep[i] = world.Water.GetWaterDepthAt(new Vector2((firstX + i + 0.5f) * tile, (y + 0.5f) * tile)) >= WaterDepth.DeepFrom;
        }
    }

    // Every corner is as opaque as the share of deep tiles among the four that meet there, so the paint runs out over a
    // tile to each side of the border. Open deep water is one rectangle per run.
    private static void DrawRow(GeometryBatch batch, ColorRgba color, ReadOnlySpan<bool> above, ReadOnlySpan<bool> here, ReadOnlySpan<bool> below, Vector2 origin, float tile)
    {
        int columns = here.Length - 2;
        int start = 0;
        for (int column = 0; column <= columns; column++)
        {
            int topLeft = 0;
            int topRight = 0;
            int bottomLeft = 0;
            int bottomRight = 0;
            if (column < columns)
            {
                int i = column + 1;
                topLeft = DeepOf(above, here, i - 1);
                topRight = DeepOf(above, here, i);
                bottomLeft = DeepOf(here, below, i - 1);
                bottomRight = DeepOf(here, below, i);
                if (topLeft + topRight + bottomLeft + bottomRight == 16)
                {
                    continue;
                }
            }

            if (column > start)
            {
                batch.FillRectangle(new RectangleF(origin.X + (start * tile), origin.Y, (column - start) * tile, tile), color);
            }

            start = column + 1;
            if (topLeft + topRight + bottomLeft + bottomRight == 0)
            {
                continue;
            }

            float x = origin.X + (column * tile);
            Vector2 a = new(x, origin.Y);
            Vector2 b = new(x + tile, origin.Y);
            Vector2 c = new(x + tile, origin.Y + tile);
            Vector2 d = new(x, origin.Y + tile);
            batch.FillTriangle(a, b, c, Share(color, topLeft), Share(color, topRight), Share(color, bottomRight));
            batch.FillTriangle(a, c, d, Share(color, topLeft), Share(color, bottomRight), Share(color, bottomLeft));
        }
    }

    // How many of the four tiles around the corner between columns `left` and `left + 1` are deep.
    private static int DeepOf(ReadOnlySpan<bool> upper, ReadOnlySpan<bool> lower, int left) =>
        (upper[left] ? 1 : 0) + (upper[left + 1] ? 1 : 0) + (lower[left] ? 1 : 0) + (lower[left + 1] ? 1 : 0);

    private static ColorRgba Share(ColorRgba color, int deep) => new(color.R, color.G, color.B, (byte)(color.A * deep / 4));
}
