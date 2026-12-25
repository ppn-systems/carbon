// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Durability bars over damaged trees and rocks.</summary>
internal static class PropBarRenderer
{
    public static void DrawGeometry(
        GeometryBatch batch,
        CameraRig2D cameraRig,
        ReadOnlySpan<DamagedPropOverlayMarker> damagedProps,
        int viewportWidth,
        int viewportHeight,
        BuildingGrid? buildings,
        HousesInView? interiorHouses,
        int activeBuilding)
    {
        bool filterExterior = activeBuilding >= 0 && interiorHouses is not null && buildings is not null;

        // 1. Prop durability bars (46x6px beveled with smooth fade-out)
        for (int i = 0; i < damagedProps.Length; i++)
        {
            ref readonly DamagedPropOverlayMarker pm = ref damagedProps[i];
            if (pm.Alpha <= 0.02f || (filterExterior && !interiorHouses!.IsWorldPositionInBuilding(buildings!, pm.WorldPos, activeBuilding)))
            {
                continue;
            }

            Vector2 pmWorld = pm.WorldPos;
            Vector2 screenPt = cameraRig.Camera.WorldToScreen(in pmWorld);
            if (screenPt.X < -40f || screenPt.X > viewportWidth + 40f || screenPt.Y < -20f || screenPt.Y > viewportHeight + 20f)
            {
                continue;
            }

            byte aBg = (byte)Math.Clamp(pm.Alpha * 235f, 0f, 235f);
            byte aFill = (byte)Math.Clamp(pm.Alpha * 255f, 0f, 255f);
            float frac = Math.Clamp(pm.Current / MathF.Max(1f, pm.Max), 0f, 1f);
            const float barW = 46f;
            const float barH = 6f;
            float bx = MathF.Floor(screenPt.X - (barW * 0.5f));
            float by = MathF.Floor(screenPt.Y);
            batch.FillRectangle(new RectangleF(bx - 1f, by - 1f, barW + 2f, barH + 2f), new ColorRgba(8, 12, 20, aBg));
            ColorRgba fill = pm.IsMineral
                ? new ColorRgba(245, 158, 11, aFill)
                : new ColorRgba(74, 222, 128, aFill);
            if (frac > 0.01f)
            {
                batch.FillRectangle(new RectangleF(bx, by, barW * frac, barH), fill);
                batch.FillRectangle(new RectangleF(bx, by, barW * frac, 1.5f), new ColorRgba(255, 255, 255, (byte)(pm.Alpha * 70f)));
            }
        }
    }
}
