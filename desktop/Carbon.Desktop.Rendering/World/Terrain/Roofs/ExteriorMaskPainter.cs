// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>Darkens everything outside the house the player is in, or has just left.</summary>
internal sealed class ExteriorMaskPainter(float tileSize, HousesInView houses, PlayerPlace place)
{
    public void Draw(GeometryBatch batch, BuildingGrid grid, float interiorBlend, float minX, float minY, float maxX, float maxY)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);

        int building = place.ActiveOrFading;
        if (building < 0 || interiorBlend <= 0.005f)
        {
            return;
        }

        float t = Math.Clamp(interiorBlend, 0f, 1f);
        float smooth = t * t * (3f - (2f * t));
        byte alpha = (byte)MathF.Round(255f * smooth);
        if (alpha == 0)
        {
            return;
        }

        ColorRgba maskColor = new(3, 4, 8, alpha);
        (int bMinX, int bMinY, int bMaxX, int bMaxY) = houses.BoundsOf(building);
        float bx0 = bMinX * tileSize;
        float by0 = bMinY * tileSize;
        float bx1 = (bMaxX + 1) * tileSize;
        float by1 = (bMaxY + 1) * tileSize;

        float mMinX = MathF.Min(minX - 64f, bx0);
        float mMaxX = MathF.Max(maxX + 64f, bx1);
        float mMinY = MathF.Min(minY - 64f, by0);
        float mMaxY = MathF.Max(maxY + 64f, by1);

        if (by0 > mMinY)
        {
            batch.Fill(mMinX, mMinY, mMaxX - mMinX, by0 - mMinY, maskColor);
        }

        if (mMaxY > by1)
        {
            batch.Fill(mMinX, by1, mMaxX - mMinX, mMaxY - by1, maskColor);
        }

        if (bx0 > mMinX)
        {
            batch.Fill(mMinX, by0, bx0 - mMinX, by1 - by0, maskColor);
        }

        if (mMaxX > bx1)
        {
            batch.Fill(bx1, by0, mMaxX - bx1, by1 - by0, maskColor);
        }

        if (houses.IsSingleRect(building))
        {
            return;
        }

        for (int ty = bMinY; ty <= bMaxY; ty++)
        {
            for (int tx = bMinX; tx <= bMaxX; tx++)
            {
                if (!houses.IsTileInBuilding(grid, tx, ty, building))
                {
                    batch.Fill(tx * tileSize, ty * tileSize, tileSize, tileSize, maskColor);
                }
            }
        }
    }
}
