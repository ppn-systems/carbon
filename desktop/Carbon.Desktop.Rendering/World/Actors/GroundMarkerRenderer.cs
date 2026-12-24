// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws the markers that lie on the ground under an actor.</summary>
internal static class GroundMarkerRenderer
{
    internal static void DrawRareSlimeAura(GeometryBatch batch, Vector2 footPos, float radius, float animTime)
    {
        float pulse = 0.92f + (0.08f * MathF.Sin(animTime * 4.5f));
        ColorRgba ring = new(74, 222, 128, 175);
        ColorRgba droplet = new(163, 230, 53, 215);
        batch.DrawCircle(footPos + new Vector2(0f, 1f), radius * 1.28f * pulse, ring, segments: 12, thickness: 1.4f);
        for (int i = 0; i < 3; i++)
        {
            float angle = (animTime * 2.1f) + (i * (MathF.Tau / 3f));
            Vector2 p = footPos + new Vector2(MathF.Cos(angle) * radius * 1.15f, -3f + (MathF.Sin(angle) * radius * 0.45f));
            batch.FillCircle(p, 1.8f, droplet, segments: 6);
        }
    }

    internal static void DrawWarHasteFeet(GeometryBatch batch, Vector2 footPos, float radius, float animTime)
    {
        float pulse = 0.9f + (0.14f * MathF.Sin(animTime * 11f));
        ColorRgba outer = new(239, 68, 68, 210);
        ColorRgba inner = new(249, 115, 22, 150);
        batch.DrawCircle(footPos + new Vector2(0f, 1f), radius * 1.42f * pulse, outer, segments: 14, thickness: 1.8f);
        batch.FillCircle(footPos + new Vector2(0f, 1f), radius * 1.1f * pulse, inner, segments: 12);
    }

    internal static void DrawSlimedFeet(GeometryBatch batch, Vector2 footPos, float radius, float animTime)
    {
        float pulse = 0.88f + (0.12f * MathF.Sin(animTime * 6f));
        ColorRgba darkSlime = new(46, 125, 50, 175);
        ColorRgba brightSlime = new(134, 239, 108, 220);
        batch.FillCircle(footPos + new Vector2(0f, 1f), radius * 1.35f * pulse, darkSlime, segments: 12);
        batch.DrawCircle(footPos + new Vector2(0f, 1f), radius * 1.4f * pulse, brightSlime, segments: 12, thickness: 1.5f);
    }
}
