// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Rage, rank and status painted around and over a rig. Painted geometry only: never a scene light.
/// </summary>
internal static class RigOverlayPainter
{
    /// <summary>Paints what lies behind the body: the rage, rank and night auras.</summary>
    internal static void DrawBehind(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        float time,
        byte alpha,
        RigOverlay overlays)
    {
        ref readonly BonePose body = ref bones[(int)VectorBoneId.Body];
        if ((overlays & RigOverlay.EnrageAura) != 0)
        {
            DrawEnrageAura(batch, rig, in body, origin, sx, sy, time, alpha);
        }

        if ((overlays & (RigOverlay.BossPhaseOne | RigOverlay.BossPhaseTwo)) != 0)
        {
            DrawBossPhaseAura(batch, rig, in body, origin, sx, sy, time, alpha, (overlays & RigOverlay.BossPhaseTwo) != 0);
        }

        if ((overlays & RigOverlay.NightGlow) != 0)
        {
            DrawNightAura(batch, rig, in body, origin, sx, sy, time, alpha);
        }
    }

    /// <summary>Paints what lies over the body: glowing eyes, the elite crown and the rage embers.</summary>
    internal static void DrawInFront(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        bool isSide,
        bool isNorth,
        float time,
        byte alpha,
        RigOverlay overlays)
    {
        if ((overlays & (RigOverlay.NightGlow | RigOverlay.HostileEyes)) != 0)
        {
            DrawNightEyes(batch, rig, in bones[(int)VectorBoneId.Head], origin, sx, sy, isSide, isNorth, time, alpha);
        }

        if ((overlays & RigOverlay.EliteCrown) != 0)
        {
            DrawEliteCrown(batch, rig, in bones[(int)VectorBoneId.Head], origin, sx, sy, time, alpha);
        }

        if ((overlays & RigOverlay.EnrageAura) != 0)
        {
            DrawEnrageEmbers(batch, rig, in bones[(int)VectorBoneId.Body], origin, sx, sy, time, alpha);
        }
    }

    // Enrage is painted behind the rig (scorch, aura, flame tongues) and in front of it (embers); never a scene light.
    private static void DrawEnrageAura(GeometryBatch batch, CompiledVectorRig rig, in BonePose body, Vector2 origin, float sx, float sy, float time, byte alpha)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Body);
        Vector2 center = RigSpace.Transform(pivot, pivot, in body, origin, sx, sy, 1f, 0f);
        float unit = MathF.Abs(sy);
        float pulse = 0.92f + (0.08f * MathF.Sin(time * 9f));
        float radius = rig.DesignHeight * 0.6f * unit * pulse;

        Span<Vector2> scorch = stackalloc Vector2[16];
        for (int i = 0; i < scorch.Length; i++)
        {
            float a = MathF.Tau * i / scorch.Length;
            scorch[i] = origin + new Vector2(MathF.Cos(a) * radius * 1.05f, MathF.Sin(a) * radius * 0.3f);
        }

        batch.FillConvexPolygon(scorch, Fade(new ColorRgba(127, 29, 29, 90), alpha));
        batch.FillCircle(center, radius, Fade(new ColorRgba(220, 38, 38, 30), alpha), 28);
        batch.FillCircle(center, radius * 0.72f, Fade(new ColorRgba(249, 115, 22, 22), alpha), 24);

        const int Tongues = 12;
        for (int i = 0; i < Tongues; i++)
        {
            float angle = (MathF.Tau * i / Tongues) + (time * 0.6f);
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));
            float flicker = 0.65f + (0.35f * MathF.Sin((time * 11f) + (i * 2.3f)));
            Vector2 baseCenter = center + (dir * radius * 0.92f);
            Vector2 side = new Vector2(-dir.Y, dir.X) * (radius * 0.13f);
            Vector2 tip = baseCenter + (dir * radius * 0.22f * flicker) + new Vector2(0f, -radius * 0.42f * flicker);
            batch.FillTriangle(baseCenter - side, baseCenter + side, tip, Fade(new ColorRgba(239, 68, 68, 150), alpha));
            batch.FillTriangle(baseCenter - (side * 0.45f), baseCenter + (side * 0.45f), Vector2.Lerp(baseCenter, tip, 0.7f), Fade(new ColorRgba(253, 186, 116, 170), alpha));
        }

        batch.DrawCircle(center, radius, Fade(new ColorRgba(248, 113, 113, 150), alpha), 28, MathF.Max(1f, unit * 0.45f));
    }

    private static void DrawEnrageEmbers(GeometryBatch batch, CompiledVectorRig rig, in BonePose body, Vector2 origin, float sx, float sy, float time, byte alpha)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Body);
        Vector2 center = RigSpace.Transform(pivot, pivot, in body, origin, sx, sy, 1f, 0f);
        float unit = MathF.Abs(sy);
        float span = rig.DesignHeight * unit;
        const int Embers = 16;
        for (int i = 0; i < Embers; i++)
        {
            float phase = ((time * 0.7f) + (i * 0.6180339f)) % 1f;
            float x = center.X + (MathF.Sin((i * 12.9898f) + (time * 2f)) * span * 0.42f);
            float y = origin.Y - (phase * span * 1.1f);
            byte a = (byte)(220 * (1f - phase));
            batch.FillCircle(new Vector2(x, y), MathF.Max(1.2f, unit * (1.3f - (phase * 0.7f))), Fade(new ColorRgba(253, 186, 116, a), alpha), 6);
            batch.FillCircle(new Vector2(x, y), MathF.Max(0.6f, unit * (0.6f - (phase * 0.3f))), Fade(new ColorRgba(254, 249, 195, a), alpha), 6);
        }
    }

    // Boss phase tint: a cold violet aura above 70% health, amber below it (the crimson enrage aura takes over at 45%).
    private static void DrawBossPhaseAura(GeometryBatch batch, CompiledVectorRig rig, in BonePose body, Vector2 origin, float sx, float sy, float time, byte alpha, bool second)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Body);
        Vector2 center = RigSpace.Transform(pivot, pivot, in body, origin, sx, sy, 1f, 0f);
        float unit = MathF.Abs(sy);
        float pulse = 0.9f + (0.1f * MathF.Sin(time * (second ? 5f : 2.2f)));
        float radius = rig.DesignHeight * 0.55f * unit * pulse;
        (byte r, byte g, byte b) = second ? ((byte)245, (byte)158, (byte)11) : ((byte)150, (byte)90, (byte)230);
        batch.FillCircle(center, radius, Fade(new ColorRgba(r, g, b, 26), alpha), 28);
        batch.FillCircle(center, radius * 0.7f, Fade(new ColorRgba(r, g, b, 22), alpha), 24);
        batch.DrawCircle(center, radius, Fade(new ColorRgba(r, g, b, 120), alpha), 28, MathF.Max(1f, unit * 0.4f));
    }

    // Night / elite overlays are painted geometry on the rig only: they never register scene lights.
    private static void DrawNightAura(GeometryBatch batch, CompiledVectorRig rig, in BonePose body, Vector2 origin, float sx, float sy, float time, byte alpha)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Body);
        Vector2 center = RigSpace.Transform(pivot, pivot, in body, origin, sx, sy, 1f, 0f);
        float unit = MathF.Abs(sy);
        float pulse = 0.85f + (0.15f * MathF.Sin(time * 2.4f));
        ColorRgba glow = rig.Markers.EyeGlow;
        batch.FillCircle(center, rig.DesignHeight * 0.36f * unit * pulse, Fade(new ColorRgba(glow.R, glow.G, glow.B, 22), alpha), 20);
        batch.DrawCircle(center, rig.DesignHeight * 0.40f * unit * pulse, Fade(new ColorRgba(glow.R, glow.G, glow.B, 55), alpha), 20, MathF.Max(1f, unit * 0.35f));
    }

    private static void DrawNightEyes(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 origin, float sx, float sy, bool isSide, bool isNorth, float time, byte alpha)
    {
        ReadOnlySpan<Vector2> eyes = rig.Markers.EyesFor(isSide, isNorth);
        if (eyes.IsEmpty)
        {
            return;
        }

        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Head);
        float cos = MathF.Cos(head.RotRad);
        float sin = MathF.Sin(head.RotRad);
        float unit = MathF.Abs(sy);
        ColorRgba glow = rig.Markers.EyeGlow;
        for (int i = 0; i < eyes.Length; i++)
        {
            Vector2 p = RigSpace.Transform(eyes[i], pivot, in head, origin, sx, sy, cos, sin);
            float flicker = 0.8f + (0.2f * MathF.Sin((time * 7f) + (i * 1.7f)));
            batch.FillCircle(p, MathF.Max(2f, 2.1f * unit) * flicker, Fade(new ColorRgba(glow.R, glow.G, glow.B, (byte)(85 * flicker)), alpha), 12);
            batch.FillCircle(p, MathF.Max(1.1f, 0.85f * unit), Fade(new ColorRgba(glow.R, glow.G, glow.B, 245), alpha), 10);
            batch.FillCircle(p, MathF.Max(0.6f, 0.38f * unit), Fade(new ColorRgba(255, 250, 235, 255), alpha), 8);
        }
    }

    private static void DrawEliteCrown(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 origin, float sx, float sy, float time, byte alpha)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Head);
        float cos = MathF.Cos(head.RotRad);
        float sin = MathF.Sin(head.RotRad);
        float bob = MathF.Sin(time * 3f) * 0.35f;
        Vector2 a = rig.Markers.Crown + new Vector2(0f, -1.6f + bob);
        ColorRgba gold = Fade(new ColorRgba(250, 204, 21, 255), alpha);
        ColorRgba goldDark = Fade(new ColorRgba(161, 98, 7, 255), alpha);
        ColorRgba outline = Fade(new ColorRgba(66, 32, 6, 255), alpha);

        BonePose headPose = head;
        Vector2 P(float dx, float dy) => RigSpace.Transform(a + new Vector2(dx, dy), pivot, in headPose, origin, sx, sy, cos, sin);

        Span<Vector2> band = [P(-3.2f, 0f), P(3.2f, 0f), P(3.2f, -1.4f), P(-3.2f, -1.4f)];
        batch.FillConvexPolygon(band, goldDark);
        batch.FillTriangle(P(-3.2f, -1.4f), P(-2.1f, -4.4f), P(-1.0f, -1.4f), gold);
        batch.FillTriangle(P(-1.1f, -1.4f), P(0f, -5.4f), P(1.1f, -1.4f), gold);
        batch.FillTriangle(P(1.0f, -1.4f), P(2.1f, -4.4f), P(3.2f, -1.4f), gold);
        float t = MathF.Max(1f, MathF.Abs(sy) * 0.3f);
        batch.DrawLine(P(-3.2f, 0f), P(3.2f, 0f), outline, t);
        batch.DrawLine(P(-3.2f, 0f), P(-2.1f, -4.4f), outline, t);
        batch.DrawLine(P(3.2f, 0f), P(2.1f, -4.4f), outline, t);
        batch.DrawLine(P(-1.1f, -1.4f), P(0f, -5.4f), outline, t);
        batch.DrawLine(P(1.1f, -1.4f), P(0f, -5.4f), outline, t);
        batch.FillCircle(P(0f, -0.7f), MathF.Max(1f, 0.55f * MathF.Abs(sy)), Fade(new ColorRgba(239, 68, 68, 255), alpha), 8);
    }

    /// <summary>Scales a colour's alpha by <paramref name="alpha"/>; returns the colour untouched at 255.</summary>
    private static ColorRgba Fade(ColorRgba color, byte alpha) =>
        alpha == 255 ? color : new ColorRgba(color.R, color.G, color.B, (byte)(color.A * alpha / 255));
}
