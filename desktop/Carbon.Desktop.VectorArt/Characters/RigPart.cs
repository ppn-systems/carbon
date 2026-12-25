// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// One convex polygon of a hairstyle or a worn piece, in design units. A shaded part carries the two strips the one light
/// (upper left) puts on it, cut once from the polygon: one art pixel wide at its left and right edge.
/// </summary>
internal sealed class RigPart
{
    /// <summary>Width of a light or shade strip, about one art pixel.</summary>
    internal const float StripWidth = 1.5f;

    /// <summary>Most points a part has, so a painter's stack buffer always holds one after a cut.</summary>
    internal const int MaxPoints = 8;

    public RigPart(PartTone tone, bool outlined, bool shaded, params ReadOnlySpan<(float X, float Y)> points)
    {
        if (points.Length is < 3 or > MaxPoints)
        {
            throw new ArgumentOutOfRangeException(nameof(points), points.Length, "a part has 3 to 8 points");
        }

        this.Tone = tone;
        this.Outlined = outlined;
        Vector2[] outline = new Vector2[points.Length];
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        for (int i = 0; i < points.Length; i++)
        {
            outline[i] = new Vector2(points[i].X, points[i].Y);
            minX = MathF.Min(minX, outline[i].X);
            maxX = MathF.Max(maxX, outline[i].X);
        }

        this.Points = outline;
        this.LeftStrip = shaded ? Strip(outline, minX + StripWidth, keepBelow: true) : [];
        this.RightStrip = shaded ? Strip(outline, maxX - StripWidth, keepBelow: false) : [];
    }

    public PartTone Tone { get; }

    /// <summary>Gets whether the part belongs to the silhouette and takes the dark outline.</summary>
    public bool Outlined { get; }

    public Vector2[] Points { get; }

    public Vector2[] LeftStrip { get; }

    public Vector2[] RightStrip { get; }

    /// <summary>
    /// Cuts a convex polygon by a line <c>x = limit</c> (or <c>y = limit</c> when <paramref name="horizontal"/>) and keeps
    /// the side below or above it. <paramref name="output"/> holds at least one point more than the input.
    /// </summary>
    internal static int Cut(ReadOnlySpan<Vector2> input, Span<Vector2> output, float limit, bool keepBelow, bool horizontal)
    {
        int count = 0;
        for (int i = 0; i < input.Length; i++)
        {
            Vector2 a = input[i];
            Vector2 b = input[(i + 1) % input.Length];
            float da = (horizontal ? a.Y : a.X) - limit;
            float db = (horizontal ? b.Y : b.X) - limit;
            bool keepA = keepBelow ? da <= 0f : da >= 0f;
            bool keepB = keepBelow ? db <= 0f : db >= 0f;
            if (keepA)
            {
                output[count++] = a;
            }

            if (keepA != keepB && da != db)
            {
                output[count++] = Vector2.Lerp(a, b, da / (da - db));
            }
        }

        return count;
    }

    private static Vector2[] Strip(Vector2[] outline, float limit, bool keepBelow)
    {
        Span<Vector2> cut = stackalloc Vector2[MaxPoints + 2];
        int count = Cut(outline, cut, limit, keepBelow, horizontal: false);
        return count >= 3 ? cut[..count].ToArray() : [];
    }
}
