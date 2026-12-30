// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// Paints the light on open water in view, in whole art pixels: the glints of the sky and, at night, the moon's lane.
/// Neither is seen by a diver.
/// </summary>
internal static class SurfaceLightPainter
{
    private const float GlintAlpha = 190f;
    private const float MoonAlpha = 255f;

    /// <summary>Paints the glints of every block of water in view.</summary>
    /// <param name="batch">The world batch.</param>
    /// <param name="water">The local player's water view.</param>
    /// <param name="world">The terrain.</param>
    /// <param name="view">The visible world rectangle.</param>
    /// <param name="sky">The colour open water reflects.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="feel">What the settings leave.</param>
    public static void Glints(GeometryBatch batch, in WaterView water, ChunkWorld2D world, in RectangleF view, ColorRgba sky, float time, WaterFeel feel)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        if (water.SwimState == SwimState.Diving || feel.NoFlashes || feel.Plain)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        float tile = world.TileSize;
        float width = WaterGlint.BlockColumns * tile;
        float height = WaterGlint.BlockRows * tile;

        // The sky's colour, halfway to white.
        ColorRgba ink = new((byte)((sky.R + 255) / 2), (byte)((sky.G + 255) / 2), (byte)((sky.B + 255) / 2), 255);
        for (int y = (int)MathF.Floor(view.Y / height); y <= (int)MathF.Floor(view.Bottom / height); y++)
        {
            for (int x = (int)MathF.Floor(view.X / width); x <= (int)MathF.Floor(view.Right / width); x++)
            {
                WaterGlint glint = WaterGlint.Of(x, y, tile, time, feel.Still);
                if (glint.Strength <= 0.05f)
                {
                    continue;
                }

                ColorRgba colour = ink.WithAlpha((byte)(GlintAlpha * glint.Strength));
                int column = (int)MathF.Round(glint.At.X / px);
                int row = (int)MathF.Round(glint.At.Y / px);
                for (int i = 0; i < glint.Runs; i++)
                {
                    (int shift, int length) = glint.Run(i);
                    Vector2 start = new((column + shift) * px, (row + i) * px);
                    if (IsOpen(world, start, px * length))
                    {
                        PixelGround.Block(batch, px, column + shift, row + i, length, 1, colour);
                    }
                }
            }
        }
    }

    /// <summary>Paints the moon's lane from the viewer; <paramref name="moon"/> is how strong the moon stands, 0 to 1.</summary>
    public static void Moon(GeometryBatch batch, in WaterView water, ChunkWorld2D world, in RectangleF view, Vector2 viewer, float moon, float time, WaterFeel feel)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        if (moon <= 0.01f || water.SwimState == SwimState.Diving || feel.NoFlashes || feel.Plain)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);

        // The night darkens what lies on the water, so the lane is laid on halfway to white to read as the moon's colour.
        ColorRgba moonlight = new((byte)((WaterInk.Moon.R + 255) / 2), (byte)((WaterInk.Moon.G + 255) / 2), (byte)((WaterInk.Moon.B + 255) / 2), 255);
        int rows = (int)MathF.Ceiling((viewer.Y - view.Y) / MoonLane.Step);
        for (int i = -(int)((view.Bottom - viewer.Y) / MoonLane.Step); i <= rows; i++)
        {
            for (int side = 0; side < MoonLane.RunsInARow; side++)
            {
                (Vector2 at, int length, float strength) = MoonLane.Run(viewer, i, side, world.TileSize, time, feel.Still);
                if (strength <= 0.05f || !IsOpen(world, at, px * length))
                {
                    continue;
                }

                ColorRgba colour = moonlight.WithAlpha((byte)(MoonAlpha * strength * MathF.Min(1f, moon)));
                PixelGround.Block(batch, px, (int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px), length, 1, colour);
            }
        }
    }

    // Water under both ends of a run.
    private static bool IsOpen(ChunkWorld2D world, Vector2 at, float length) =>
        world.Water.GetWaterDepthAt(at) > WaterDepth.MinDepth && world.Water.GetWaterDepthAt(at + new Vector2(length, 0f)) > WaterDepth.MinDepth;
}
