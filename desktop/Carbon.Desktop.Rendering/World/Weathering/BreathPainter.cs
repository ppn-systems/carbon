// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>A breath in the cold: a puff of 3 to 5 cells every 2.6 to 3.8 s, each mouth at its own moment.</summary>
internal static class BreathPainter
{
    public const int Most = 12;

    public const float Lasts = 0.9f;

    private const float Cell = PuddleSpot.Cell;
    private const float MostAlpha = 90f;

    private static readonly ColorRgba s_breath = new(0xF0, 0xF5, 0xFF, 255);

    /// <summary>Gets how old the puff of <paramref name="id"/> is at <paramref name="time"/>, if one is in the air.</summary>
    public static bool TryGetPuff(float time, ulong id, out float age)
    {
        int key = unchecked((int)(id ^ (id >> 32)));
        float period = float.Lerp(2.6f, 3.8f, WeatherHash.Share(key, 0, 41u));
        float turns = (time / period) + WeatherHash.Share(key, 0, 42u);
        age = (turns - MathF.Floor(turns)) * period;
        return age < Lasts;
    }

    /// <summary>Draws the puffs of the walkers that breathe, at most <see cref="Most"/> of them.</summary>
    public static void Draw(GeometryBatch batch, ReadOnlySpan<Walker> walkers, float time, in WindField wind, bool still)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int shown = 0;
        for (int i = 0; i < walkers.Length && shown < Most; i++)
        {
            ref readonly Walker walker = ref walkers[i];
            if (!walker.Breathes || !TryGetPuff(time, walker.Id, out float age))
            {
                continue;
            }

            shown++;
            float spent = age / Lasts;
            float side = walker.Facing.X < -0.3f ? -1f : 1f;
            Vector2 drift = still ? Vector2.Zero : new Vector2((side * 6f * spent) + wind.Carried(7f, age), -5f * spent);
            Vector2 at = WildPixels.Snap(walker.Mouth + new Vector2(side * 5f, 0f) + drift, Cell);
            ColorRgba color = s_breath with { A = (byte)(MostAlpha * (1f - (spent * spent))) };
            WildPixels.Block(batch, at, 0, 0, 2, 1, color, Cell);
            WildPixels.Block(batch, at, side > 0f ? 1 : -1, -1, 2, 1, color, Cell);
            if (spent > 0.35f)
            {
                WildPixels.Block(batch, at, side > 0f ? 3 : -2, 0, 1, 1, color, Cell);
            }

            if (spent > 0.6f)
            {
                WildPixels.Block(batch, at, side > 0f ? 2 : -1, -2, 1, 1, color, Cell);
            }
        }
    }
}
