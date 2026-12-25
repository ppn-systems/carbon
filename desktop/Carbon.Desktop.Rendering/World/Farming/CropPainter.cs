// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>Paints one crop picture in cells on the art grid, the outline under everything else. Allocation-free.</summary>
internal static class CropPainter
{
    /// <summary>Paints a plant that stands on <paramref name="root"/>, its head moved <paramref name="lean"/> cells east.</summary>
    public static void Draw(GeometryBatch batch, in CropLook look, Vector2 root, int lean)
    {
        float pixel = WildPixels.Of(batch);
        Vector2 origin = WildPixels.Snap(root, pixel);
        float cell = FieldCell.Of(batch);
        Paint(batch, in look, origin, lean, cell, outline: true);
        Paint(batch, in look, origin, lean, cell, outline: false);
    }

    private static void Paint(GeometryBatch batch, in CropLook look, Vector2 origin, int lean, float cell, bool outline)
    {
        foreach (CropBlock block in look.Picture.Blocks)
        {
            if (block.Ink == CropInk.Outline != outline)
            {
                continue;
            }

            CropBlock at = look.Picture.Posed(in block, lean, look.Taller);
            WildPixels.Block(batch, origin, at.Column, at.Row, at.Columns, at.Rows, CropArt.ColourOf(at.Ink), cell);
        }
    }
}
