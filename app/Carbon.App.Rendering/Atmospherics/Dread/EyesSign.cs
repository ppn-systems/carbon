// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>A pair of eyes at the edge of the light: they open, look, and close. Drawn over the light map.</summary>
internal static class EyesSign
{
    private const float Opening = 0.9f;
    private const float Closing = 0.25f;

    // With motion or flashes reduced they only fade, briefly.
    private const float Soft = 0.3f;

    private static readonly ColorRgba s_eye = new(0xD6, 0xE2, 0x9A, 0xFF);
    private static readonly ColorRgba s_halo = new(0x9C, 0xB0, 0x60, 0x18);

    /// <summary>
    /// Draws the eyes at the sign's place, for a sign or for a creature that is really there. With
    /// <paramref name="still"/> they only fade in and out, briefly; a <paramref name="strength"/> below 1 is
    /// fainter.
    /// </summary>
    public static void Draw(GeometryBatch batch, in Sign sign, float pixel, bool still, float strength)
    {
        float open = Math.Clamp(
            MathF.Min(sign.Age / (still ? Soft : Opening), (sign.Seconds - sign.Age) / (still ? Soft : Closing)), 0f, 1f);
        open *= Math.Clamp(strength, 0f, 1f);
        if (open <= 0f)
        {
            return;
        }

        // Two slits, close together: narrow, so they read as a look and not as two marks on the floor.
        Vector2 middle = WildPixels.Snap(sign.Place + new Vector2(0f, -10f), pixel);
        float apart = pixel * (sign.Number % 2 == 0 ? 2f : 3f);
        ColorRgba lit = new(s_eye.R, s_eye.G, s_eye.B, (byte)(s_eye.A * open));
        for (int side = -1; side <= 1; side += 2)
        {
            // The inner end sits a pixel low, as a lowered brow.
            Vector2 eye = middle + new Vector2(side * apart, 0f);
            WildPixels.Block(batch, eye, -1, -1, 2, 3, s_halo, pixel);
            WildPixels.Block(batch, eye, side < 0 ? -1 : 0, -1, 1, 1, lit, pixel);
            WildPixels.Block(batch, eye, side < 0 ? 0 : -1, 0, 1, 1, lit, pixel);
        }
    }
}
