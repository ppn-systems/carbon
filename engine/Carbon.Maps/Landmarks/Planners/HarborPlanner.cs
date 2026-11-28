// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>A warehouse facing the sea, flanking houses and barrels on the quay.</summary>
internal sealed class HarborPlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        const float Px = LandmarkPlanContext.Px;
        PointOfInterest poi = c.Poi;
        float len = MathF.Sqrt((poi.FacingX * poi.FacingX) + (poi.FacingY * poi.FacingY));
        (float sx, float sy) = len > 0.1f ? (poi.FacingX / len, poi.FacingY / len) : (0f, 1f);
        float px = -sy;
        float py = sx;
        float cx = c.CenterX;
        float cy = c.CenterY;
        float warehouseW = 192f * Px;
        float ix = cx - (sx * c.Radius * 0.30f);
        float iy = cy - (sy * c.Radius * 0.30f);

        // Step further inland if needed so the warehouse never straddles tidal water.
        if (!c.IsBuildable(ix, iy, warehouseW))
        {
            bool placed = false;
            for (float frac = 0.45f; frac <= 0.85f; frac += 0.20f)
            {
                float candX = cx - (sx * c.Radius * frac);
                float candY = cy - (sy * c.Radius * frac);
                if (c.IsBuildable(candX, candY, warehouseW))
                {
                    ix = candX;
                    iy = candY;
                    placed = true;
                    break;
                }
            }

            if (!placed)
            {
                ix = cx;
                iy = cy;
            }
        }

        if (c.IsBuildable(ix, iy, warehouseW))
        {
            c.Add(new LandmarkPiece(LandmarkPieceKind.Warehouse, ix, iy, warehouseW, (byte)(c.Hash(1) % 6)));
        }

        byte houseStyle = c.Level == 0 && c.Poi.TileY != 0 ? LandmarkPiece.StyleTemperate : LandmarkPiece.StyleTemperate;
        for (int i = -1; i <= 1; i += 2)
        {
            float x = ix + (px * i * 220f * Px) + (sx * 20f * Px);
            float y = iy + (py * i * 220f * Px) + (sy * 20f * Px);
            if (c.IsBuildable(x, y, 144f * Px))
            {
                c.Add(new LandmarkPiece(LandmarkPieceKind.House, x, y, 144f * Px, (byte)((c.Hash(i + 5) % 6) | (uint)(houseStyle << 4))));
            }
        }

        c.Add(new LandmarkPiece(LandmarkPieceKind.Barrel, cx + (px * 46f * Px) + (sx * 30f * Px), cy + (py * 46f * Px) + (sy * 30f * Px), 1f, 0));
        c.Add(new LandmarkPiece(LandmarkPieceKind.Barrel, cx - (px * 52f * Px) + (sx * 36f * Px), cy - (py * 52f * Px) + (sy * 36f * Px), 1f, 1));
    }
}
