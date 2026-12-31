// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Status.Vitals;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Social.Duels;

/// <summary>
/// Draws one health bar of the duel: the vitals' three bands and pale remainder, filled from the outer end so the loss
/// shows at the middle, between the two fighters.
/// </summary>
internal static class DuelBarPainter
{
    private const float BandShare = 0.3f;
    private const float EdgeWidth = 2f;
    private const int Notches = 4;
    private const float StaleAlpha = 0.4f;

    private static readonly ColorRgba s_track = new(6, 8, 12, 220);
    private static readonly ColorRgba s_trail = new(232, 214, 196, 235);
    private static readonly ColorRgba s_notch = new(6, 8, 12, 120);

    public static void Draw(GeometryBatch batch, in RectangleF bar, in DuelSide side, bool fromLeft, float opacity)
    {
        float alpha = side.IsStale ? StaleAlpha * opacity : opacity;
        ColorRgba rim = MeterPainter.Rim.WithAlphaFactor(opacity);
        batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 2f), rim);
        batch.FillRectangle(in bar, s_track.WithAlphaFactor(opacity));

        float fill = MathF.Round(bar.Width * Math.Clamp(side.Share, 0f, 1f));
        float trail = MathF.Round(bar.Width * Math.Clamp(side.Trail, 0f, 1f));
        if (trail > fill)
        {
            batch.FillRectangle(Span(in bar, fromLeft, fill, trail), s_trail.WithAlphaFactor(alpha));
        }

        if (fill >= 1f)
        {
            MeterColors colors = MeterColors.Health;
            float band = MathF.Max(1f, MathF.Round(bar.Height * BandShare));
            RectangleF full = Span(in bar, fromLeft, 0f, fill);
            batch.FillRectangle(new RectangleF(full.X, full.Y, full.Width, band), colors.Light.WithAlphaFactor(alpha));
            batch.FillRectangle(new RectangleF(full.X, full.Y + band, full.Width, full.Height - (band * 2f)), colors.Mid.WithAlphaFactor(alpha));
            batch.FillRectangle(new RectangleF(full.X, full.Bottom - band, full.Width, band), colors.Dark.WithAlphaFactor(alpha));
            if (fill >= EdgeWidth && fill < bar.Width)
            {
                batch.FillRectangle(Span(in bar, fromLeft, fill - EdgeWidth, fill), colors.Edge.WithAlphaFactor(alpha));
            }
        }

        for (int i = 1; i < Notches; i++)
        {
            float at = MathF.Floor(bar.Width * i / Notches);
            batch.FillRectangle(Span(in bar, fromLeft, at, at + 1f), s_notch.WithAlphaFactor(opacity));
        }
    }

    // The part of the bar between two lengths measured from its outer end.
    private static RectangleF Span(in RectangleF bar, bool fromLeft, float from, float to) =>
        new(fromLeft ? bar.X + from : bar.Right - to, bar.Y, to - from, bar.Height);
}
