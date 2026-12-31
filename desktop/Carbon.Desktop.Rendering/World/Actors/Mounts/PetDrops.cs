// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>The drops a shaking pet throws off: a pure function of who it is and how long it has shaken.</summary>
internal static class PetDrops
{
    private const int Count = 22;
    private const float Life = 0.42f;
    private const float Gravity = 320f;

    private static readonly ColorRgba s_light = new(214, 240, 255, 255);
    private static readonly ColorRgba s_water = new(112, 184, 244, 255);

    /// <summary>
    /// Draws the drops in flight around the pet standing at <paramref name="foot"/>, each one or two art cells thrown up
    /// and out in an arc; none with Reduce Motion or on the Low preset, which has no art cell.
    /// </summary>
    public static void Draw(GeometryBatch batch, Vector2 foot, float height, float seconds, ulong id, bool reduceMotion)
    {
        float cell = batch.MinLineThickness;
        if (reduceMotion || cell == 0f)
        {
            return;
        }

        Vector2 middle = foot + new Vector2(0f, -height * 0.5f);
        for (int i = 0; i < Count; i++)
        {
            // Each leaves in its own moment, way and speed; the golden ratio spreads them without a pattern.
            float spread = i * 0.618034f % 1f;
            float born = i % 4 * 0.1f;
            float age = seconds - born;
            if (age < 0f || age > Life)
            {
                continue;
            }

            // Over the upper half and a little below the level on both sides.
            float angle = MathF.PI * (0.9f + (1.2f * ((spread + (id % 7UL * 0.13f)) % 1f)));
            (float sin, float cos) = MathF.SinCos(angle);
            float speed = 42f + (30f * (i * 0.381966f % 1f));
            Vector2 way = new(cos, sin);
            Vector2 at = middle + (way * ((height * 0.28f) + (speed * age))) + new Vector2(0f, 0.5f * Gravity * age * age);
            float side = i % 3 == 0 ? cell * 2f : cell;
            batch.FillRectangle(
                new RectangleF(MathF.Floor(at.X / cell) * cell, MathF.Floor(at.Y / cell) * cell, side, side),
                i % 2 == 0 ? s_light : s_water);
        }
    }
}
