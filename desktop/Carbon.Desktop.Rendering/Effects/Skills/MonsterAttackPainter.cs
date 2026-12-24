// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The strikes, casts and slams of monsters.</summary>
internal static class MonsterAttackPainter
{
    public static void DrawMonsterStrikeArc(
        GeometryBatch batch,
        Vector2 origin,
        float baseAngle,
        float progress,
        byte alpha)
    {
        ColorRgba clawColor = new(248, 113, 113, alpha);
        ColorRgba core = new(254, 226, 226, (byte)(alpha * 0.9f));
        float span = 1.4f;
        float start = baseAngle - (span * 0.5f);
        float headT = Math.Clamp(progress * 1.3f, 0.1f, 1f);
        Vector2 prev = Vector2.Zero;
        bool hasPrev = false;

        for (int i = 0; i <= 7; i++)
        {
            float t = i / 7f;
            if (t > headT)
            {
                break;
            }

            float ang = start + (span * t);
            Vector2 p = origin + (new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * 28f);
            if (hasPrev)
            {
                batch.DrawLine(prev, p, clawColor, 3.5f);
                batch.DrawLine(origin + ((p - origin) * 0.72f), p, core, 1.6f);
            }

            prev = p;
            hasPrev = true;
        }
    }

    public static void DrawMonsterSpellCastBurst(GeometryBatch batch, Vector2 origin, Vector2 dir, float progress, byte alpha)
    {
        Vector2 focal = origin + (dir * 14f);
        ColorRgba outer = new(168, 85, 247, alpha);
        ColorRgba inner = new(244, 63, 94, (byte)(alpha * 0.85f));
        batch.DrawCircle(origin, 10f + (progress * 14f), outer, 16, 1.8f);
        batch.DrawCircle(focal, 4f + (progress * 16f), inner, 14, 2.2f);
        batch.FillCircle(focal, 5f * (1f - (progress * 0.55f)), new ColorRgba(250, 204, 21, alpha), 10);
    }

    public static void DrawMonsterHeavySlam(GeometryBatch batch, Vector2 origin, Vector2 dir, float progress, byte alpha)
    {
        Vector2 impact = origin + (dir * 16f);
        float radius = 10f + (progress * 30f);
        batch.DrawCircle(impact, radius, new ColorRgba(249, 115, 22, alpha), 18, 3.0f);
        batch.DrawCircle(impact, radius * 0.6f, new ColorRgba(254, 240, 138, (byte)(alpha * 0.85f)), 14, 2.0f);
        for (int s = 0; s < 5; s++)
        {
            float ang = -1.1f + (s * 0.55f) + MathF.Atan2(dir.Y, dir.X);
            Vector2 p0 = impact + (new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (radius * 0.45f));
            Vector2 p1 = impact + (new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (radius * 1.15f));
            batch.DrawLine(p0, p1, new ColorRgba(251, 146, 60, alpha), 2.2f);
        }
    }
}
