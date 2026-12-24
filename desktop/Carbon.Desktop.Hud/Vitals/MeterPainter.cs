// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Vitals;

/// <summary>Draws one vitals meter: rim, track, ghost trail, fill and, for stamina, its cues.</summary>
internal static class MeterPainter
{
    internal static void Draw(
        GeometryBatch batch,
        in RectangleF rect,
        float ratio,
        float ghostRatio,
        ColorRgba fillColor)
    {
        batch.FillRectangle(new RectangleF(rect.X - 1f, rect.Y - 1f, rect.Width + 2f, rect.Height + 2f), UiPalette.BarRim);
        batch.FillRectangle(rect, UiPalette.BarTrack);
        if (ghostRatio > ratio + 0.004f)
        {
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, rect.Width * ghostRatio, rect.Height), UiPalette.BorderActive);
        }

        float fillW = rect.Width * ratio;
        if (fillW > 0.5f)
        {
            float shade = MathF.Max(1f, MathF.Floor(rect.Height * 0.3f));
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fillW, rect.Height), fillColor);
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fillW, shade), UiPalette.BarHighlight);
            batch.FillRectangle(new RectangleF(rect.X, rect.Bottom - shade, fillW, shade), UiPalette.BarShade);
        }

        batch.DrawRectangle(rect, UiPalette.BorderSubtle, 1f);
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
