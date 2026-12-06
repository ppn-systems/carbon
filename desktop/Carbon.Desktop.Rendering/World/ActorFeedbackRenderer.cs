// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders actor ground contact shadows, sun shadows, and resting/sleeping visual feedback.
/// </summary>
internal static class ActorFeedbackRenderer
{
    /// <summary>Peak alpha of an actor's sun shadow at full noon opacity.</summary>
    private const float SunShadowDarkness = 72f;

    /// <summary>
    /// An actor's shadow: a soft contact shadow right under the feet (always, so actors stay grounded at night), plus a
    /// sun shadow as long as its body is tall (<paramref name="bodyHeight"/>, the rig's world height).
    /// </summary>
    public static void DrawActorShadow(GeometryBatch batch, in SunShadow.State sun, Vector2 footPos, float radius, float bodyHeight, float jumpHeight = 0f)
    {
        float heightRatio = Math.Clamp(jumpHeight / 26f, 0f, 1.25f);
        float smoothRatio = MathF.Sqrt(Math.Clamp(heightRatio, 0f, 1f));
        float scale = 1f - (0.38f * smoothRatio);
        byte contactAlpha = (byte)MathF.Round(108f * (1f - (0.50f * smoothRatio)));
        SunShadow.Draw(batch, in sun, footPos, radius * 0.82f * scale, bodyHeight, SunShadowDarkness * (1f - (0.30f * smoothRatio)));
        batch.FillRadialGradient(new Vector2(footPos.X, footPos.Y + 1f), radius * 1.32f * scale, new ColorRgba(0, 0, 0, contactAlpha), new ColorRgba(0, 0, 0, 0), 12, 0.55f);
    }

    public static ColorRgba ResolveRestRingColor(RestMode mode, float animTime)
    {
        float pulse = 0.5f + (0.5f * MathF.Sin(animTime * 2.6f));
        byte alpha = (byte)(125f + (pulse * 70f));
        return mode == RestMode.SleepingComfortable
            ? new ColorRgba(238, 212, 148, alpha)
            : new ColorRgba(148, 140, 232, alpha);
    }

    public static void DrawRestFeedback(GeometryBatch batch, Vector2 footPos, RestMode mode, float animTime)
    {
        bool sleeping = mode is RestMode.Sleeping or RestMode.SleepingComfortable;
        if (sleeping)
        {
            ColorRgba baseCol = mode == RestMode.SleepingComfortable
                ? new ColorRgba(253, 230, 138, 255)
                : new ColorRgba(199, 210, 254, 255);
            const int count = 3;
            for (int i = 0; i < count; i++)
            {
                float phase = ((animTime * 0.45f) + (i / (float)count)) % 1f;
                float fade = MathF.Sin(phase * MathF.PI);
                byte alpha = (byte)Math.Clamp((int)(fade * 225f), 0, 255);
                if (alpha == 0)
                {
                    continue;
                }

                float swayX = MathF.Sin((phase * MathF.Tau) + (i * 1.4f)) * 2.6f;
                Vector2 center = footPos + new Vector2(8f + (phase * 7f) + swayX, -14f - (phase * 18f));
                float size = 2.6f + (phase * 2.2f);
                DrawZGlyph(batch, center, size, new ColorRgba(baseCol.R, baseCol.G, baseCol.B, alpha), 1.35f);
            }

            return;
        }

        // Sitting rest: calm rising ambient recovery motes + subtle floating 'z'.
        ColorRgba moteCol = new(167, 139, 250, 255);
        for (int i = 0; i < 2; i++)
        {
            float phase = ((animTime * 0.55f) + (i * 0.5f)) % 1f;
            float fade = MathF.Sin(phase * MathF.PI);
            byte alpha = (byte)Math.Clamp((int)(fade * 210f), 0, 255);
            if (alpha == 0)
            {
                continue;
            }

            float side = i == 0 ? -7f : 7f;
            float sway = MathF.Sin((phase * MathF.Tau) + i) * 2.0f;
            Vector2 pos = footPos + new Vector2(side + sway, -12f - (phase * 16f));
            batch.FillCircle(pos, 1.4f + (phase * 0.9f), new ColorRgba(moteCol.R, moteCol.G, moteCol.B, alpha), 8);
        }

        float zPhase = animTime * 0.48f % 1f;
        byte zAlpha = (byte)Math.Clamp((int)(MathF.Sin(zPhase * MathF.PI) * 190f), 0, 255);
        if (zAlpha > 0)
        {
            Vector2 zCenter = footPos + new Vector2(7f + (MathF.Sin(zPhase * MathF.Tau) * 1.8f), -22f - (zPhase * 11f));
            DrawZGlyph(batch, zCenter, 2.2f + (zPhase * 1.1f), new ColorRgba(196, 181, 253, zAlpha), 1.2f);
        }
    }

    private static void DrawZGlyph(GeometryBatch batch, Vector2 center, float halfSize, ColorRgba color, float thickness)
    {
        Vector2 topLeft = new(center.X - halfSize, center.Y - halfSize);
        Vector2 topRight = new(center.X + halfSize, center.Y - halfSize);
        Vector2 botLeft = new(center.X - halfSize, center.Y + halfSize);
        Vector2 botRight = new(center.X + halfSize, center.Y + halfSize);
        batch.DrawLine(topLeft, topRight, color, thickness);
        batch.DrawLine(topRight, botLeft, color, thickness);
        batch.DrawLine(botLeft, botRight, color, thickness);
    }
}
