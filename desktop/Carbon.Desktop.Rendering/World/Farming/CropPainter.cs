// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>Paints one crop picture in cells on the art grid. Allocation-free.</summary>
internal static class CropPainter
{
    /// <summary>Paints a plant that stands on <paramref name="root"/>, its head moved <paramref name="lean"/> cells east.</summary>
    public static void Draw(GeometryBatch batch, in CropLook look, Vector2 root, int lean)
    {
        float pixel = WildPixels.Of(batch);
        Vector2 origin = WildPixels.Snap(root, pixel);
        float cell = FieldCell.Of(batch);

        // The blocks are in painting order: the outline first, then each ink over the ones under it.
        foreach (CropBlock block in look.Picture.Blocks)
        {
            CropBlock at = look.Picture.Posed(in block, lean, look.Taller);
            WildPixels.Block(batch, origin, at.Column, at.Row, at.Columns, at.Rows, CropPalette.ColourOf(at.Ink), cell);
        }
    }
}
