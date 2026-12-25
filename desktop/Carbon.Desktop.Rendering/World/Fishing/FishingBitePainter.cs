// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>The mark of a bite, in cells above the float: it pops at 1.3 times its size and settles.</summary>
internal static class FishingBitePainter
{
    public const float Pop = 1.3f;
    private const float PopSeconds = 0.1f;
    private const float SettleSeconds = 0.14f;
    private const float Rise = 14f;

    // The box a standing hero takes around their position.
    private const float FigureHalfWidth = 10f;
    private const float FigureHeight = 28f;
    private const float FigureBelow = 7f;

    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);
    private static readonly ColorRgba s_brass = new(224, 202, 152, 255);
    private static readonly ColorRgba s_deep = new(214, 122, 62, 255);

    /// <summary>Gets the size of the mark <paramref name="age"/> seconds after the bite.</summary>
    public static float Scale(float age) => age < PopSeconds
        ? float.Lerp(0.6f, Pop, Math.Clamp(age / PopSeconds, 0f, 1f))
        : float.Lerp(Pop, 1f, Math.Clamp((age - PopSeconds) / SettleSeconds, 0f, 1f));

    /// <summary>
    /// Draws the mark above <paramref name="point"/>, the float's place; where that would cover the
    /// <paramref name="fisher"/>, it stands beside them.
    /// </summary>
    public static void Draw(GeometryBatch batch, Vector2 point, Vector2 fisher, float age, bool still)
    {
        float cell = PixelGround.Pixel(batch) * (still ? 1f : Scale(age));
        Vector2 foot = point + new Vector2(0f, -Rise);
        float clear = FigureHalfWidth + (3f * cell);
        if (MathF.Abs(foot.X - fisher.X) < clear && foot.Y + cell > fisher.Y - FigureHeight && foot.Y - (7f * cell) < fisher.Y + FigureBelow)
        {
            foot.X = fisher.X + (foot.X < fisher.X ? -clear : clear);
        }
        // Ink first, one cell around every part, then the parts: a head tapering to the dot.
        Cells(batch, foot, cell, -2.5f, -7f, 5f, 4f, s_outline);
        Cells(batch, foot, cell, -1.5f, -4f, 3f, 3f, s_outline);
        Cells(batch, foot, cell, -1.5f, -1f, 3f, 2f, s_outline);
        Cells(batch, foot, cell, -1.5f, -6f, 3f, 2f, s_brass);
        Cells(batch, foot, cell, -1.5f, -5f, 3f, 1f, s_deep);
        Cells(batch, foot, cell, -0.5f, -4f, 1f, 2f, s_brass);
        Cells(batch, foot, cell, -0.5f, -1f, 1f, 1f, s_brass);
    }

    private static void Cells(GeometryBatch batch, Vector2 foot, float cell, float column, float row, float columns, float rows, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(foot.X + (column * cell), foot.Y + (row * cell), columns * cell, rows * cell), color);
}
