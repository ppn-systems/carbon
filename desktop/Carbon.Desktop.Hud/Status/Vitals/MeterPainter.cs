// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Status.Vitals;

/// <summary>Draws one meter: rim, track, ghost trail, a fill in three hard bands, notches and the leading edge.</summary>
internal static class MeterPainter
{
    /// <summary>Points between two notches of a bar.</summary>
    internal const float NotchPoints = 25f;

    /// <summary>Above this maximum the notches stand every tenth of the bar, so they never crowd.</summary>
    internal const float NotchByShareAbove = 250f;

    private const float BandShare = 0.3f;
    private const float EdgeWidth = 2f;

    private static readonly ColorRgba s_rim = new(5, 7, 11);
    private static readonly ColorRgba s_track = new(6, 8, 12, 220);
    private static readonly ColorRgba s_notch = new(6, 8, 12, 120);

    /// <summary>Gets the dark rim of a meter.</summary>
    internal static ColorRgba Rim => s_rim;

    /// <summary>Gets the distance between notches as a share of the bar, 0 for none.</summary>
    internal static float NotchShare(float max) => max <= 0f ? 0f : max > NotchByShareAbove ? 0.1f : NotchPoints / max;

    /// <summary>Draws a meter. The 1 px rim lies around <paramref name="rect"/>.</summary>
    internal static void Draw(
        GeometryBatch batch,
        in RectangleF rect,
        float ratio,
        float ghostRatio,
        ColorRgba ghost,
        in MeterColors colors,
        float notchShare,
        ColorRgba rim)
    {
        batch.FillRectangle(new RectangleF(rect.X - 1f, rect.Y - 1f, rect.Width + 2f, 1f), rim);
        batch.FillRectangle(new RectangleF(rect.X - 1f, rect.Bottom, rect.Width + 2f, 1f), rim);
        batch.FillRectangle(new RectangleF(rect.X - 1f, rect.Y, 1f, rect.Height), rim);
        batch.FillRectangle(new RectangleF(rect.Right, rect.Y, 1f, rect.Height), rim);
        batch.FillRectangle(in rect, s_track);

        float fill = MathF.Round(rect.Width * Math.Clamp(ratio, 0f, 1f));
        float trail = MathF.Round(rect.Width * Math.Clamp(ghostRatio, 0f, 1f));
        if (trail > fill)
        {
            batch.FillRectangle(new RectangleF(rect.X + fill, rect.Y, trail - fill, rect.Height), ghost);
        }

        if (fill >= 1f)
        {
            float band = MathF.Max(1f, MathF.Round(rect.Height * BandShare));
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fill, band), colors.Light);
            batch.FillRectangle(new RectangleF(rect.X, rect.Y + band, fill, rect.Height - (band * 2f)), colors.Mid);
            batch.FillRectangle(new RectangleF(rect.X, rect.Bottom - band, fill, band), colors.Dark);
        }

        for (int i = 1; notchShare > 0f && i * notchShare < 0.999f; i++)
        {
            batch.FillRectangle(new RectangleF(rect.X + MathF.Floor(rect.Width * i * notchShare), rect.Y, 1f, rect.Height), s_notch);
        }

        if (fill >= EdgeWidth && fill < rect.Width)
        {
            batch.FillRectangle(new RectangleF(rect.X + fill - EdgeWidth, rect.Y, EdgeWidth, rect.Height), colors.Edge);
        }
    }

    /// <summary>
    /// ADR-033 cues on the stamina bar: a slow breathing pulse while exhausted, and a red flash that fades after a refused
    /// action.
    /// </summary>
    internal static void DrawStaminaCues(GeometryBatch batch, in RectangleF rect, bool exhausted, float flash)
    {
        if (exhausted)
        {
            double seconds = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            float breath = 0.5f + (0.5f * MathF.Sin((float)(seconds * Math.Tau / 1.6)));
            batch.FillRectangle(rect, new ColorRgba(0, 0, 0, (byte)(40f + (70f * breath))));
        }

        if (flash > 0f)
        {
            ColorRgba red = UiPalette.StaminaRefusedFlash;
            byte alpha = (byte)(200f * Math.Clamp(flash, 0f, 1f));
            batch.FillRectangle(rect, new ColorRgba(red.R, red.G, red.B, alpha));
            batch.DrawRectangle(rect, new ColorRgba(255, 230, 220, alpha), 2f);
        }
    }
}
