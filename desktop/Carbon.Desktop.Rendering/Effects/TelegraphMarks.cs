// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// The lines that tell one zone from another (ADR-158), each one art pixel thick and in the colour of its zone: dashed
/// lines to where a blow is aimed, the cracks of a slam and the rune of a marked spell. Zero allocation.
/// </summary>
internal static class TelegraphMarks
{
    private const float DashCells = 6f;
    private const float GapCells = 3f;

    private const int Cracks = 6;
    private const float CrackShare = 0.8f;     // of the slam's radius, when the fill is full
    private const float FirstCrackAngle = 0.35f;

    private const int RuneArm = 6;             // art pixels from the middle of the rune to a point

    // How far a crack steps aside from its way, in art pixels, one entry for every three along it.
    private static ReadOnlySpan<sbyte> Zigzag => [0, 1, 0, -1, -1, 1, 1, 0];

    /// <summary>Whether the pixel <paramref name="cells"/> along a dashed line is part of a dash.</summary>
    public static bool Dash(float cells)
    {
        float place = cells % (DashCells + GapCells);
        return (place < 0f ? place + DashCells + GapCells : place) < DashCells;
    }

    /// <summary>A dashed line of art pixels, its dashes drifting toward the far end.</summary>
    public static void Dashes(GeometryBatch batch, Vector2 from, Vector2 to, ColorRgba color, float drift)
    {
        float px = PixelGround.Pixel(batch);
        Vector2 delta = to - from;
        float length = delta.Length();
        int steps = (int)(length / px);
        for (int i = 0; i < steps; i++)
        {
            if (Dash(i - drift))
            {
                Vector2 at = from + (delta * (i * px / length));
                PixelGround.Block(batch, px, (int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px), 1, 1, color);
            }
        }
    }

    /// <summary>Six cracks run from the feet of a slam and grow with <paramref name="fill"/>.</summary>
    public static void SlamCracks(GeometryBatch batch, Vector2 feet, float radius, float fill, ColorRgba color)
    {
        float px = PixelGround.Pixel(batch);
        for (int crack = 0; crack < Cracks; crack++)
        {
            (float sin, float cos) = MathF.SinCos(FirstCrackAngle + (crack * MathF.Tau / Cracks));
            Vector2 along = new(cos, sin);
            Vector2 aside = new(-sin, cos);

            // Uneven lengths, so that it reads as broken ground and not as a wheel.
            float share = (crack % 3) switch { 0 => 1f, 1 => 0.82f, _ => 0.92f };
            int steps = (int)(radius * CrackShare * share * fill / px);
            for (int i = 1; i <= steps; i++)
            {
                int bend = Zigzag[((i / 3) + (crack * 3)) % Zigzag.Length];
                Vector2 at = feet + (along * (i * px)) + (aside * (bend * px));
                PixelGround.Block(batch, px, (int)MathF.Floor(at.X / px), (int)MathF.Floor(at.Y / px), 1, 1, color);
            }
        }
    }

    /// <summary>A still four-pointed rune in the middle of a marked spell.</summary>
    public static void Rune(GeometryBatch batch, Vector2 centre, ColorRgba color)
    {
        float px = PixelGround.Pixel(batch);
        int cx = (int)MathF.Floor(centre.X / px);
        int cy = (int)MathF.Floor(centre.Y / px);
        for (int i = 2; i <= RuneArm; i++)
        {
            PixelGround.Block(batch, px, cx + i, cy, 1, 1, color);
            PixelGround.Block(batch, px, cx - i, cy, 1, 1, color);
            PixelGround.Block(batch, px, cx, cy + i, 1, 1, color);
            PixelGround.Block(batch, px, cx, cy - i, 1, 1, color);
        }

        // The waist of the star: a diamond one pixel thick joins its points.
        for (int corner = 0; corner < 4; corner++)
        {
            int sx = (corner & 1) == 0 ? -1 : 1;
            int sy = (corner & 2) == 0 ? -1 : 1;
            PixelGround.Block(batch, px, cx + (2 * sx), cy + sy, 1, 1, color);
            PixelGround.Block(batch, px, cx + sx, cy + (2 * sy), 1, 1, color);
        }
    }
}
