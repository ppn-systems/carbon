// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>
/// The falling rain: streaks in the world, each with its own place and speed, one art pixel wide and lying along their
/// own motion, which the wind tilts. Near streaks are brighter and faster than far ones. Allocation-free.
/// </summary>
internal sealed class RainField
{
    /// <summary>The most streaks of a full downpour.</summary>
    public const int Streaks = 180;

    /// <summary>The most streaks on Low.</summary>
    public const int LowStreaks = 90;

    private const float NearStreakFall = 620f;
    private const float FarStreakFall = 460f;
    private const float Lean = 8f * MathF.PI / 180f;
    private const float FullLean = 22f * MathF.PI / 180f;
    private const float CalmWind = 0.7f;
    private const float StormWind = 1.9f;
    private const float BandWidth = 200f;
    private const float Margin = 16f;
    private const double HomeSpread = 4096d;

    private static readonly ColorRgba s_near = new(0xC4, 0xDA, 0xF2, 175);
    private static readonly ColorRgba s_far = new(0xC4, 0xDA, 0xF2, 100);

    private readonly (double X, double Y)[] _homes = Scatter();
    private readonly int[] _turns = new int[Streaks];

    // The way a unit of speed has carried a streak since the start; integrated, so a change of wind bends its path.
    private double _driftX;
    private double _driftY;

    /// <summary>Gets the direction the rain falls in now.</summary>
    public Vector2 Axis { get; private set; } = Vector2.UnitY;

    /// <summary>Advances the fall by a frame.</summary>
    /// <param name="dt">Frame time in seconds.</param>
    /// <param name="wind">The wind strength (<see cref="WindField.Strength"/> of the frame).</param>
    /// <param name="straight">Fall straight down (<c>reduce_motion</c>).</param>
    public void Advance(float dt, float wind, bool straight)
    {
        float tilt = straight ? 0f : float.Lerp(Lean, FullLean, Math.Clamp((wind - CalmWind) / (StormWind - CalmWind), 0f, 1f));
        (float sin, float cos) = MathF.SinCos(tilt);
        this.Axis = new Vector2(sin, cos);
        _driftX += dt * sin;
        _driftY += dt * cos;
    }

    /// <summary>
    /// Gets the lower end of streak <paramref name="i"/>, its leading one. A streak that has left
    /// <paramref name="window"/> starts again inside it.
    /// </summary>
    public Vector2 HeadOf(int i, in RectangleF window)
    {
        float speed = IsNear(i) ? NearStreakFall : FarStreakFall;
        return ViewWrap.Hold(ref _homes[i], (speed * _driftX, speed * _driftY), ref _turns[i], i, in window);
    }

    /// <summary>Draws the rain over a view.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="amount">How hard it rains, 0..1.</param>
    /// <param name="wind">The wind of the frame, whose gusts thicken the rain.</param>
    /// <param name="bands">Thicken the rain where a gust passes (not on Low and not with reduced motion).</param>
    /// <param name="limit">The most streaks of a full downpour.</param>
    public void Draw(GeometryBatch batch, in RectangleF view, float amount, in WindField wind, bool bands, int limit)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int count = (int)MathF.Round(limit * Math.Clamp(amount, 0f, 1f));
        if (count <= 0)
        {
            return;
        }

        float cell = WildPixels.Of(batch);
        RectangleF window = new(view.X - Margin, view.Y - Margin, view.Width + (Margin * 2f), view.Height + (Margin * 2f));
        Span<Vector2> quad = stackalloc Vector2[4];
        for (int i = 0; i < count; i++)
        {
            Vector2 head = this.HeadOf(i, in window);
            float shown = 1f;
            if (bands)
            {
                float band = (MathF.Floor(head.X / BandWidth) + 0.5f) * BandWidth;
                float density = 0.65f + (0.8f * wind.Gust(new Vector2(band, head.Y)));
                shown = Math.Clamp((density - (AmbientAnimator.Hash01(63u, i) * 0.8f)) * 4f, 0f, 1f);
                if (shown <= 0f)
                {
                    continue;
                }
            }

            float length = 13f + (AmbientAnimator.Hash01(64u, i) * 7f);
            Vector2 foot = WildPixels.Snap(head, cell);
            Vector2 top = foot - (this.Axis * length);
            quad[0] = top;
            quad[1] = top + new Vector2(cell, 0f);
            quad[2] = foot + new Vector2(cell, 0f);
            quad[3] = foot;
            batch.FillConvexPolygon(quad, (IsNear(i) ? s_near : s_far).WithAlphaFactor(shown));
        }
    }

    private static bool IsNear(int i) => (i & 1) == 0;

    private static (double X, double Y)[] Scatter()
    {
        (double X, double Y)[] homes = new (double, double)[Streaks];
        for (int i = 0; i < homes.Length; i++)
        {
            homes[i] = (AmbientAnimator.Hash01(61u, i) * HomeSpread, AmbientAnimator.Hash01(62u, i) * HomeSpread);
        }

        return homes;
    }
}
