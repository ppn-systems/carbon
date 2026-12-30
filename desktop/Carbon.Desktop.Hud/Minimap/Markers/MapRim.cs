// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>
/// The one rim of both maps: brass between two near-black lines, lit on top and left, shaded on bottom and right.
/// </summary>
internal static class MapRim
{
    public const float Brass = 3f;

    public static readonly ColorRgba Lit = HudCardColors.Brass;
    public static readonly ColorRgba Shade = new(138, 116, 74, 255);

    private const float Line = 1f;
    private const int ArcSteps = 96;

    /// <summary>Draws the rim just outside <paramref name="map"/>.</summary>
    public static void Around(GeometryBatch batch, in RectangleF map)
    {
        Band(batch, Grow(in map, Line + Brass + Line), Line, CellArt.Outline, CellArt.Outline);
        Band(batch, Grow(in map, Line + Brass), Brass, Lit, Shade);
        Band(batch, Grow(in map, Line), Line, CellArt.Outline, CellArt.Outline);
    }

    /// <summary>Draws the rim as a ring from <paramref name="radius"/> outward.</summary>
    public static void Ring(GeometryBatch batch, Vector2 center, float radius)
    {
        batch.DrawCircle(center, radius + Brass + Line, CellArt.Outline, ArcSteps, Line * 2f);
        for (int i = 0; i < ArcSteps; i++)
        {
            float from = MathF.Tau * i / ArcSteps;
            float to = MathF.Tau * (i + 1) / ArcSteps;
            Vector2 a = new(MathF.Cos(from), MathF.Sin(from));
            Vector2 b = new(MathF.Cos(to), MathF.Sin(to));

            // The upper left faces the light.
            ColorRgba color = a.X + a.Y + b.X + b.Y < 0f ? Lit : Shade;
            batch.DrawLine(center + (a * (radius + (Brass * 0.5f))), center + (b * (radius + (Brass * 0.5f))), color, Brass);
        }

        batch.DrawCircle(center, radius, CellArt.Outline, ArcSteps, Line);
    }

    private static RectangleF Grow(in RectangleF rect, float by) => new(rect.X - by, rect.Y - by, rect.Width + (by * 2f), rect.Height + (by * 2f));

    // A frame of the given thickness just inside outer.
    private static void Band(GeometryBatch batch, RectangleF outer, float thickness, ColorRgba lit, ColorRgba shade)
    {
        batch.FillRectangle(new RectangleF(outer.X, outer.Bottom - thickness, outer.Width, thickness), shade);
        batch.FillRectangle(new RectangleF(outer.Right - thickness, outer.Y, thickness, outer.Height), shade);
        batch.FillRectangle(new RectangleF(outer.X, outer.Y, outer.Width, thickness), lit);
        batch.FillRectangle(new RectangleF(outer.X, outer.Y, thickness, outer.Height), lit);
    }
}
