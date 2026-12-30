// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>
/// Draws the land far below, so slow against the camera that the height is felt, and so muted that nothing there
/// competes with the island.
/// </summary>
internal sealed class FarLandPainter
{
    private const int GridWidth = 640;
    private const int GridHeight = 440;
    private const float Parallax = 0.94f;

    // Its cells are three art pixels: what lies far off is coarser.
    private const int Scale = 3;

    private readonly FarLandShapes _shapes = new();

    public void Paint(ICellCanvas canvas, in SkyView view, in SkyTones tones)
    {
        Span<ColorRgba> colors = [tones.FarGround, tones.FarShade, tones.FarShore, tones.FarWater];
        Vector2 offset = view.Camera * Parallax;
        float reach = _shapes.At(0).Width * Scale * view.Cell * 0.5f;
        (int firstX, int lastX) = CloudPlacement.Grid(view.Bounds.X, view.Bounds.X + view.Bounds.Width, offset.X, GridWidth, reach);
        (int firstY, int lastY) = CloudPlacement.Grid(view.Bounds.Y, view.Bounds.Y + view.Bounds.Height, offset.Y, GridHeight, reach);
        for (int gridY = firstY; gridY <= lastY; gridY++)
        {
            for (int gridX = firstX; gridX <= lastX; gridX++)
            {
                int key = unchecked((gridX * 7919) + (gridY * 271));
                if (CellHash.Value(key, 331) > 0.72f)
                {
                    continue;
                }

                CellSprite shape = _shapes.At(CellHash.Range(key, 332, 0, _shapes.Count - 1));
                Vector2 middle = new Vector2(
                    (gridX * GridWidth) + (CellHash.Value(key, 333) * GridWidth * 0.5f),
                    (gridY * GridHeight) + (CellHash.Value(key, 334) * GridHeight * 0.5f)) + offset;
                shape.Paint(canvas, view.CellOf(middle.X) - (shape.Width * Scale / 2), view.CellOf(middle.Y) - (shape.Height * Scale / 2), colors, Scale);
            }
        }
    }
}
