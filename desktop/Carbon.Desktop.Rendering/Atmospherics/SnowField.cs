// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>Falling snow: squares of one or two cells fixed to the world, sinking slowly and swaying. Allocation-free.</summary>
internal static class SnowField
{
    /// <summary>The most flakes of a full snowfall.</summary>
    public const int Flakes = 220;

    /// <summary>The most flakes on Low.</summary>
    public const int LowFlakes = 90;

    private const float Sway = 6f;
    private const float SlowestSink = 30f;
    private const float SinkSpread = 25f;
    private const float Margin = 8f;
    private const double HomeSpread = 4096d;

    private static readonly ColorRgba s_flake = new(0xEE, 0xF4, 0xFA, 220);

    /// <summary>Gets where flake <paramref name="i"/> is.</summary>
    public static Vector2 PositionOf(int i, float time, bool straight, in RectangleF window)
    {
        float sink = SlowestSink + (AmbientAnimator.Hash01(73u, i) * SinkSpread);
        float sway = straight ? 0f : Sway * MathF.Sin((time * (0.8f + AmbientAnimator.Hash01(74u, i))) + (AmbientAnimator.Hash01(75u, i) * MathF.Tau));
        return ViewWrap.Into(
            (AmbientAnimator.Hash01(71u, i) * HomeSpread) + sway,
            (AmbientAnimator.Hash01(72u, i) * HomeSpread) + ((double)time * sink),
            in window);
    }

    /// <summary>Draws the snow over a view.</summary>
    public static void Draw(GeometryBatch batch, in RectangleF view, float amount, float time, bool straight, int limit)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int count = (int)MathF.Round(limit * Math.Clamp(amount, 0f, 1f));
        float cell = WildPixels.Of(batch);
        RectangleF window = new(view.X - Margin, view.Y - Margin, view.Width + (Margin * 2f), view.Height + (Margin * 2f));
        for (int i = 0; i < count; i++)
        {
            Vector2 at = WildPixels.Snap(PositionOf(i, time, straight, in window), cell);
            float side = (i % 3) == 0 ? cell * 2f : cell;
            batch.FillRectangle(new RectangleF(at.X, at.Y, side, side), s_flake);
        }
    }
}
