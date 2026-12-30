// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>
/// What the player sees of themselves while they look on (ADR-202): a small pale light with three motes circling it, over
/// the spot they are at. No one else sees it.
/// </summary>
internal static class SpectatorWisp
{
    private const float Lift = 18f;
    private const int Motes = 3;

    private static readonly ColorRgba s_halo = new(150, 190, 255, 70);
    private static readonly ColorRgba s_glow = new(196, 222, 255, 190);
    private static readonly ColorRgba s_core = new(244, 250, 255, 255);

    /// <summary>Draws the light above <paramref name="foot"/>; it holds still when <paramref name="still"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 foot, float time, bool still)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float phase = still ? 0f : time;
        Vector2 at = foot + new Vector2(0f, -Lift + (MathF.Sin(phase * 2.1f) * 2.5f));
        float breathe = 1f + (MathF.Sin(phase * 1.6f) * 0.08f);
        ColorRgba clear = s_halo.WithAlphaFactor(0f);

        // A pool of its light on the ground tells where it floats.
        batch.FillRadialGradient(foot, 13f * breathe, s_halo, clear, segments: 24, scaleY: 0.4f);
        batch.FillRadialGradient(at, 24f * breathe, s_halo, clear, segments: 32);
        batch.FillRadialGradient(at, 10f * breathe, s_glow, clear, segments: 24);
        batch.FillCircle(at, 3.5f * breathe, s_core, 16);
        for (int i = 0; i < Motes; i++)
        {
            float angle = (phase * 1.3f) + (i * MathF.Tau / Motes);
            Vector2 orbit = new(MathF.Cos(angle) * 13f, MathF.Sin(angle) * 6f);
            batch.FillCircle(at + orbit, 1.4f, s_glow, 8);
        }
    }
}
