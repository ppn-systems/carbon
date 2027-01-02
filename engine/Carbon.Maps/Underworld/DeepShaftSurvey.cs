// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Finds the shaft of a mine from nothing but its entrance: it makes the mine's plan, reads the shaft the plan chose, and
/// lets the plan go.
/// </summary>
internal static class DeepShaftSurvey
{
    public static DeepShaftSite Of(ulong seed, in CaveEntranceSite site, float tileSize, MineCatalog mines)
    {
        if (!site.Exists)
        {
            return default;
        }

        // Where the shaft is rests on the floor alone, so nothing needs clearing here.
        CavernPocketPlan plan = CavernPocketPlan.Build(seed, in site, tileSize, mines, clearShaftWay: false);
        return plan.DeepShaft is (int x, int y) ? new DeepShaftSite(true, x, y) : default;
    }
}
