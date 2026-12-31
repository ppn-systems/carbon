// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Props;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Harvesting;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>Plants the held sapling on a tile (ADR-040 D1). Call under the world lock.</summary>
internal sealed class SaplingPlanting(
    TileReach reach,
    ArrivalGround arrivals,
    WorldTables tables,
    TreeGround ground,
    PropChangeNotice notice,
    BagReplicator replicator,
    ICharacterChanges changes)
{
    /// <returns>
    /// <see cref="OpStatus.Ok"/>; <see cref="OpStatus.Forbidden"/> on arrival ground; <see cref="OpStatus.OutOfRange"/>
    /// beyond build reach; <see cref="OpStatus.NotFound"/> when no sapling is held; <see cref="OpStatus.Invalid"/> on
    /// unsuitable ground; <see cref="OpStatus.Conflict"/> on an occupied tile.
    /// </returns>
    public OpStatus PlantSapling(PlayerState state, int tileX, int tileY)
    {
        if (arrivals.IsClosed(tileX, tileY, StructureKind.None, StructureRotation.North))
        {
            return OpStatus.Forbidden;
        }

        if (!reach.IsWithinRange(state.Entity, tileX, tileY))
        {
            return OpStatus.OutOfRange;
        }

        ItemSlot held = HandSlot.Read(state);
        if (held.IsEmpty || !tables.ItemRules.ItemCatalog.TryGetByCode(PropYield.SaplingCode, out ItemCatalogEntry? sapling) || held.ItemId != sapling.Id)
        {
            return OpStatus.NotFound;
        }

        PlantOutcome result = ground.TryPlant(tileX, tileY, out MapProp planted);
        if (result != PlantOutcome.Planted)
        {
            return result == PlantOutcome.Occupied ? OpStatus.Conflict : OpStatus.Invalid;
        }

        ushort slot = state.Session.SelectedHotbarSlot;
        _ = state.Inventory.TryConsumeOne(slot, out _);
        replicator.StageSlot(state, slot);
        changes.MarkDirty(state, inventoryChanged: true);
        changes.MarkExchanged(state);
        notice.Changed(tileX, tileY, planted.Destructibility.CurrentDurability, isDestroyed: false, TreeGrowthStage.Sapling);

        return OpStatus.Ok;
    }
}
