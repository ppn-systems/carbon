// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>Judges whether a plot may stand where it is put: on its own, and with its path to the street.</summary>
internal static class VillagePlotJudge
{
    private const float SquareRadius = 4.2f;

    public static bool IsAreaBuildable(VillageSiteTerrain terrain, in VillagePlot plot)
    {
        for (int y = plot.OriginY; y < plot.OriginY + plot.Height; y++)
        {
            for (int x = plot.OriginX; x < plot.OriginX + plot.Width; x++)
            {
                if (!terrain.IsBuildable(x, y))
                {
                    return false;
                }
            }
        }

        return true;
    }

    // Cheap checks first (radius, square, other buildings, paths), terrain last: every terrain sample is expensive.
    public static bool IsValid(VillageDraft c, VillageSiteTerrain terrain, in VillageCandidate candidate, int clearance)
    {
        (VillagePlot plot, int fx, int fy, float streetX, float streetY, _, _) = candidate;
        int minX = plot.OriginX;
        int minY = plot.OriginY;
        int maxX = minX + plot.Width - 1;
        int maxY = minY + plot.Height - 1;
        float limit = c.Radius - 0.5f;
        if (!c.WithinRadius(minX + 0.5f, minY + 0.5f, limit) || !c.WithinRadius(maxX + 0.5f, minY + 0.5f, limit) ||
            !c.WithinRadius(minX + 0.5f, maxY + 0.5f, limit) || !c.WithinRadius(maxX + 0.5f, maxY + 0.5f, limit))
        {
            return false;
        }

        float qx = Math.Clamp(c.CenterX, minX, maxX + 1) - c.CenterX;
        float qy = Math.Clamp(c.CenterY, minY, maxY + 1) - c.CenterY;
        if ((qx * qx) + (qy * qy) < SquareRadius * SquareRadius || c.OverlapsPlot(minX, minY, maxX, maxY, clearance))
        {
            return false;
        }

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (terrain.IsPath(x, y))
                {
                    return false;
                }
            }
        }

        // The path from the door to the street crosses open ground only (no wall of this or another building).
        float sx = fx + 0.5f;
        float sy = fy + 0.5f;
        float ddx = streetX - sx;
        float ddy = streetY - sy;
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt((ddx * ddx) + (ddy * ddy)) * 4f));
        for (int k = 0; k <= steps; k++)
        {
            float t = k / (float)steps;
            int tx = (int)MathF.Floor(sx + (ddx * t));
            int ty = (int)MathF.Floor(sy + (ddy * t));
            char cell = plot.CellAtWorld(tx, ty);
            if (terrain.IsPlot(tx, ty) || cell is not (VillageBuildingTemplate.EmptyCell or VillageBuildingTemplate.PorchCell or VillageBuildingTemplate.YardCell))
            {
                return false;
            }
        }

        // Dry ground at the site's level under the building and a tile around it, and a 4-connected buildable path to the street.
        for (int y = minY - 1; y <= maxY + 1; y++)
        {
            for (int x = minX - 1; x <= maxX + 1; x++)
            {
                if (!terrain.IsBuildable(x, y))
                {
                    return false;
                }
            }
        }

        int prevTx = (int)MathF.Floor(sx);
        int prevTy = (int)MathF.Floor(sy);
        for (int k = 0; k <= steps; k++)
        {
            float t = k / (float)steps;
            int tx = (int)MathF.Floor(sx + (ddx * t));
            int ty = (int)MathF.Floor(sy + (ddy * t));
            if (!terrain.IsBuildable(tx, ty))
            {
                return false;
            }

            if (k > 0 && tx != prevTx && ty != prevTy)
            {
                bool side1 = terrain.IsBuildable(tx, prevTy) && !terrain.IsPlot(tx, prevTy);
                bool side2 = terrain.IsBuildable(prevTx, ty) && !terrain.IsPlot(prevTx, ty);
                if (!side1 && !side2)
                {
                    return false;
                }
            }

            prevTx = tx;
            prevTy = ty;
        }

        return true;
    }
}
