// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Farming.Plots;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Smelting;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;

namespace Carbon.Application.World.Defence;

/// <summary>
/// Builds again what a raid broke (ADR-096 D4), with what a furnace held. A structure that no longer fits is given up.
/// Call under the world lock.
/// </summary>
internal sealed class RaidRuins(DefenceGrounds grounds, RuinRestoration restoration, FurnaceRebuild furnaces, BuiltPlots? plots)
{
    /// <summary>Rebuilds the structure recorded on the tile and unlocks it; false when nothing came back.</summary>
    public bool Rebuild(int anchorX, int anchorY, bool followFootprint = true)
    {
        if (!grounds.TryGetRuin(anchorX, anchorY, out DefenceRuin? ruin) || ruin is null)
        {
            return false;
        }

        bool restored = restoration.Restore(ruin, followFootprint);
        grounds.Release(anchorX, anchorY, ruin, restored);
        if (restored)
        {
            FurnaceState furnace = ruin.Furnace;
            furnaces.RestoreLocked(anchorX, anchorY, in furnace);
        }
        else
        {
            plots?.DropBroken(anchorX, anchorY);
        }

        return restored;
    }
}
