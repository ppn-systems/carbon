// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// A tile of solid rock: its top falling into the dark in three stepped tones, the lit lip towards a floor beside or behind
/// it, and the face of the wall that stands north of a floor, <see cref="Tall"/> units high and <see cref="Thin"/> where
/// the rock is one tile thick.
/// </summary>
internal static class RockPainter
{
    /// <summary>How high a wall stands: the tile itself and a band of the rock tile behind it.</summary>
    public const float Tall = 40f;

    /// <summary>How high a wall one tile thick stands.</summary>
    public const float Thin = 28f;

    private const float FootHeight = 4.5f;
    private const float CrestHeight = 3f;
    private const float Lip = 3f;
    private const uint RaggedSalt = 11u;
    private const uint ClusterSalt = 13u;

    private static readonly ColorRgba[] s_tops = [new(0x2C, 0x30, 0x45), new(0x1B, 0x1E, 0x2D), new(0x08, 0x0A, 0x0F)];
    private static readonly ColorRgba s_pebble = new(0x39, 0x3F, 0x57);
    private static readonly ColorRgba s_lipLit = new(0x6E, 0x77, 0x9A);
    private static readonly ColorRgba s_lipDim = new(0x45, 0x4B, 0x66);

    /// <summary>Paints the tile of <paramref name="canvas"/>, which is rock.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around, in WallStyle style)
    {
        int depth = around.Depth();
        canvas.Local(0f, 0f, TileCanvas.Side, TileCanvas.Side, s_tops[depth - 1]);
        if (depth < s_tops.Length)
        {
            Ragged(in canvas, in around, depth);
        }

        bool faces = !around.Rock(0, 1);
        if (faces)
        {
            float height = around.Rock(0, -1) ? Tall : Thin;
            WallFacePainter.Paint(in canvas, in around, canvas.Top + TileCanvas.Side, height, in style, FootHeight, CrestHeight);
        }
        else if (!around.Rock(0, 2))
        {
            // The upper band of the tall wall whose foot lies in the tile south of this one.
            WallFacePainter.Paint(
                in canvas, around.South(1), canvas.Top + (TileCanvas.Side * 2f), Tall, in style, FootHeight,
                CrestHeight);
        }

        Lips(in canvas, in around, faces);
    }

    // The next tone comes into this one in broken steps, so that the fall into the dark is no ring of squares.
    private static void Ragged(in TileCanvas canvas, in RockNeighbourhood around, int depth)
    {
        ColorRgba deeper = s_tops[depth];
        for (int side = 0; side < 4; side++)
        {
            (int dx, int dy) = side switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };
            if (around.Depth(dx, dy) <= depth)
            {
                continue;
            }

            for (int i = 0; i < 4; i++)
            {
                uint draw = CellHash.Of((canvas.TileX * 4) + i, (canvas.TileY * 4) + side, RaggedSalt);
                float reach = 3f * (draw % 4u);
                float at = i * 8f;
                switch (side)
                {
                    case 0: canvas.Local(at, 0f, 8f, reach, deeper); break;
                    case 1: canvas.Local(TileCanvas.Side - reach, at, reach, 8f, deeper); break;
                    case 2: canvas.Local(at, TileCanvas.Side - reach, 8f, reach, deeper); break;
                    default: canvas.Local(0f, at, reach, 8f, deeper); break;
                }
            }
        }

        uint cluster = CellHash.Of(canvas.TileX, canvas.TileY, ClusterSalt);
        if (depth == 1 && cluster % 3u == 0u)
        {
            float x = 6f + ((cluster >> 4) % 6u * 3f);
            float y = 6f + ((cluster >> 8) % 6u * 3f);
            canvas.Local(x, y, 4.5f, 3f, s_pebble);
            canvas.Local(x + 3f, y + 3f, 3f, 1.5f, s_pebble);
        }
    }

    // The top of the rock shows a lip of two cells towards every floor it does not stand a face to.
    private static void Lips(in TileCanvas canvas, in RockNeighbourhood around, bool faces)
    {
        // A face tile draws its own sides; only the lip behind a thin wall is left to draw.
        if (!around.Rock(0, -1))
        {
            canvas.Local(0f, 0f, TileCanvas.Side, Lip, s_lipLit);
        }

        if (faces)
        {
            return;
        }

        if (!around.Rock(-1, 0))
        {
            canvas.Local(0f, 0f, Lip, TileCanvas.Side, s_lipLit);
        }

        if (!around.Rock(1, 0))
        {
            canvas.Local(TileCanvas.Side - Lip, 0f, Lip, TileCanvas.Side, s_lipDim);
        }

        // A floor only across a corner still shows a cell of the lip, so that the edge does not break there.
        if (!around.Rock(-1, -1) && around.Rock(-1, 0) && around.Rock(0, -1))
        {
            canvas.Local(0f, 0f, Lip, Lip, s_lipLit);
        }

        if (!around.Rock(1, -1) && around.Rock(1, 0) && around.Rock(0, -1))
        {
            canvas.Local(TileCanvas.Side - Lip, 0f, Lip, Lip, s_lipDim);
        }

        if (!around.Rock(-1, 1) && around.Rock(-1, 0) && around.Rock(0, 1))
        {
            canvas.Local(0f, TileCanvas.Side - Lip, Lip, Lip, s_lipLit);
        }

        if (!around.Rock(1, 1) && around.Rock(1, 0) && around.Rock(0, 1))
        {
            canvas.Local(TileCanvas.Side - Lip, TileCanvas.Side - Lip, Lip, Lip, s_lipDim);
        }
    }
}
