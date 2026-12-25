// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// Stamps the channels of a traced network: every cell-to-cell stretch that can reach the region, as a curve through the
/// points of the cells round it.
/// </summary>
internal sealed class RiverChannelStamper
{
    // Polyline pieces per cell-to-cell stretch of river.
    private const int CurveSteps = 6;

    // Only stretches starting within this many cells of the region can reach into it (a stretch spans at most two cells,
    // plus its widest reach); most of the routing grid lies outside the region.
    private const int StampCells = 2 + (int)((RiverShape.MaxHalfWidth + ((WaterField.MaxStampedDistance - WorldConstants.RiverChannel) * RiverShape.MaxBankScale)) / RiverNetwork.Cell) + 1;

    private readonly RiverStretchStamper _stretches;

    public RiverChannelStamper(ulong seed) => _stretches = new RiverStretchStamper(seed);

    public void Stamp(in WaterField field, in RoutingCells cells)
    {
        Span<float> curveX = stackalloc float[CurveSteps + 1];
        Span<float> curveY = stackalloc float[CurveSteps + 1];
        RoutingGrid grid = cells.Grid;
        int g = grid.Side;
        int cellCount = grid.CellCount;
        int regionCx = DeterministicMath.FloorDiv(field.OriginX, RiverNetwork.Cell) - grid.OriginX;
        int regionCy = DeterministicMath.FloorDiv(field.OriginY, RiverNetwork.Cell) - grid.OriginY;
        for (int a = 0; a < cellCount; a++)
        {
            int b = cells.Next[a];
            if (b < 0 || (cells.IsLake[a] && cells.IsLake[b]))
            {
                continue; // no channel inside a lake: the lake surface covers it
            }

            int acx = a % g;
            int acy = a / g;
            if (acx < regionCx - StampCells || acx > regionCx + (RiverNetwork.RegionSize / RiverNetwork.Cell) + StampCells ||
                acy < regionCy - StampCells || acy > regionCy + (RiverNetwork.RegionSize / RiverNetwork.Cell) + StampCells)
            {
                continue;
            }

            Trace(in cells, a, b, curveX, curveY);
            float ha = cells.Prev[a] < 0 ? RiverShape.HeadwaterHalfWidth : RiverShape.HalfWidth(cells.Flow[a], cells.Mouth[a]);
            float hb = RiverShape.HalfWidth(cells.Flow[b], cells.Mouth[b]);
            _stretches.Stamp(in field, new RiverCurve(curveX, curveY), ha, hb);
        }
    }

    // The Catmull-Rom curve from the point of a to the point of b, bent by the cells before and after them.
    private static void Trace(in RoutingCells cells, int a, int b, Span<float> curveX, Span<float> curveY)
    {
        int p0 = cells.Prev[a] >= 0 ? cells.Prev[a] : a;
        int p3 = cells.Next[b] >= 0 ? cells.Next[b] : b;
        (float x0, float y0) = cells.Grid.PointOf(p0);
        (float ax, float ay) = cells.Grid.PointOf(a);
        (float bx, float by) = cells.Grid.PointOf(b);
        (float x3, float y3) = cells.Grid.PointOf(p3);
        for (int i = 0; i <= CurveSteps; i++)
        {
            float t = i / (float)CurveSteps;
            curveX[i] = RiverShape.CatmullRom(x0, ax, bx, x3, t);
            curveY[i] = RiverShape.CatmullRom(y0, ay, by, y3, t);
        }
    }
}
