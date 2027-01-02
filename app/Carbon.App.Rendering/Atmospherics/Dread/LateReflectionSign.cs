// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>
/// The reflection in a crystal: a small pale figure that looks one way, and turns to the other only a moment after one
/// would. Drawn over the light map, within the face of the crystal.
/// </summary>
internal static class LateReflectionSign
{
    private const float TurnsAt = 1.7f;

    private static readonly ColorRgba s_body = new(0xD8, 0xCC, 0xFF, 0x80);
    private static readonly ColorRgba s_eye = new(0x1C, 0x10, 0x30, 0xE0);

    /// <summary>Draws the figure in the crystal.</summary>
    public static void Draw(GeometryBatch batch, in Sign sign, float pixel)
    {
        float shown = Math.Clamp(MathF.Min(sign.Age / 0.5f, (sign.Seconds - sign.Age) / 0.5f), 0f, 1f);
        if (shown <= 0f)
        {
            return;
        }

        Vector2 at = WildPixels.Snap(sign.Place + new Vector2(0f, -14f), pixel);
        ColorRgba body = new(s_body.R, s_body.G, s_body.B, (byte)(s_body.A * shown));
        float block = pixel * 2f;
        int look = (sign.Age < TurnsAt) == (sign.Number % 2 == 0) ? -1 : 1;
        WildPixels.Block(batch, at, -2, -6, 4, 4, body, block);
        WildPixels.Block(batch, at, -3, -2, 6, 5, body, block);
        WildPixels.Block(batch, at, -2, 3, 1, 3, body, block);
        WildPixels.Block(batch, at, 1, 3, 1, 3, body, block);
        WildPixels.Block(batch, at, look < 0 ? -2 : 1, -5, 1, 1, new ColorRgba(s_eye.R, s_eye.G, s_eye.B, (byte)(s_eye.A * shown)), block);
    }
}
