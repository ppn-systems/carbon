// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>
/// The float, five cells by seven: ember above cream, inside one cell of outline, cut where the water covers it. A bare
/// hook may hang under it.
/// </summary>
internal static class FishingFloatPainter
{
    /// <summary>The cells of the float above its point on the water.</summary>
    public const int Above = 4;

    public const int Height = 7;

    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);
    private static readonly ColorRgba s_ember = new(214, 122, 62, 255);
    private static readonly ColorRgba s_lit = new(242, 168, 107, 255);
    private static readonly ColorRgba s_cream = new(224, 202, 152, 255);
    private static readonly ColorRgba s_pale = new(236, 240, 245, 255);
    private static readonly ColorRgba s_steel = new(188, 198, 214, 255);

    /// <summary>Gets where the line meets the float.</summary>
    public static Vector2 Top(GeometryBatch batch, in FloatPose pose) =>
        pose.Point + new Vector2(0f, (pose.Under - Above) * PixelGround.Pixel(batch));

    public static void Draw(GeometryBatch batch, in FloatPose pose)
    {
        if (!pose.Shown)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        int x = (int)MathF.Round(pose.Point.X / px) - 2;
        int y = (int)MathF.Round(pose.Point.Y / px) - Above + pose.Under;
        // In the water nothing shows below the line it floats at; in the air the whole float does.
        int rows = pose.Afloat ? Height - pose.Under - 1 : Height;
        for (int row = 0; row < rows; row++)
        {
            bool cap = row is 0 or Height - 1;
            PixelGround.Block(batch, px, x + (cap ? 1 : 0), y + row, cap ? 3 : 5, 1, s_outline);
            if (cap)
            {
                continue;
            }

            ColorRgba body = row <= 3 ? s_ember : s_cream;
            PixelGround.Block(batch, px, x + 1, y + row, 3, 1, body);
            if (row is 1 or 2)
            {
                PixelGround.Block(batch, px, x + 1, y + row, 1, 1, row == 1 ? s_pale : s_lit);
            }
        }

        if (pose.Hook)
        {
            Hook(batch, px, x + 2, y + Height);
        }
    }

    // A short leader and the bend of a hook with nothing on it.
    private static void Hook(GeometryBatch batch, float px, int column, int row)
    {
        PixelGround.Block(batch, px, column, row, 1, 4, s_steel);
        PixelGround.Block(batch, px, column - 2, row + 4, 3, 1, s_steel);
        PixelGround.Block(batch, px, column - 3, row + 2, 1, 2, s_steel);
    }
}
