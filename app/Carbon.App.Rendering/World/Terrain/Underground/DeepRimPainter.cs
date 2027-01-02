// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// A thin pale line where the rock of the underworld ends and the floor begins, so that a wall is told from the floor where
/// no light reaches, while the floor stays as dark as it is.
/// </summary>
internal static class DeepRimPainter
{
    private const float Thickness = 1.5f;

    /// <summary>Paints the line on the sides of the rock tile of <paramref name="canvas"/> that are not rock.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around, ColorRgba rim)
    {
        const float Far = TileCanvas.Side - Thickness;
        if (!around.Rock(0, -1))
        {
            canvas.Local(0f, 0f, TileCanvas.Side, Thickness, rim);
        }

        if (!around.Rock(0, 1))
        {
            canvas.Local(0f, Far, TileCanvas.Side, Thickness, rim);
        }

        if (!around.Rock(-1, 0))
        {
            canvas.Local(0f, 0f, Thickness, TileCanvas.Side, rim);
        }

        if (!around.Rock(1, 0))
        {
            canvas.Local(Far, 0f, Thickness, TileCanvas.Side, rim);
        }
    }
}
