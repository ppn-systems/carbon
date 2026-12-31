// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>
/// Drifting haze on the ground, under everything that stands. One patch per cell of a world grid, each kept inside its
/// cell, so patches never stack and no point is more opaque than <see cref="MaxOpacity"/>. Allocation-free.
/// </summary>
internal static class BiomeHaze
{
    /// <summary>The most patches in one view.</summary>
    public const int MaxPuffs = 40;

    /// <summary>The largest opacity of a patch.</summary>
    public const float MaxOpacity = 0.18f;

    private const float MinCellWidth = 160f;
    private const float MinCellHeight = 96f;
    private const float RadiusShare = 0.42f;
    private const float DriftShare = 0.08f;

    /// <summary>Places the patches of a view.</summary>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="viewMin">View top-left.</param>
    /// <param name="viewMax">View bottom-right.</param>
    /// <param name="density">Haze density, 0..1.</param>
    /// <param name="puffs">Receives at most <see cref="MaxPuffs"/> patches.</param>
    /// <returns>How many were written.</returns>
    public static int Layout(float time, Vector2 viewMin, Vector2 viewMax, float density, Span<HazePuff> puffs)
    {
        if (density <= 0.01f)
        {
            return 0;
        }

        // A view spans at most 7 cells and a part across and 4 and a part down: 8 × 5 = MaxPuffs.
        Vector2 cell = new(MathF.Max(MinCellWidth, (viewMax.X - viewMin.X) / 7f), MathF.Max(MinCellHeight, (viewMax.Y - viewMin.Y) / 4f));
        int left = (int)MathF.Floor(viewMin.X / cell.X);
        int top = (int)MathF.Floor(viewMin.Y / cell.Y);
        int right = (int)MathF.Floor(viewMax.X / cell.X);
        int bottom = (int)MathF.Floor(viewMax.Y / cell.Y);
        float peak = MaxOpacity * Math.Clamp(density, 0f, 1f) * 255f;
        int count = 0;
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right && count < puffs.Length && count < MaxPuffs; x++)
            {
                uint seed = ((uint)x * 73856093u) ^ ((uint)y * 19349663u);
                float phase = AmbientAnimator.Hash01(seed, 1) * MathF.Tau;
                Vector2 drift = new(MathF.Sin((time * 0.21f) + phase), MathF.Cos((time * 0.17f) + phase));
                Vector2 center = (new Vector2(x + 0.5f, y + 0.5f) * cell) + (drift * cell * DriftShare);
                float share = 0.6f + (0.4f * AmbientAnimator.Hash01(seed, 2));
                puffs[count++] = new HazePuff(center, cell * RadiusShare, (byte)(peak * share));
            }
        }

        return count;
    }

    /// <summary>Draws the haze into the world geometry batch.</summary>
    public static void Draw(GeometryBatch batch, float time, Vector2 viewMin, Vector2 viewMax, Vector3 color, float density)
    {
        Span<HazePuff> puffs = stackalloc HazePuff[MaxPuffs];
        int count = Layout(time, viewMin, viewMax, density, puffs);
        byte r = (byte)(Math.Clamp(color.X, 0f, 1f) * 255f);
        byte g = (byte)(Math.Clamp(color.Y, 0f, 1f) * 255f);
        byte b = (byte)(Math.Clamp(color.Z, 0f, 1f) * 255f);
        for (int i = 0; i < count; i++)
        {
            ref readonly HazePuff puff = ref puffs[i];
            batch.FillRadialGradient(puff.Center, puff.Radius.X, new ColorRgba(r, g, b, puff.Alpha), new ColorRgba(r, g, b, 0), 14, puff.Radius.Y / puff.Radius.X);
        }
    }
}
