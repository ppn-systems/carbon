// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>Paints <see cref="SeaBedLight"/> on the bed in view; only a diver sees it.</summary>
internal static class SeaBedPainter
{
    // Clusters are built of blocks two art pixels wide, so they are seen through the fog.
    private const int CellPixels = 2;

    /// <summary>Paints the light on the bed below the water in view; nothing unless the player dives.</summary>
    public static void Draw(GeometryBatch batch, in WaterView water, ChunkWorld2D world, in RectangleF view, float time, WaterFeel feel)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        if (water.SwimState != SwimState.Diving || feel.Plain)
        {
            return;
        }

        float px = PixelGround.Pixel(batch) * CellPixels;
        float tile = world.TileSize;
        float size = SeaBedLight.BlockTiles * tile;
        for (int y = (int)MathF.Floor(view.Y / size) - 1; y <= (int)MathF.Floor(view.Bottom / size) + 1; y++)
        {
            for (int x = (int)MathF.Floor(view.X / size) - 1; x <= (int)MathF.Floor(view.Right / size) + 1; x++)
            {
                SeaBedLight light = SeaBedLight.Of(x, y, tile, feel.Still ? 0f : time);
                if (world.Water.GetWaterDepthAt(light.At) < WaterDepth.MediumFrom)
                {
                    continue;
                }

                ColorRgba colour = WaterInk.BedLight.WithAlpha((byte)(SeaBedLight.Alpha * light.Strength * (feel.Still ? 0.5f : 1f)));
                int column = (int)MathF.Round(light.At.X / px);
                int row = (int)MathF.Round(light.At.Y / px);
                for (int i = 0; i < light.Cells; i++)
                {
                    (int dx, int dy) = light.Cell(i);
                    PixelGround.Block(batch, px, column + dx, row + dy, 1, 1, colour);
                }
            }
        }
    }
}
