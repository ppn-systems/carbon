// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>Bakes the shade under the things that stand on a floor, as wide as what their art shows at its foot.</summary>
internal static class ContactShadeBaker
{
    /// <summary>One art pixel of the look, in units of a 32-unit tile.</summary>
    public const float ArtPixel = 1.5f;

    // The shade under things that stand: the shared shadow colour of the look (#121628) in two steps.
    private static readonly ColorRgba s_contactNear = SunShadow.Shade(90);
    private static readonly ColorRgba s_contactFar = SunShadow.Shade(45);

    /// <summary>
    /// Where the opaque part of a standing thing ends, in world units: its sides, its lowest edge and whether it is round there.
    /// </summary>
    public readonly record struct Foot(float Left, float Right, float Bottom, bool Round);

    /// <summary>
    /// The foot of the opaque shapes of a piece of art stamped at (<paramref name="x"/>, <paramref name="y"/>). The art is
    /// authored over <paramref name="tilesWide"/> by <paramref name="tilesHigh"/> tiles of 32 units and turned by quarter turns.
    /// It is round when the largest of its opaque shapes is an ellipse. Art with no opaque shape stands on its whole footprint.
    /// </summary>
    public static Foot FootOf(
        ReadOnlySpan<CompiledVectorShape> shapes,
        float x,
        float y,
        float s,
        int tilesWide,
        int tilesHigh,
        int turns)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        float largest = 0f;
        bool round = false;
        foreach (ref readonly CompiledVectorShape shape in shapes)
        {
            if (shape.Color.A != byte.MaxValue)
            {
                continue;
            }

            Vector2 low = new(float.MaxValue);
            Vector2 high = new(float.MinValue);
            shape.Grow(ref low, ref high);
            Vector2 rim = new(shape.HasOutline ? shape.OutlineThickness : 0f);
            min = Vector2.Min(min, low - rim);
            max = Vector2.Max(max, high + rim);

            float area = (high.X - low.X) * (high.Y - low.Y);
            if (area > largest)
            {
                largest = area;
                round = shape.Kind == VectorShapeKind.Ellipse;
            }
        }

        if (largest <= 0f)
        {
            return Whole(x, y, s, tilesWide, tilesHigh);
        }

        float u = s / 32f;
        float width = tilesWide * 32f;
        float height = tilesHigh * 32f;
        (Vector2 a, Vector2 b) = (turns & 3) switch
        {
            1 => (new Vector2(height - max.Y, min.X), new Vector2(height - min.Y, max.X)),
            2 => (new Vector2(width - max.X, height - max.Y), new Vector2(width - min.X, height - min.Y)),
            3 => (new Vector2(min.Y, width - max.X), new Vector2(max.Y, width - min.X)),
            _ => (min, max),
        };
        return new Foot(x + (a.X * u), x + (b.X * u), y + (b.Y * u), round);
    }

    /// <summary>The foot of a thing with no art of its own: its footprint, a little above the lower edge.</summary>
    public static Foot Whole(float x, float y, float s, int tilesWide, int tilesHigh) =>
        new(x, x + (tilesWide * s), y + (tilesHigh * s) - (s / 8f), Round: false);

    /// <summary>
    /// Bakes the contact shade of a foot: draw it before the thing. It is inset one art pixel from the sides of the foot and
    /// starts one art pixel above its lowest edge, two rows of the near tone and one of the far. A round foot steps in row by
    /// row where a straight one is a bar.
    /// </summary>
    public static void Bake(ChunkMeshBuilder builder, in Foot foot, float s)
    {
        float pixel = s / 32f * ArtPixel;
        float top = foot.Bottom - pixel;
        float left = foot.Left + pixel;
        float width = foot.Right - foot.Left - (2f * pixel);
        if (!foot.Round)
        {
            builder.AddRectangle(new RectangleF(left, top, width, 2f * pixel), s_contactNear);
            builder.AddRectangle(new RectangleF(left, top + (2f * pixel), width, pixel), s_contactFar);
            return;
        }

        for (int row = 0; row < 3; row++)
        {
            float step = row * 2f * pixel;
            builder.AddRectangle(
                new RectangleF(left + step, top + (row * pixel), width - (2f * step), pixel),
                row < 2 ? s_contactNear : s_contactFar);
        }
    }
}
