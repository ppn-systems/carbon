// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>The square ring of cells that calls the eye to the hero: it pulses out, and closes in when the map opens.</summary>
internal static class HeroRing
{
    internal const float Period = 1.6f;
    internal const float CloseSeconds = 0.4f;

    private const float Cell = 2f;
    private const float Near = 10f;
    private const float Far = 22f;
    private const float Resting = 14f;
    private const float ClosingFrom = 48f;

    private static readonly ColorRgba s_ring = new(236, 240, 245, 255);

    /// <summary>Gets the ring's radius and alpha at <paramref name="seconds"/>.</summary>
    internal static (float Radius, byte Alpha) Pulse(float seconds, bool still)
    {
        if (still)
        {
            return (Resting, 200);
        }

        float phase = seconds % Period / Period;
        return (Near + ((Far - Near) * phase), (byte)(230f * (1f - phase)));
    }

    /// <summary>Draws the pulsing ring around <paramref name="center"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 center, in MapLook look)
    {
        (float radius, byte alpha) = Pulse(look.Seconds, look.Still);
        Square(batch, center, radius, s_ring with { A = alpha });
    }

    /// <summary>Draws the ring that closes onto the hero in the first moments of an opened map.</summary>
    public static void DrawClosing(GeometryBatch batch, Vector2 center, float sinceOpened, bool still)
    {
        if (still || sinceOpened < 0f || sinceOpened >= CloseSeconds)
        {
            return;
        }

        float left = 1f - (sinceOpened / CloseSeconds);
        Square(batch, center, Resting + ((ClosingFrom - Resting) * left * left), s_ring);
    }

    // The corner cells are left out, so the square reads as a ring.
    private static void Square(GeometryBatch batch, Vector2 center, float radius, ColorRgba color)
    {
        float half = MathF.Round(radius / Cell) * Cell;
        float x = MathF.Round(center.X);
        float y = MathF.Round(center.Y);
        float length = (half * 2f) - (Cell * 2f);
        batch.FillRectangle(new RectangleF(x - half + Cell, y - half, length, Cell), color);
        batch.FillRectangle(new RectangleF(x - half + Cell, y + half - Cell, length, Cell), color);
        batch.FillRectangle(new RectangleF(x - half, y - half + Cell, Cell, length), color);
        batch.FillRectangle(new RectangleF(x + half - Cell, y - half + Cell, Cell, length), color);
    }
}
