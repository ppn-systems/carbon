// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The whirlwind of the spin slash.</summary>
internal static class SpinSlashPainter
{
    public static void DrawWhirlwindNova(GeometryBatch batch, Vector2 origin, float progress, byte alpha)
    {
        float radius = 32f + (MathF.Sin(progress * MathF.PI * 0.65f) * 58f);
        float rot = progress * MathF.Tau * 1.5f;
        ColorRgba ringCol = new(250, 204, 21, alpha);
        ColorRgba slashCol = new(248, 250, 252, (byte)(alpha * 0.9f));
        ColorRgba innerGlow = new(249, 115, 22, (byte)(alpha * 0.45f));

        batch.DrawCircle(origin, radius, ringCol, 24, 3.2f);
        batch.DrawCircle(origin, radius * 0.72f, innerGlow, 20, 4.5f);

        for (int b = 0; b < 3; b++)
        {
            float baseAng = rot + (b * MathF.Tau / 3f);
            Vector2 p0 = origin + (new Vector2(MathF.Cos(baseAng), MathF.Sin(baseAng)) * (radius * 0.35f));
            Vector2 p1 = origin + (new Vector2(MathF.Cos(baseAng + 0.55f), MathF.Sin(baseAng + 0.55f)) * (radius * 1.04f));
            Vector2 p2 = origin + (new Vector2(MathF.Cos(baseAng + 0.12f), MathF.Sin(baseAng + 0.12f)) * (radius * 0.95f));
            batch.FillTriangle(p0, p1, p2, slashCol);
        }
    }
}
