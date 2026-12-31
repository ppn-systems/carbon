// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps.Farming;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>Where the three plants of a plot stand, and their painting from back to front.</summary>
internal static class PlotCrops
{
    // In 32nds of a tile: two plants at the back, one in front between them.
    private static readonly Vector2 s_backLeft = new(9f, 19f);
    private static readonly Vector2 s_backRight = new(20f, 20f);
    private static readonly Vector2 s_front = new(15f, 30f);

    /// <summary>Draws the crop of a plot whose tile starts at <paramref name="origin"/>; an empty plot shows none.</summary>
    public static void Draw(GeometryBatch batch, in FarmPlotView plot, Vector2 origin, float tile, in WindField wind, bool still)
    {
        if (plot.Crop == CropKind.None)
        {
            return;
        }

        float unit = tile / 32f;
        CropLook look = CropArt.LookOf(plot.Crop, plot.Stage, plot.StageShare);
        int lean = CropSway.LeanAt(in wind, origin, still);
        CropPainter.Draw(batch, in look, origin + (s_backLeft * unit), lean);
        CropPainter.Draw(batch, in look, origin + (s_backRight * unit), lean);
        CropPainter.Draw(batch, in look, origin + (s_front * unit), lean);
    }
}
