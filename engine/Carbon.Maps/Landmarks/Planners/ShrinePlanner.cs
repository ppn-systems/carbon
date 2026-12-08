// Copyright (c) 2026 PPN Systems. All rights reserved.


using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>A stone mountain sanctuary built from standard building-grid structures.</summary>
internal sealed class ShrinePlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        VillageBuildingTemplate shrine = VillageBuildingGenerator.Generate(VillageBuildingRole.Shrine, c.Seed, c.Structures, compact: false);
        int originX = c.Poi.TileX - (shrine.Width / 2);
        int originY = c.Poi.TileY - (shrine.Height / 2);
        if (!IsFootprintBuildable(c, originX, originY, shrine.Width, shrine.Height))
        {
            shrine = VillageBuildingGenerator.Generate(VillageBuildingRole.Shrine, c.Seed, c.Structures, compact: true);
            originX = c.Poi.TileX - (shrine.Width / 2);
            originY = c.Poi.TileY - (shrine.Height / 2);
            if (!IsFootprintBuildable(c, originX, originY, shrine.Width, shrine.Height))
            {
                return;
            }
        }

        VillagePlot plot = new(shrine, VillageBuildingRole.Shrine, VillageStyle.Snow, originX, originY, Turns: 0, (byte)shrine.Width, (byte)shrine.Height);
        c.Add(plot);

        // Crisp symmetrical stone forecourt apron and 3-wide front stairway outside the sanctuary.
        int centerX = VillageBlueprint.FrontTile(plot).X;
        int forecourtY = originY + shrine.Height;
        int landingHalfWidth = shrine.Width >= 9 ? 2 : 1;
        for (int dx = -landingHalfWidth; dx <= landingHalfWidth; dx++)
        {
            int px = centerX + dx;
            if (c.IsBuildableTile(px, forecourtY) && !plot.Contains(px, forecourtY))
            {
                c.AddPaved(px, forecourtY);
            }
        }

        for (int dy = 1; dy <= 2; dy++)
        {
            int py = forecourtY + dy;
            for (int dx = -1; dx <= 1; dx++)
            {
                int px = centerX + dx;
                if (c.IsBuildableTile(px, py) && !plot.Contains(px, py))
                {
                    c.AddPaved(px, py);
                }
            }
        }
    }

    private static bool IsFootprintBuildable(LandmarkPlanContext c, int originX, int originY, int width, int height)
    {
        for (int y = originY; y < originY + height; y++)
        {
            for (int x = originX; x < originX + width; x++)
            {
                if (!c.IsBuildableTile(x, y))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
