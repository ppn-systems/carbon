// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Rasterizes the plaza promenade, streets, and door spurs of a village into 4-connected paved walkway tiles.
/// </summary>
internal static class VillagePaver
{
    private const float PlazaRadius = 5.5f;
    private const float MinPavingReach = 0.72f; // >= sqrt(2)/2: a diagonal line paves a 4-connected staircase
    private const float MainStreetPavingReach = 1.45f; // the main boulevard reads 3 tiles wide

    // Paves the square and every tile along a street or a door path with a floor structure (ADR-027 revision 3): dry level
    // ground only, never inside a plot or a garden, except the step in front of each door, so the paving reaches the door
    // (the materializer leaves a step that already holds a porch deck or yard paving as it is). Where paving meets paving or
    // a building's apron only at a corner, the tile beside the corner is paved too, so the network is walkable edge to edge.
    public static void Pave(LandmarkPlanContext c, VillageSiteTerrain terrain, VillageDraft draft, List<LandmarkPath> paths)
    {
        HashSet<(int X, int Y)> steps = [];
        foreach (VillagePlot plot in draft.Plots)
        {
            _ = steps.Add(VillageBlueprint.FrontTile(plot));
        }

        List<(int X, int Y)> paved = [];
        HashSet<(int X, int Y)> set = [];
        for (int y = terrain.MinY; y <= terrain.MaxY; y++)
        {
            for (int x = terrain.MinX; x <= terrain.MaxX; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                bool onPath = ((px - c.CenterX) * (px - c.CenterX)) + ((py - c.CenterY) * (py - c.CenterY)) <= PlazaRadius * PlazaRadius;
                for (int k = 0; k < paths.Count && !onPath; k++)
                {
                    float reach = paths[k].Width >= VillageStreetLayout.MainStreetWidth
                        ? MainStreetPavingReach
                        : MathF.Max(paths[k].Width * 0.5f, MinPavingReach);
                    onPath = paths[k].DistanceSquaredTo(px, py) <= reach * reach;
                }

                if (steps.Contains((x, y)) || (onPath && CanPave(terrain, draft, x, y)))
                {
                    paved.Add((x, y));
                    _ = set.Add((x, y));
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

                    (int X, int Y) side = CanPave(terrain, draft, x + dx, y) ? (x + dx, y) : (x, y + dy);
                    if (CanPave(terrain, draft, side.X, side.Y) && set.Add(side))
                    {
                        paved.Add(side);
                    }
                }
            }
        }

        foreach ((int x, int y) in paved)
        {
            c.AddPaved(x, y);
        }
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
