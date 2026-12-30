// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Damage;

/// <summary>Builds a structure broken in a battle again and tells the world (ADR-096 D4). Call under the world lock.</summary>
internal sealed class RuinRestoration(RaidDamage raids, StructureCatalog catalog, PieceChanges changes)
{
    /// <summary>Rebuilds the ruin; who follows footprints hears of it only with <paramref name="followPlots"/>.</summary>
    public bool Restore(DefenceRuin ruin, bool followPlots)
    {
        if (!raids.TryRestoreRuin(ruin, catalog.Rules.Defence.RestoreDurabilityFraction))
        {
            return false;
        }

        BuildMutationOutcome restored = new(BuildOutcomeCode.Ok, ConstructionStage.Complete, ruin.Footprint, 1f);
        changes.Came(in restored, ruin.Type, bar: null, builder: null, followPlots);
        return true;
    }
}
