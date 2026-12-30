// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Overlays;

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
            NameplateStyle.Fade(bar.Rim, bar.Alpha));
        batch.FillRectangle(inner, NameplateStyle.Fade(UiPalette.BarTrack, bar.Alpha));

        float fill = MathF.Floor(inner.Width * Math.Clamp(bar.Fill, 0f, 1f));
        float lost = MathF.Floor(inner.Width * Math.Clamp(bar.Lost, 0f, 1f));
        if (lost > fill)
        {
            batch.FillRectangle(inner with { X = inner.X + fill, Width = lost - fill }, NameplateStyle.Fade(UiPalette.TextWarm, bar.Alpha));
        }

        if (fill > 0f)
        {
            batch.FillRectangle(inner with { Width = fill }, NameplateStyle.Fade(bar.Color, bar.Alpha));
            batch.FillRectangle(inner with { Width = fill, Height = line }, NameplateStyle.Fade(UiPalette.BarHighlight, bar.Alpha));
            batch.FillRectangle(
                inner with { Y = inner.Y + inner.Height - line, Width = fill, Height = line },
                NameplateStyle.Fade(UiPalette.BarShade, bar.Alpha));
        }

        for (int quarter = 1; bar.Quarters && quarter <= 3; quarter++)
        {
            float x = MathF.Floor(inner.X + (inner.Width * quarter * 0.25f));
            batch.FillRectangle(inner with { X = x, Width = line }, NameplateStyle.Fade(UiPalette.BarRim, bar.Alpha));
        }
    }
}
