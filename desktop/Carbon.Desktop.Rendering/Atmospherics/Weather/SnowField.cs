// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>Falling snow: squares of one or two cells in the world, sinking slowly and swaying. Allocation-free.</summary>
internal sealed class SnowField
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

    private static readonly ColorRgba s_flake = new(0xF4, 0xF9, 0xFF, 240);

    private readonly (double X, double Y)[] _homes = Scatter();
    private readonly int[] _turns = new int[Flakes];

    /// <summary>
    /// Gets where flake <paramref name="i"/> is. A flake that has left <paramref name="window"/> starts again inside it.
    /// </summary>
    public Vector2 PositionOf(int i, float time, bool straight, in RectangleF window)
    {
        float sink = SlowestSink + (AmbientAnimator.Hash01(73u, i) * SinkSpread);
        Vector2 at = ViewWrap.Hold(ref _homes[i], (0d, (double)time * sink), ref _turns[i], i, in window);
        float sway = straight ? 0f : Sway * MathF.Sin((time * (0.8f + AmbientAnimator.Hash01(74u, i))) + (AmbientAnimator.Hash01(75u, i) * MathF.Tau));
        return at with { X = at.X + sway };
    }

    /// <summary>Draws the snow over a view.</summary>
    public void Draw(GeometryBatch batch, in RectangleF view, float amount, float time, bool straight, int limit)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int count = (int)MathF.Round(limit * Math.Clamp(amount, 0f, 1f));
        float cell = WildPixels.Of(batch);
        RectangleF window = new(view.X - Margin, view.Y - Margin, view.Width + (Margin * 2f), view.Height + (Margin * 2f));
        for (int i = 0; i < count; i++)
        {
            Vector2 at = WildPixels.Snap(this.PositionOf(i, time, straight, in window), cell);
            float side = (i % 3) == 0 ? cell : cell * 2f;
            batch.FillRectangle(new RectangleF(at.X, at.Y, side, side), s_flake);
        }
    }

    private static (double X, double Y)[] Scatter()
    {
        (double X, double Y)[] homes = new (double, double)[Flakes];
        for (int i = 0; i < homes.Length; i++)
        {
            homes[i] = (AmbientAnimator.Hash01(71u, i) * HomeSpread, AmbientAnimator.Hash01(72u, i) * HomeSpread);
        }

        return homes;
    }
}
