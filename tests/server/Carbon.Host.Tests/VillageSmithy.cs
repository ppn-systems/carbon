// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Host.Tests;

/// <summary>Where a village blacksmith stands in the generated world of the tests.</summary>
internal static class VillageSmithy
{
    /// <summary>The tile of the smith's NPC at the nearest river village of seed 1337, or the one before its door.</summary>
    public static (int X, int Y) NearestTile()
    {
        ProceduralWorldGenerator gen = new(1337UL);
        for (int ring = 0; ring < 6; ring++)
        {
            for (int sy = -ring; sy <= ring; sy++)
            {
                for (int sx = -ring; sx <= ring; sx++)
                {
                    if (gen.Landmarks.GetSite(sx, sy).Type != PointOfInterestKind.RiverVillage)
                    {
                        continue;
                    }

                    foreach (VillagePlot plot in gen.Landmarks.GetLayout(sx, sy).Plots)
                    {
                        if (plot.Role == VillageBuildingRole.Smithy)
                        {
                            return VillageBlueprint.TryGetNpcTile(plot, out int nx, out int ny)
                                ? (nx, ny)
                                : VillageBlueprint.FrontTile(plot);
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException("No river village with a Smithy near the origin.");
    }
}
