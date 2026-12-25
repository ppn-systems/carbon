// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>Paints one crop picture as art pixels on the grid, the outline under everything else. Allocation-free.</summary>
internal static class CropPainter
{
    /// <summary>Paints a plant that stands on <paramref name="root"/>, its head moved <paramref name="lean"/> art pixels east.</summary>
    public static void Draw(GeometryBatch batch, in CropLook look, Vector2 root, int lean)
    {
        float pixel = WildPixels.Of(batch);
        Vector2 origin = WildPixels.Snap(root, pixel);
        Paint(batch, in look, origin, lean, pixel, outline: true);
        Paint(batch, in look, origin, lean, pixel, outline: false);
    }

    private static void Paint(GeometryBatch batch, in CropLook look, Vector2 origin, int lean, float pixel, bool outline)
    {
        foreach (CropBlock block in look.Picture.Blocks)
        {
            if (block.Ink == CropInk.Outline != outline)
            {
                continue;
            }

            CropBlock at = look.Picture.Posed(in block, lean, look.Taller);
            WildPixels.Block(batch, origin, at.Column, at.Row, at.Columns, at.Rows, CropArt.ColourOf(at.Ink), pixel);
        }
    }
}
