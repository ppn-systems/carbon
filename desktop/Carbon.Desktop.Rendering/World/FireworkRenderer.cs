// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>A firework: a rising trail, then a burst of falling sparks. Drawn after the lighting. Allocation-free.</summary>
internal static class FireworkRenderer
{
    private const float RiseSeconds = 0.7f;
    private const float BurstSeconds = 1.7f;
    private const float RiseHeight = 96f;
    private const int Sparks = 28;

    private static readonly (ColorRgba Outer, ColorRgba Inner)[] s_colors =
    [
        (new(248, 81, 73, 255), new(255, 214, 102, 255)),
        (new(255, 196, 61, 255), new(255, 244, 200, 255)),
        (new(147, 112, 255, 255), new(120, 220, 255, 255)),
        (new(255, 138, 30, 255), new(130, 255, 120, 255)),
        (new(80, 220, 130, 255), new(255, 96, 96, 255)),
    ];

    /// <summary>Draws one firework.</summary>
    public static void Draw(GeometryBatch batch, in FireworkView shot)
    {
        (ColorRgba outer, ColorRgba inner) = s_colors[Math.Clamp(shot.Kind - 1, 0, s_colors.Length - 1)];
        Vector2 top = shot.Position - new Vector2(0f, RiseHeight);
        if (shot.AgeSeconds < RiseSeconds)
        {
            float rise = shot.AgeSeconds / RiseSeconds;
            Vector2 head = Vector2.Lerp(shot.Position, top, rise * (2f - rise));
            batch.DrawLine(head + new Vector2(0f, 26f * (1f - rise)), head, outer with { A = 170 }, 3f);
            batch.FillCircle(head, 3.5f, inner, 10);
            return;
        }

        float t = Math.Clamp((shot.AgeSeconds - RiseSeconds) / BurstSeconds, 0f, 1f);
        float spread = 1f - ((1f - t) * (1f - t) * (1f - t));
        byte alpha = (byte)(255f * (1f - (t * t)));
        Vector2 drop = new(0f, 30f * t * t);
        for (int i = 0; i < Sparks; i++)
        {
            float angle = (i * MathF.Tau / Sparks) + (shot.Kind * 0.37f);
            float reach = i % 2 == 0 ? 62f : 40f;
            Vector2 direction = new(MathF.Cos(angle), MathF.Sin(angle));
            Vector2 at = top + (direction * reach * spread) + drop;
            ColorRgba color = (i % 2 == 0 ? outer : inner) with { A = alpha };
            batch.DrawLine(at - (direction * 12f * (1f - t)), at, color, 2f);
            batch.FillCircle(at, 2.6f * (1f - (0.5f * t)), color, 8);
        }
    }
}
