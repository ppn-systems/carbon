// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The rings of a self aura.</summary>
internal static class HealPainter
{
    public static void DrawVitalSurgeAura(GeometryBatch batch, Vector2 origin, float progress, byte alpha)
    {
        float r1 = 16f + (progress * 32f);
        float r2 = 10f + (progress * 20f);
        batch.DrawCircle(origin, r1, new ColorRgba(74, 222, 128, alpha), 18, 2.8f);
        batch.DrawCircle(origin + new Vector2(0f, -progress * 18f), r2, new ColorRgba(250, 204, 21, (byte)(alpha * 0.85f)), 16, 2.2f);
    }
}
