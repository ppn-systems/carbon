// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Activities.Bosses;

/// <summary>The world boss on a map (ADR-102 D9): a red diamond in a ring, told apart by shape as well as colour.</summary>
internal static class WorldBossMarker
{
    public static readonly ColorRgba Color = new(248, 82, 82, 255);

    private static readonly ColorRgba s_shadow = new(24, 6, 6, 230);
    private static readonly ColorRgba s_core = new(255, 236, 200, 255);

    /// <summary>Draws the marker centred on <paramref name="position"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 position, float size, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        batch.DrawCircle(position, size * (1.6f + (0.2f * MathF.Sin(time * 4f))), Color, 20, 1.6f);
        Diamond(batch, position, size + 1.6f, s_shadow);
        Diamond(batch, position, size, Color);
        Diamond(batch, position, size * 0.35f, s_core);
    }

    // Horizontal strips fill the diamond without a triangle primitive.
    private static void Diamond(GeometryBatch batch, Vector2 centre, float half, ColorRgba color)
    {
        for (float y = -half; y <= half; y += 1f)
        {
            float width = half - MathF.Abs(y);
            batch.DrawLine(centre + new Vector2(-width, y), centre + new Vector2(width, y), color, 1.4f);
        }
    }
}
