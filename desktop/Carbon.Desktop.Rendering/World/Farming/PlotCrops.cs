// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>Where the three plants of a plot stand, and their painting from back to front.</summary>
internal static class PlotCrops
{
    // Columns in 32nds of a tile: two plants at the back, one in front between them.
    private const float BackLeft = 9f / 32f;
    private const float BackRight = 22f / 32f;
    private const float Front = 16f / 32f;

    // Rows in art pixels below the middle of the tile, so that plants of a few pixels stay centred on any pixel size.
    private const float BackRows = 4f;
    private const float FrontRows = 8f;

    /// <summary>Draws the crop of a plot whose tile starts at <paramref name="origin"/>; an empty plot shows none.</summary>
    public static void Draw(GeometryBatch batch, in FarmPlotView plot, Vector2 origin, float tile, float time, bool still)
    {
        if (plot.Crop == CropKind.None)
        {
            return;
        }

        float pixel = WildPixels.Of(batch);
        CropLook look = CropArt.LookOf(plot.Crop, plot.Stage, plot.StageShare);
        int lean = CropSway.LeanAt(time, origin, still);
        float back = (tile * 0.5f) + (BackRows * pixel);
        CropPainter.Draw(batch, in look, origin + new Vector2(BackLeft * tile, back), lean);
        CropPainter.Draw(batch, in look, origin + new Vector2(BackRight * tile, back + pixel), lean);
        CropPainter.Draw(batch, in look, origin + new Vector2(Front * tile, (tile * 0.5f) + (FrontRows * pixel)), lean);
    }
}
