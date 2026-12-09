// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>
/// One attempt at a village's streets and buildings, committed to the plan context only if kept.
/// </summary>
internal sealed class VillageDraft(LandmarkPlanContext context, int salt)
{
    public const int MinHousesWanted = 5;

    public List<LandmarkPath> Paths { get; } = [];

    // Paths[..StreetCount] are the streets and lanes; the rest are door paths.
    public int StreetCount { get; set; }

    public List<VillagePlot> Plots { get; } = [];

    public PointOfInterest Poi => context.Poi;

    public float CenterX => context.CenterX;

    public float CenterY => context.CenterY;

    public float Radius => context.Radius;

    public ulong Seed => context.Seed ^ (ulong)salt;

    public StructureCatalog Structures => context.Structures;

    public int Houses
    {
        get
        {
            int count = 0;
            foreach (VillagePlot p in this.Plots)
            {
                if (p.Role == VillageBuildingRole.House)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public int CommercialCount
    {
        get
        {
            int count = 0;
            foreach (VillagePlot p in this.Plots)
            {
                if (p.Role is VillageBuildingRole.Smithy or VillageBuildingRole.Store or
                    VillageBuildingRole.OreExchange or VillageBuildingRole.FoodMarket or VillageBuildingRole.Stall)
                {
                    count++;
                }
            }

            return count;
        }
    }

    // All commercial buildings first, then enough homes, then total buildings.
    public int Rank => (this.CommercialCount * 10_000) + (this.Houses >= MinHousesWanted ? 1000 : 0) + this.Plots.Count;

    public uint Hash(int i) => context.Hash(i + salt);

    public float Hash01(int i) => context.Hash01(i + salt);

    public bool WithinRadius(float x, float y, float limit)
    {
        float ex = x - this.CenterX;
        float ey = y - this.CenterY;
        return (ex * ex) + (ey * ey) <= limit * limit;
    }

    public bool OverlapsPlot(int minX, int minY, int maxX, int maxY, int margin)
    {
        foreach (VillagePlot p in this.Plots)
        {
            if (minX - margin <= p.OriginX + p.Width - 1 && maxX + margin >= p.OriginX &&
                minY - margin <= p.OriginY + p.Height - 1 && maxY + margin >= p.OriginY)
            {
                return true;
            }
        }

        return false;
    }
}
