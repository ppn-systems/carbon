// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>Draws one layer of cloud banks on the open sky.</summary>
internal sealed class CloudPainter
{
    private readonly CloudBankShapes _shapes = new();

    public void Paint(ICellCanvas canvas, in SkyView view, in CloudLayer layer, float drift, in CloudTones tones)
    {
        Span<ColorRgba> colors = [tones.Lit, tones.Body, tones.Under];
        Vector2 offset = CloudPlacement.Offset(in layer, view.Camera, drift);
        CellSprite largest = _shapes.At(layer.Depth, 0);
        float reach = largest.Width * view.Cell * 0.5f;
        (int firstX, int lastX) = CloudPlacement.Grid(view.Bounds.X, view.Bounds.X + view.Bounds.Width, offset.X, layer.Width, reach);
        (int firstY, int lastY) = CloudPlacement.Grid(view.Bounds.Y, view.Bounds.Y + view.Bounds.Height, offset.Y, layer.Height, reach);
        for (int gridY = firstY; gridY <= lastY; gridY++)
        {
            for (int gridX = firstX; gridX <= lastX; gridX++)
            {
                if (CloudPlacement.TryPlace(in layer, gridX, gridY, offset, out Vector2 middle, out int variant))
                {
                    CellSprite bank = _shapes.At(layer.Depth, variant);
                    bank.Paint(canvas, view.CellOf(middle.X) - (bank.Width / 2), view.CellOf(middle.Y) - (bank.Height / 2), colors);
                }
            }
        }
    }
}
