// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>Stamps the round pools where rivers end inland.</summary>
internal static class RoundPoolStamper
{
    public static void StampRiverEnds(in WaterField field, in RoutingCells cells, List<int> ends)
    {
        for (int i = 0; i < ends.Count; i++)
        {
            int end = ends[i];
            (float lx, float ly) = cells.Grid.PointOf(end);
            Stamp(in field, lx, ly, RiverShape.PoolRadius(cells.Flow[end]));
        }
    }

    private static void Stamp(in WaterField field, float lx, float ly, float radius)
    {
        float centreDepth = WaterDepth.MaxDepthForChannelWidth((2f * radius) - 1f);
        float reach = radius + WaterField.MaxStampedDistance;
        TileBox box = field.Clip(lx, lx, ly, ly, reach);
        for (int ty = box.MinY; ty <= box.MaxY; ty++)
        {
            float eyBase = field.OriginY + ty + 0.5f - ly;
            int row = ty * RiverNetwork.RegionSize;
            for (int tx = box.MinX; tx <= box.MaxX; tx++)
            {
                float ex = field.OriginX + tx + 0.5f - lx;
                float r = MathF.Sqrt((ex * ex) + (eyBase * eyBase));
                field.StoreDistance(row + tx, MathF.Max(r - radius, 0f));
                if (r < radius)
                {
                    float k = r / radius;
                    field.StoreDepth(row + tx, centreDepth * (1f - (k * k)));
                }
            }
        }
    }
}
