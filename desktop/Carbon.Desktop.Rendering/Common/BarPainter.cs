// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Common;

/// <summary>
/// The one bar over the world, for health, the wear of trees and rocks, and building: a rim and a track as the HUD's bars
/// have, what was just lost in brass until it runs out, and a fill lit on top and closed by a shade below.
/// </summary>
internal static class BarPainter
{
    public static void Draw(GeometryBatch batch, in BarSpec bar, OverlayScale scale)
    {
        RectangleF inner = bar.Inner;
        float line = scale.Line(1f);
        batch.FillRectangle(
            new RectangleF(inner.X - line, inner.Y - line, inner.Width + (line * 2f), inner.Height + (line * 2f)),
            bar.Rim.WithAlphaFactor(bar.Alpha));
        batch.FillRectangle(inner, UiPalette.BarTrack.WithAlphaFactor(bar.Alpha));

        float fill = MathF.Floor(inner.Width * Math.Clamp(bar.Fill, 0f, 1f));
        float lost = MathF.Floor(inner.Width * Math.Clamp(bar.Lost, 0f, 1f));
        if (lost > fill)
        {
            batch.FillRectangle(inner with { X = inner.X + fill, Width = lost - fill }, UiPalette.TextWarm.WithAlphaFactor(bar.Alpha));
        }

        if (fill > 0f)
        {
            batch.FillRectangle(inner with { Width = fill }, bar.Color.WithAlphaFactor(bar.Alpha));
            batch.FillRectangle(inner with { Width = fill, Height = line }, UiPalette.BarHighlight.WithAlphaFactor(bar.Alpha));
            batch.FillRectangle(
                inner with { Y = inner.Y + inner.Height - line, Width = fill, Height = line },
                UiPalette.BarShade.WithAlphaFactor(bar.Alpha));
        }

        for (int quarter = 1; bar.Quarters && quarter <= 3; quarter++)
        {
            float x = MathF.Floor(inner.X + (inner.Width * quarter * 0.25f));
            batch.FillRectangle(inner with { X = x, Width = line }, UiPalette.BarRim.WithAlphaFactor(bar.Alpha));
        }
    }
}
