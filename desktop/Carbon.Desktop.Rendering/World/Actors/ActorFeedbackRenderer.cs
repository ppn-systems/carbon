// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Renders actor ground contact shadows, sun shadows, and resting/sleeping visual feedback.
/// </summary>
internal static class ActorFeedbackRenderer
{
    /// <summary>Peak alpha of an actor's sun shadow at full noon opacity.</summary>
    private const float SunShadowDarkness = 72f;

    private const float ContactWidth = 1.15f;
    private const float ContactInnerAlpha = 110f;
    private const float ContactOuterAlpha = 55f;

    private static readonly ColorRgba s_contact = new(10, 14, 23);

    /// <summary>
    /// An actor's shadow: a flat contact ellipse in two hard steps under the feet (always, so actors stay grounded at
    /// night), plus a sun shadow as long as its body is tall (<paramref name="bodyHeight"/>, the rig's world height).
    /// Both shrink and pale as the actor jumps.
    /// </summary>
    public static void DrawActorShadow(GeometryBatch batch, in SunShadow.State sun, Vector2 footPos, float radius, float bodyHeight, float jumpHeight = 0f)
    {
        float smooth = MathF.Sqrt(Math.Clamp(jumpHeight / 26f, 0f, 1f));
        SunShadow.Draw(batch, in sun, footPos, radius * 0.82f * (1f - (0.38f * smooth)), bodyHeight, SunShadowDarkness * (1f - (0.30f * smooth)));
        DrawContactShadow(batch, footPos, radius, 1f - (0.38f * smooth), 1f - (0.50f * smooth));
    }

    /// <summary>The contact shadow alone, for anything that stands on the ground.</summary>
    public static void DrawContactShadow(GeometryBatch batch, Vector2 footPos, float radius, float scale = 1f, float strength = 1f)
    {
        float rx = radius * ContactWidth * scale;
        PixelGround.SteppedDisk(
            batch,
            footPos + new Vector2(0f, 1f),
            rx,
            rx * PixelGround.Flatten,
            s_contact.WithAlpha((byte)MathF.Round(ContactInnerAlpha * strength)),
            s_contact.WithAlpha((byte)MathF.Round(ContactOuterAlpha * strength)));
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

    public static void DrawEatFeedback(GeometryBatch batch, Vector2 footPos, Direction8 facing, float eatProgress, float animTime)
    {
        float faceOffsetX = facing switch
        {
            Direction8.West or Direction8.NorthWest or Direction8.SouthWest => -4.5f,
            Direction8.East or Direction8.NorthEast or Direction8.SouthEast => 4.5f,
            Direction8.South or Direction8.North or _ => 0f,
        };
        float faceOffsetY = facing == Direction8.North ? -25f : -23f;
        Vector2 mouthPos = footPos + new Vector2(faceOffsetX, faceOffsetY);

        const float biteCycleSeconds = 0.56f;
        const int crumbCount = 4;
        for (int i = 0; i < crumbCount; i++)
        {
            float t = ((animTime / biteCycleSeconds) + (i * 0.25f)) % 1f;
            float fade = MathF.Sin(t * MathF.PI);
            byte alpha = (byte)Math.Clamp((int)(fade * 230f), 0, 255);
            if (alpha == 0)
            {
                continue;
            }

            float dirSign = (i & 1) == 0 ? 1f : -1f;
            float spread = (1.8f + (i * 1.1f)) * dirSign;
            if (faceOffsetX != 0f)
            {
                spread = (MathF.Sign(faceOffsetX) * (2.5f + (i * 1.2f))) + (dirSign * 1.2f);
            }

            float dx = spread * t;
            float dy = (-2.6f * t) + (18f * t * t);
            Vector2 crumbPos = mouthPos + new Vector2(dx, dy);
            ColorRgba crumbCol = (i % 3) switch
            {
                0 => new ColorRgba(245, 198, 108, alpha),
                1 => new ColorRgba(226, 162, 82, alpha),
                _ => new ColorRgba(252, 232, 168, alpha),
            };
            float radius = 1.45f - (0.45f * t);
            batch.FillCircle(crumbPos, radius, crumbCol, 6);
        }

        if (eatProgress >= 0f)
        {
            float clamped = Math.Clamp(eatProgress, 0f, 1f);
            float pulse = 0.5f + (0.5f * MathF.Sin(animTime * MathF.Tau / biteCycleSeconds));
            byte ringAlpha = (byte)Math.Clamp((int)((85f + (65f * pulse)) * (0.4f + (0.6f * clamped))), 0, 255);
            ColorRgba ringCol = new(250, 204, 96, ringAlpha);
            const int arcSegments = 12;
            const float ringRadius = 15.5f;
            float startAngle = -MathF.PI * 0.5f;
            float sweep = MathF.Tau * clamped;
            int activeSegments = Math.Max(1, (int)MathF.Ceiling(arcSegments * clamped));
            Vector2 prev = footPos + new Vector2(MathF.Cos(startAngle) * ringRadius, MathF.Sin(startAngle) * ringRadius);
            for (int s = 1; s <= activeSegments; s++)
            {
                float angle = startAngle + (sweep * (s / (float)activeSegments));
                Vector2 next = footPos + new Vector2(MathF.Cos(angle) * ringRadius, MathF.Sin(angle) * ringRadius);
                batch.DrawLine(prev, next, ringCol, 1.5f);
                prev = next;
            }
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
