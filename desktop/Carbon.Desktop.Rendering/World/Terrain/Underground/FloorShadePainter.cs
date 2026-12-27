// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>The blue-violet shade a wall throws: six cells under a wall to the north, three beside one to the west.</summary>
internal static class FloorShadePainter
{
    private static readonly ColorRgba s_deep = new(0x14, 0x10, 0x34, 0xA0);
    private static readonly ColorRgba s_middle = new(0x14, 0x10, 0x34, 0x68);
    private static readonly ColorRgba s_thin = new(0x14, 0x10, 0x34, 0x38);

    /// <summary>Paints the shade on the floor tile of <paramref name="canvas"/>.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around)
    {
        if (around.Rock(0, -1))
        {
            canvas.Local(0f, 0f, TileCanvas.Side, 3f, s_deep);
            canvas.Local(0f, 3f, TileCanvas.Side, 3f, s_middle);
            canvas.Local(0f, 6f, TileCanvas.Side, 3f, s_thin);
        }

        if (around.Rock(-1, 0))
        {
            canvas.Local(0f, 0f, 3f, TileCanvas.Side, s_middle);
            canvas.Local(3f, 0f, 1.5f, TileCanvas.Side, s_thin);
        }
    }
}
