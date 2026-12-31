// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Durability bars over damaged trees and rocks.</summary>
internal static class PropBarRenderer
{
    public static void DrawGeometry(GeometryBatch batch, in OverlayFrame frame, ReadOnlySpan<DamagedPropOverlayMarker> damagedProps)
    {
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

            float width = frame.Scale.Round(46f);
            RectangleF inner = new(MathF.Floor(screenPt.X - (width * 0.5f)), MathF.Floor(screenPt.Y), width, frame.Scale.Line(5f));
            BarSpec bar = new(inner, pm.Current / MathF.Max(1f, pm.Max), pm.IsMineral ? UiPalette.HungerFill : UiPalette.StaminaFill)
            {
                Alpha = Math.Clamp(pm.Alpha, 0f, 1f),
            };
            BarPainter.Draw(batch, in bar, frame.Scale);
        }
    }
}
