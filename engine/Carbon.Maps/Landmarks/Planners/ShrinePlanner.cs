// Copyright (c) 2026 PPN Systems. All rights reserved.


using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks.Planners;

/// <summary>A stone mountain sanctuary built from standard building-grid structures.</summary>
internal sealed class ShrinePlanner : ILandmarkPlanner
{
    public void Plan(LandmarkPlanContext c)
    {
        VillageBuildingTemplate shrine = VillageBuildingGenerator.Generate(VillageBuildingRole.Shrine, c.Seed, c.Structures);
        int originX = c.Poi.TileX - (shrine.Width / 2);
        int originY = c.Poi.TileY - (shrine.Height / 2);
        VillagePlot plot = new(shrine, VillageBuildingRole.Shrine, VillageStyle.Snow, originX, originY, Turns: 0, (byte)shrine.Width, (byte)shrine.Height);
        c.Add(plot);

        // Paved stone steps outside the forecourt.
        (int fx, int fy) = VillageBlueprint.FrontTile(plot);
        for (int dy = 0; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int px = fx + dx;
                int py = fy + dy;
                if (c.IsBuildableTile(px, py) && !plot.Contains(px, py))
                {
                    c.AddPaved(px, py);
                }
            }
        }
    }
}
