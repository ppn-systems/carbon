// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Materials;
using Carbon.Application.World.Grounds;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Damage;

/// <summary>
/// The one way damage goes through a raid's ground: a locked tile and a chest of a plot under attack are spared, what
/// breaks there drops nothing and is noted, so it can be built again (ADR-096 D4). Call under the world lock.
/// </summary>
internal sealed class RaidGroundStrikes(DefenceGrounds grounds, BuildingGrid buildings, RaidDamage raids)
{
    /// <summary>
    /// Damages the piece on the tile. Returns <see langword="false"/> when the ground spares it; what falls outside a
    /// battle gives its share to <paramref name="drops"/>.
    /// </summary>
    public bool TryStrike(int tileX, int tileY, float damage, IMaterialSink drops, out BuildMutationOutcome result)
    {
        result = default;
        if (grounds.IsLocked(tileX, tileY))
        {
            return false;
        }

        DefenceBattle? battle = grounds.PlotAt(tileX, tileY);
        DefenceRuin? ruin = null;
        if (battle is not null && buildings.TryGetStructure(tileX, tileY, out StructureTile tile))
        {
            // ADR-096 D4: chests never break in a battle.
            if (SiegeRules.NeverBreaks(tile.Type))
            {
                return false;
            }

            if (damage >= tile.CurrentDurability && SiegeRules.IsRebuilt(tile.Type))
            {
                _ = raids.TryCaptureRuin(tileX, tileY, out ruin);
            }
        }

        result = raids.ApplyDamage(tileX, tileY, damage, battle is null ? drops : NoDrops.Instance);
        if (battle is not null && ruin is not null && result.IsSuccess && result.Stage == ConstructionStage.Removed)
        {
            grounds.Record(battle, ruin.Footprint.AnchorX, ruin.Footprint.AnchorY, ruin);
        }

        return true;
    }
}
