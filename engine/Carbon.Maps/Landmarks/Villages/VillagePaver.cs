// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>
/// Rasterizes the 7x7 square plaza, orthogonal streets, and door spurs of a village into 4-connected paved walkway tiles.
/// </summary>
internal static class VillagePaver
{
    private const int PlazaHalfSize = 3;

    // Paves the 7x7 square and every tile along an orthogonal street or door spur with a floor structure (ADR-027 revision 3):
    // dry level ground only, never inside a plot, except the step in front of each door, so the paving reaches the door.
    public static IReadOnlySet<(int X, int Y)> Pave(LandmarkPlanContext c, VillageSiteTerrain terrain, VillageDraft draft, List<LandmarkPath> paths)
    {
        List<(int X, int Y)> paved = [];
        HashSet<(int X, int Y)> set = [];

        void TryAdd(int x, int y, bool force)
        {
            if ((force || CanPave(terrain, draft, x, y)) && set.Add((x, y)))
            {
                paved.Add((x, y));
            }
        }

        foreach (VillagePlot plot in draft.Plots)
        {
            (int fx, int fy) = VillageBlueprint.FrontTile(plot);
            TryAdd(fx, fy, force: true);
        }

        for (int y = c.Poi.TileY - PlazaHalfSize; y <= c.Poi.TileY + PlazaHalfSize; y++)
        {
            for (int x = c.Poi.TileX - PlazaHalfSize; x <= c.Poi.TileX + PlazaHalfSize; x++)
            {
                TryAdd(x, y, force: false);
            }
        }

        foreach (LandmarkPath path in paths)
        {
            if (MathF.Abs(path.Y1 - path.Y0) < 1e-4f)
            {
                int minX = (int)MathF.Floor(MathF.Min(path.X0, path.X1));
                int maxX = (int)MathF.Floor(MathF.Max(path.X0, path.X1));
                (int minY, int maxY) = VillageStreetLayout.CrossTileBounds(path.Y0, path.Width);
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        TryAdd(x, y, force: false);
                    }
                }
            }
            else if (MathF.Abs(path.X1 - path.X0) < 1e-4f)
            {
                int minY = (int)MathF.Floor(MathF.Min(path.Y0, path.Y1));
                int maxY = (int)MathF.Floor(MathF.Max(path.Y0, path.Y1));
                (int minX, int maxX) = VillageStreetLayout.CrossTileBounds(path.X0, path.Width);
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        TryAdd(x, y, force: false);
                    }
                }
            }
        }

        for (int i = 0; i < paved.Count; i++)
        {
            (int x, int y) = paved[i];
            for (int dy = -1; dy <= 1; dy += 2)
            {
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    if (!IsWalkway(draft, set, x + dx, y + dy) || IsWalkway(draft, set, x + dx, y) || IsWalkway(draft, set, x, y + dy))
                    {
                        continue;
                    }

                    (int sx, int sy) = CanPave(terrain, draft, x + dx, y) ? (x + dx, y) : (x, y + dy);
                    TryAdd(sx, sy, force: false);
                }
            }
        }

        foreach ((int x, int y) in paved)
        {
            c.AddPaved(x, y);
        }

        return set;
    }

    private static bool CanPave(VillageSiteTerrain terrain, VillageDraft draft, int x, int y) =>
        terrain.IsBuildable(x, y) && !draft.OverlapsPlot(x, y, x, y, margin: 0);

    // Paving, or a building's porch, paved yard or frontage.
    private static bool IsWalkway(VillageDraft draft, HashSet<(int X, int Y)> paved, int x, int y)
    {
        if (paved.Contains((x, y)))
        {
            return true;
        }

        foreach (VillagePlot plot in draft.Plots)
        {
            if (plot.CellAtWorld(x, y) is VillageBuildingTemplate.PorchCell or VillageBuildingTemplate.YardCell)
            {
                return true;
            }
        }

        return false;
    }
}
