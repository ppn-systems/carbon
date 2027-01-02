// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Rendering.Common.Mines;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;

namespace Carbon.App.Rendering.World.Structures.Bakers;

/// <summary>The ruin of the underworld whose yard a tile lies in, from the generator alone.</summary>
internal readonly record struct RuinSpot(UnderworldYardSites Sites, PlaceSite Site, RuinPlan Plan, RuinStones Stones)
{
    /// <summary>Gets whether a tile of the underworld lies in a ruin's yard.</summary>
    public static bool TryFind(ChunkWorld2D world, int tileX, int tileY, out RuinSpot spot)
    {
        spot = default;
        if (world.Generator is not UnderworldWorldGenerator generator)
        {
            return false;
        }

        IReadOnlyList<PlaceSites> places = generator.Places;
        for (int i = 0; i < places.Count; i++)
        {
            if (places[i] is not UnderworldYardSites sites)
            {
                continue;
            }

            (int cellX, int cellY) = sites.Grid.CellOfTile(tileX, tileY);
            PlaceSite site = sites.GetCell(cellX, cellY);
            if (sites.Covers(in site, tileX, tileY))
            {
                RuinPlan plan = sites.PlanOf(in site);
                spot = new RuinSpot(sites, site, plan, RuinStones.Of(generator.RegionAt(plan.FocusX, plan.FocusY)));
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether the tile lies within the ruin's walls.</summary>
    public bool HasFloor(int tileX, int tileY)
    {
        PlaceSite site = this.Site;
        return this.Sites.HasFloor(in site, tileX, tileY);
    }
}
