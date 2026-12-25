// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>The drops a shaking pet throws off: a pure function of who it is and how long it has shaken.</summary>
internal static class PetDrops
{
    private const int Count = 9;
    private const float Fall = 26f;

    private static readonly ColorRgba s_water = new(186, 226, 255, 255);
    private static readonly ColorRgba s_edge = new(34, 72, 122, 255);

    /// <summary>
    /// Draws the drops in flight around the pet standing at <paramref name="foot"/>; none with Reduce Motion or on the
    /// Low preset, which has no outlines.
    /// </summary>
    public static void Draw(GeometryBatch batch, Vector2 foot, float height, float seconds, ulong id, bool reduceMotion)
    {
        if (reduceMotion || batch.MinLineThickness == 0f)
        {
            return;
        }

        Vector2 middle = foot + new Vector2(0f, -height * 0.5f);
        for (int i = 0; i < Count; i++)
        {
            // Each leaves in its own moment and way, evenly round the body.
            float born = i % 3 * 0.18f;
            float age = seconds - born;
            if (age is < 0f or > 0.4f)
            {
                continue;
            }

            float angle = (i + (id % 5UL * 0.2f)) / Count * MathF.Tau;
            (float sin, float cos) = MathF.SinCos(angle);
            float reach = (height * 0.3f) + (age * 36f);
            Vector2 at = middle + new Vector2(cos * reach, (sin * reach * 0.55f) + (Fall * age * age * 4f));
            batch.FillRectangle(new RectangleF(MathF.Round(at.X) - 2f, MathF.Round(at.Y) - 2f, 4f, 4f), s_edge);
            batch.FillRectangle(new RectangleF(MathF.Round(at.X) - 1f, MathF.Round(at.Y) - 1f, 2f, 2f), s_water);
        }
    }
}
