// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;
using Carbon.Items.Definitions;
using Carbon.Application.World.Hosting;
using System;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming;

/// <summary>Harvesting a ripe plot into the bag. Call under the world lock.</summary>
internal sealed class PlotReaping
{
    private readonly FieldClimate _climate;
    private readonly HarvestRoll _roll;
    private readonly WorldTables _tables;
    private readonly CodexDiscoveries _codex;
    private readonly PlayerDeeds _deeds;
    private readonly ConstructionService _construction;

    public PlotReaping(
        FieldClimate climate, HarvestRoll roll, WorldTables tables, CodexDiscoveries codex, PlayerDeeds deeds, ConstructionService construction)
    {
        _climate = climate;
        _roll = roll;
        _tables = tables;
        _codex = codex;
        _deeds = deeds;
        _construction = construction;
    }

    public OpStatus Harvest(PlayerState state, FarmPlot plot)
    {
        if (!_climate.Rules.TryGet(plot.Crop, out CropDocument crop))
        {
            return OpStatus.NotFound;
        }

        if (!plot.Ripen(_climate.Now()) ||
            !_tables.ItemRules.ItemCatalog.TryGetByCode(crop.Produce, out ItemCatalogEntry? produce) ||
            !_tables.ItemRules.ItemCatalog.TryGetByCode(crop.Seed, out ItemCatalogEntry? seed))
        {
            return OpStatus.Invalid;
        }

        (ItemSlot crops, ItemSlot seeds) = _roll.Roll(state.Session.PlayerNetworkId, produce.Id, seed.Id);

        // Both stacks or nothing: a full bag leaves the crop standing.
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, bagLimit);
        if (draft.Add(in crops, _tables.ItemRules.GetMaxStackSize(crops.ItemId)) != 0 ||
            draft.Add(in seeds, _tables.ItemRules.GetMaxStackSize(seeds.ItemId)) != 0)
        {
            return OpStatus.InventoryFull;
        }

        draft.CommitTo(state.Inventory);
        _codex.RecordItemDiscoveredLocked(state, crops.ItemId);
        // ADR-121 D2: a guest harvesting somebody else's plot is not the goal.
        if (_construction.IsOwnedBy(plot.TileX, plot.TileY, StructureOwners.OwnerIdOf(state.SourceCharacter.Id)))
        {
            _deeds.RecordQuestDeed(state, PlayerDeed.Harvest, 0U);
        }

        _ = plot.Harvest(_climate.Now());
        return OpStatus.Ok;
    }
}
