// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>A strip of the shade under a crown: how far it reaches from the trunk, in cells.</summary>
/// <param name="Left">Cells west of the middle.</param>
/// <param name="Right">Cells east of the middle.</param>
internal readonly record struct ShadeStrip(int Left, int Right);

/// <summary>
/// The outline of the shade under a crown: an ellipse of strips, each four art pixels tall, whose edge runs in and out
/// by one to three cells from strip to strip, so no two points of it repeat and it never draws a star. A pure function
/// of the tree's seed.
/// </summary>
internal static class CrownShadeShape
{
    /// <summary>The most strips a crown's shade has.</summary>
    public const int MaxStrips = 24;

    /// <summary>Art pixels a strip is tall.</summary>
    public const int StripCells = 4;

    /// <summary>Gets how many strips the shade of a crown is drawn in.</summary>
    /// <param name="halfHeight">Half the shade's height, in art pixels.</param>
    public static int Strips(float halfHeight) => Math.Clamp((int)MathF.Round(2f * halfHeight / StripCells), 2, MaxStrips);

    /// <summary>Writes the strips of the shade, north to south.</summary>
    /// <param name="seed">The tree's seed.</param>
    /// <param name="halfWidth">Half the shade's width, in art pixels.</param>
    /// <param name="strips">The strips to write, <see cref="Strips"/> of them.</param>
    public static void Write(uint seed, int halfWidth, Span<ShadeStrip> strips)
    {
        float half = strips.Length * 0.5f;
        int west = 99;
        int east = 99;
        for (int i = 0; i < strips.Length; i++)
        {
            float dy = (i + 0.5f - half) / half;
            float reach = halfWidth * MathF.Sqrt(MathF.Max(0f, 1f - (dy * dy)));
            west = Offset(seed, 110 + i, west);
            east = Offset(seed, 150 + i, east);

            strips[i] = new ShadeStrip(
                Math.Max(0, (int)MathF.Round(reach + west)),
                Math.Max(0, (int)MathF.Round(reach + east)));
        }
    }

    // -3 to 3 cells, never the step of the strip before.
    private static int Offset(uint seed, int salt, int before)
    {
        int offset = (int)(AmbientAnimator.Hash01(seed, salt) * 6f) - 3;
        return offset >= before ? offset + 1 : offset;
    }
}
