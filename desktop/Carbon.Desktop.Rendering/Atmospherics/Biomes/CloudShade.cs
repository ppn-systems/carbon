// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>
/// The shade of clouds that are never seen: flat patches on the ground with stepped ends, built from rows of four cells,
/// drifting with the wind. Each patch is three overlapping lobes, so no two look alike. Allocation-free.
/// </summary>
internal static class CloudShade
{
    /// <summary>The most rectangles of one frame.</summary>
    public const int MaxRectangles = 400;

    private const int RowCells = 4;
    private const int Lobes = 3;
    private const float PatchWidth = 640f;
    private const float PatchHeight = 430f;
    private const float ClearShare = 0.55f;
    private const float RainShare = 0.85f;
    private const float ClearAlpha = 16f;
    private const float RainAlpha = 28f;

    private static readonly Vector2 s_drift = new(15f, 4.5f);
    private static readonly ColorRgba s_shade = new(0x0C, 0x16, 0x26);

    /// <summary>Gets the opacity of the shade: heavier in rain and gone at night.</summary>
    public static byte AlphaOf(float night, float rain)
    {
        float daylight = 1f - night;
        return daylight < 0.05f ? (byte)0 : (byte)MathF.Round(float.Lerp(ClearAlpha, RainAlpha, Math.Clamp(rain, 0f, 1f)) * daylight);
    }

    /// <summary>Draws the shade over a view.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="time">Animation time in seconds; a fixed time gives a still picture.</param>
    /// <param name="night">How dark it is, 0..1.</param>
    /// <param name="rain">Rain intensity, 0..1.</param>
    public static void Draw(GeometryBatch batch, in RectangleF view, float time, float night, float rain)
    {
        ArgumentNullException.ThrowIfNull(batch);
        byte alpha = AlphaOf(night, rain);
        if (alpha == 0)
        {
            return;
        }

        float cell = WildPixels.Of(batch);
        float row = cell * RowCells;
        Vector2 drift = s_drift * time;
        float share = float.Lerp(ClearShare, RainShare, Math.Clamp(rain, 0f, 1f));
        int firstX = (int)MathF.Floor((view.X - drift.X) / PatchWidth);
        int lastX = (int)MathF.Floor((view.X + view.Width - drift.X) / PatchWidth);
        int firstY = (int)MathF.Floor((view.Y - drift.Y) / PatchHeight);
        int lastY = (int)MathF.Floor((view.Y + view.Height - drift.Y) / PatchHeight);
        int budget = MaxRectangles;
        ColorRgba color = s_shade with { A = alpha };
        Span<Vector3> lobes = stackalloc Vector3[Lobes];
        Span<Vector2> radii = stackalloc Vector2[Lobes];
        Span<Vector2> spans = stackalloc Vector2[Lobes];
        for (int cy = firstY; cy <= lastY; cy++)
        {
            for (int cx = firstX; cx <= lastX; cx++)
            {
                uint seed = (uint)((cx * 73856093) ^ (cy * 19349663));
                if (AmbientAnimator.Hash01(seed, 0) >= share)
                {
                    continue;
                }

                // The patch keeps inside its own square of the world, so that two never lie on each other.
                Vector2 centre = WildPixels.Snap(
                    new Vector2(
                        (cx + 0.46f + (AmbientAnimator.Hash01(seed, 1) * 0.08f)) * PatchWidth,
                        (cy + 0.46f + (AmbientAnimator.Hash01(seed, 2) * 0.08f)) * PatchHeight) + drift,
                    cell);
                float top = float.MaxValue;
                float bottom = float.MinValue;
                for (int i = 0; i < Lobes; i++)
                {
                    radii[i] = new Vector2(
                        90f + (AmbientAnimator.Hash01(seed, 3 + i) * 70f) - (i * 18f),
                        48f + (AmbientAnimator.Hash01(seed, 6 + i) * 40f) - (i * 8f));
                    lobes[i] = new Vector3(
                        centre.X + ((i - 1) * 100f) + ((AmbientAnimator.Hash01(seed, 9 + i) - 0.5f) * 50f),
                        centre.Y + ((AmbientAnimator.Hash01(seed, 12 + i) - 0.5f) * 90f),
                        0f);
                    top = MathF.Min(top, lobes[i].Y - radii[i].Y);
                    bottom = MathF.Max(bottom, lobes[i].Y + radii[i].Y);
                }

                top = MathF.Max(MathF.Floor(top / row) * row, MathF.Floor(view.Y / row) * row);
                bottom = MathF.Min(bottom, view.Y + view.Height);
                for (float y = top; y < bottom && budget > 0; y += row)
                {
                    int count = 0;
                    for (int i = 0; i < Lobes; i++)
                    {
                        float dy = (y + (row * 0.5f) - lobes[i].Y) / radii[i].Y;
                        if (MathF.Abs(dy) < 1f)
                        {
                            float half = radii[i].X * MathF.Sqrt(1f - (dy * dy));
                            spans[count++] = new Vector2(
                                MathF.Round((lobes[i].X - half) / (cell * 2f)) * cell * 2f,
                                MathF.Round((lobes[i].X + half) / (cell * 2f)) * cell * 2f);
                        }
                    }

                    budget -= FillRow(batch, spans[..count], y, row, color, budget);
                }
            }
        }
    }

    // Joins the stretches of the lobes that touch, so that the shade is the same everywhere it lies.
    private static int FillRow(GeometryBatch batch, Span<Vector2> spans, float y, float row, ColorRgba color, int budget)
    {
        spans.Sort(static (a, b) => a.X.CompareTo(b.X));
        int drawn = 0;
        int i = 0;
        while (i < spans.Length && drawn < budget)
        {
            float from = spans[i].X;
            float to = spans[i].Y;
            for (i++; i < spans.Length && spans[i].X <= to; i++)
            {
                to = MathF.Max(to, spans[i].Y);
            }

            batch.FillRectangle(new RectangleF(from, y, to - from, row), color);
            drawn++;
        }

        return drawn;
    }
}
