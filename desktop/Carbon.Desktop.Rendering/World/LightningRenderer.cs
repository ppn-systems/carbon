// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// A lightning strike (ADR-091): a ring on the ground that fills as the strike nears, then the bolt and a flash. Drawn
/// after the lighting so it reads at night. Allocation-free.
/// </summary>
internal static class LightningRenderer
{
    private static readonly ColorRgba s_ring = new(255, 226, 80, 255);
    private static readonly ColorRgba s_fill = new(255, 196, 40, 70);
    private static readonly ColorRgba s_outline = new(30, 24, 8, 220);
    private static readonly ColorRgba s_bolt = new(235, 244, 255, 255);
    private static readonly ColorRgba s_glow = new(130, 180, 255, 150);

    /// <summary>Draws one strike.</summary>
    public static void Draw(GeometryBatch batch, in LightningView strike, float tileSize)
    {
        Vector2 at = strike.Position;
        float radius = LightningWarning.RadiusTiles * tileSize;
        if (strike.SecondsToStrike > 0f)
        {
            float near = 1f - Math.Clamp(strike.SecondsToStrike / LightningWarning.WarningSeconds, 0f, 1f);
            batch.FillCircle(at, radius * near, s_fill, 40);
            batch.DrawCircle(at, radius, s_outline, 40, 5f);
            batch.DrawCircle(at, radius, s_ring, 40, 2.5f);
            return;
        }

        batch.FillCircle(at, radius, s_glow with { A = 110 }, 40);
        batch.DrawCircle(at, radius, s_bolt, 40, 3f);

        // A jagged bolt from the sky down to the spot.
        Vector2 from = at + new Vector2(18f, -260f);
        for (int i = 1; i <= 7; i++)
        {
            Vector2 to = Vector2.Lerp(at + new Vector2(18f, -260f), at, i / 7f);
            if (i < 7)
            {
                to.X += (i % 2 == 0 ? -13f : 13f) * (1f - (i / 9f));
            }

            batch.DrawLine(from, to, s_glow, 9f);
            batch.DrawLine(from, to, s_bolt, 3.5f);
            from = to;
        }

        batch.FillCircle(at, 9f, s_bolt, 14);
    }
}
