// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Desktop.Rendering.Water;

namespace Carbon.Desktop.Hud.Water;

/// <summary>
/// The underwater post-filter (ADR-032 D13), drawn over the world and under the HUD as <see cref="UnderwaterLook"/>
/// says: a thin water tint, shafts of daylight, a blue fog closing in from the screen edge around a clear circle of
/// view, drifting light caustics on the surface, and square bubbles rising on the pixel grid while diving. Geometry
/// only; allocation-free.
/// </summary>
internal static class UnderwaterFilterWidget
{
    private const int FogRings = 14;
    private const int RingSegments = 48;
    private const int Caustics = 7;
    private const int Bubbles = 10;
    private const float ShaftSwaySeconds = 20f;

    private static readonly ColorRgba s_shaft = new(191, 233, 245);

    // Each shaft: where its head is on the top edge, its width there, how far down it reaches (all as fractions of the
    // view) and its opacity.
    private static readonly (float X, float Width, float Reach, byte Alpha)[] s_shafts =
    [
        (0.14f, 0.075f, 0.92f, 14),
        (0.37f, 0.040f, 0.70f, 10),
        (0.55f, 0.095f, 1.00f, 18),
        (0.79f, 0.052f, 0.80f, 12),
    ];

    /// <summary>Draws the filter for <paramref name="look"/>; nothing on land or while wading.</summary>
    /// <param name="batch">The screen-space geometry batch.</param>
    /// <param name="look">The underwater look.</param>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <param name="motion">The clock, pixel grid and motion settings.</param>
    public static void DrawGeometry(GeometryBatch batch, in UnderwaterLook look, int viewportWidth, int viewportHeight, in VeilMotion motion)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!look.IsVisible || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        batch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), look.Tint);

        Vector2 centre = new(viewportWidth * 0.5f, viewportHeight * 0.5f);
        float halfDiagonal = MathF.Sqrt((centre.X * centre.X) + (centre.Y * centre.Y));
        if (look.CausticsAlpha > 0)
        {
            DrawCaustics(batch, look.CausticsAlpha, viewportWidth, viewportHeight, motion.Time);
        }

        if (motion.Shafts && look.ShaftStrength > 0f)
        {
            DrawShafts(batch, look.ShaftStrength, viewportWidth, viewportHeight, motion.Still ? 0f : motion.Time);
        }

        if (look.Fog.A > 0)
        {
            DrawFog(batch, centre, look.ClearRadiusFraction * halfDiagonal, halfDiagonal + 2f, look.Fog);
        }

        if (look.IsSubmerged)
        {
            DrawBubbles(batch, centre, viewportHeight, motion.ArtPixel, motion.Time);
        }
    }

    // Daylight broken by the waves: slanted beams from the upper left, soft at both sides and dying out downwards.
    private static void DrawShafts(GeometryBatch batch, float strength, int width, int height, float time)
    {
        for (int i = 0; i < s_shafts.Length; i++)
        {
            (float x, float share, float reach, byte alpha) = s_shafts[i];
            float sway = MathF.Sin((time * MathF.Tau / ShaftSwaySeconds) + (i * 1.9f));
            float head = width * (x + (0.012f * sway));
            float headWidth = width * share;
            float bottom = height * reach;
            float slant = bottom * (0.30f + (0.04f * sway));
            float spread = headWidth * 0.6f;

            ColorRgba lit = new(s_shaft.R, s_shaft.G, s_shaft.B, (byte)(alpha * strength));
            ColorRgba gone = new(s_shaft.R, s_shaft.G, s_shaft.B, 0);
            Vector2 topLeft = new(head, 0f);
            Vector2 topMiddle = new(head + (headWidth * 0.5f), 0f);
            Vector2 topRight = new(head + headWidth, 0f);
            Vector2 lowLeft = new(head + slant - spread, bottom);
            Vector2 lowMiddle = new(head + slant + (headWidth * 0.5f), bottom);
            Vector2 lowRight = new(head + slant + headWidth + spread, bottom);

            // Two halves, bright down the middle and clear at the sides.
            batch.FillTriangle(topLeft, topMiddle, lowMiddle, gone, lit, gone);
            batch.FillTriangle(topLeft, lowMiddle, lowLeft, gone, gone, gone);
            batch.FillTriangle(topMiddle, topRight, lowMiddle, lit, gone, gone);
            batch.FillTriangle(topRight, lowRight, lowMiddle, gone, gone, gone);
        }
    }

    // Rings from the clear radius out past the corners, each a little more opaque than the one inside it, blended
    // across each ring so no step shows.
    private static void DrawFog(GeometryBatch batch, Vector2 centre, float clearRadius, float outerRadius, ColorRgba fog)
    {
        float step = (outerRadius - clearRadius) / FogRings;
        for (int ring = 0; ring < FogRings; ring++)
        {
            float r0 = clearRadius + (ring * step);
            float r1 = r0 + step;
            ColorRgba inner = FogAt(fog, ring / (float)FogRings);
            ColorRgba outer = FogAt(fog, (ring + 1f) / FogRings);
            for (int s = 0; s < RingSegments; s++)
            {
                float a0 = s * MathF.Tau / RingSegments;
                float a1 = (s + 1) * MathF.Tau / RingSegments;
                Vector2 d0 = new(MathF.Cos(a0), MathF.Sin(a0));
                Vector2 d1 = new(MathF.Cos(a1), MathF.Sin(a1));
                Vector2 inner0 = centre + (d0 * r0);
                Vector2 inner1 = centre + (d1 * r0);
                Vector2 outer0 = centre + (d0 * r1);
                Vector2 outer1 = centre + (d1 * r1);
                batch.FillTriangle(inner0, outer0, outer1, inner, outer, outer);
                batch.FillTriangle(inner0, outer1, inner1, inner, outer, inner);
            }
        }
    }

    private static ColorRgba FogAt(ColorRgba fog, float k) => new(fog.R, fog.G, fog.B, (byte)(fog.A * k * k * (3f - (2f * k))));

    // Soft patches of light wandering across the water, each on its own slow Lissajous path.
    private static void DrawCaustics(GeometryBatch batch, byte alpha, int width, int height, float time)
    {
        for (int i = 0; i < Caustics; i++)
        {
            float phase = i * 1.7f;
            float x = width * (0.5f + (0.42f * MathF.Sin((time * 0.11f) + phase)));
            float y = height * (0.5f + (0.40f * MathF.Sin((time * 0.083f) + (phase * 1.3f))));
            float radius = 36f + (22f * (0.5f + (0.5f * MathF.Sin((time * 0.7f) + phase))));
            // A faint pool of light with a brighter rippling rim, like sunlight focused by the waves.
            batch.FillCircle(new Vector2(x, y), radius, new ColorRgba(190, 245, 255, (byte)(alpha * 0.14f)), 20);
            batch.DrawCircle(new Vector2(x, y), radius * (0.8f + (0.08f * MathF.Sin((time * 1.9f) + phase))), new ColorRgba(225, 252, 255, (byte)(alpha * 0.3f)), 24, 1.4f);
        }
    }

    // Bubbles rising from the diver at the centre of the view, wobbling and fading as they climb. Each is made of square
    // art pixels on the world's grid.
    private static void DrawBubbles(GeometryBatch batch, Vector2 centre, int viewportHeight, int pixel, float time)
    {
        float climb = viewportHeight * 0.32f;
        for (int i = 0; i < Bubbles; i++)
        {
            float t = Frac((time * 0.45f) + (i * 0.137f));
            float wobble = MathF.Sin((time * 4f) + (i * 2.3f)) * (4f + (6f * t));
            Vector2 p = centre + new Vector2((((i % 3) - 1) * 6f) + wobble, -12f - (t * climb));
            float x = MathF.Floor(p.X / pixel) * pixel;
            float y = MathF.Floor(p.Y / pixel) * pixel;
            byte alpha = (byte)(190 * (1f - t));
            ColorRgba rim = new(191, 233, 245, alpha);
            ColorRgba shine = new(255, 255, 255, alpha);
            switch (i % 3)
            {
                case 0: // a speck
                    Cell(batch, x, y, pixel, 0, 0, rim);
                    break;
                case 1: // a small bubble: lit on the upper left
                    Cell(batch, x, y, pixel, 0, 0, shine);
                    Cell(batch, x, y, pixel, 1, 0, rim);
                    Cell(batch, x, y, pixel, 0, 1, rim);
                    Cell(batch, x, y, pixel, 1, 1, rim);
                    break;
                default: // a ring of cells around a glint
                    Cell(batch, x, y, pixel, 1, 0, rim);
                    Cell(batch, x, y, pixel, 0, 1, rim);
                    Cell(batch, x, y, pixel, 2, 1, rim);
                    Cell(batch, x, y, pixel, 1, 2, rim);
                    Cell(batch, x, y, pixel, 1, 1, new ColorRgba(255, 255, 255, (byte)(alpha / 3)));
                    break;
            }
        }
    }

    private static void Cell(GeometryBatch batch, float x, float y, int pixel, int column, int row, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(x + (column * pixel), y + (row * pixel), pixel, pixel), color);

    private static float Frac(float v) => v - MathF.Floor(v);
}
