// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Durability bars over damaged trees and rocks.</summary>
internal static class PropBarRenderer
{
    public static void DrawGeometry(GeometryBatch batch, in OverlayFrame frame, ReadOnlySpan<DamagedPropOverlayMarker> damagedProps)
    {
        // 1. Prop durability bars (46x6px beveled with smooth fade-out)
        for (int i = 0; i < damagedProps.Length; i++)
        {
            ref readonly DamagedPropOverlayMarker pm = ref damagedProps[i];
            if (pm.Alpha <= 0.02f || frame.IsMaskedOut(pm.WorldPos))
            {
                continue;
            }

            Vector2 pmWorld = pm.WorldPos;
            Vector2 screenPt = frame.Camera.Camera.WorldToScreen(in pmWorld);
            if (screenPt.X < -40f || screenPt.X > frame.Width + 40f || screenPt.Y < -20f || screenPt.Y > frame.Height + 20f)
            {
                continue;
            }

            byte aBg = (byte)Math.Clamp(pm.Alpha * 235f, 0f, 235f);
            byte aFill = (byte)Math.Clamp(pm.Alpha * 255f, 0f, 255f);
            float frac = Math.Clamp(pm.Current / MathF.Max(1f, pm.Max), 0f, 1f);
            float barW = frame.Scale.Round(46f);
            float barH = frame.Scale.Line(6f);
            float line = frame.Scale.Line(1f);
            float bx = MathF.Floor(screenPt.X - (barW * 0.5f));
            float by = MathF.Floor(screenPt.Y);
            batch.FillRectangle(new RectangleF(bx - line, by - line, barW + (line * 2f), barH + (line * 2f)), new ColorRgba(8, 12, 20, aBg));
            ColorRgba fill = pm.IsMineral
                ? new ColorRgba(245, 158, 11, aFill)
                : new ColorRgba(74, 222, 128, aFill);
            if (frac > 0.01f)
            {
                batch.FillRectangle(new RectangleF(bx, by, barW * frac, barH), fill);
                batch.FillRectangle(new RectangleF(bx, by, barW * frac, frame.Scale.Line(1.5f)), new ColorRgba(255, 255, 255, (byte)(pm.Alpha * 70f)));
            }
        }
    }
}
