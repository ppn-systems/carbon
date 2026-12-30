// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Codex;
using Carbon.Application.World.Core;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Farming.Plots;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Farming.Harvesting;

/// <summary>Harvesting a ripe plot into the bag. Call under the world lock.</summary>
internal sealed class PlotReaping
{
    private readonly FieldClimate _climate;
    private readonly HarvestRoll _roll;
    private readonly WorldTables _tables;
    private readonly RewardDelivery _delivery;
    private readonly CodexDiscoveries _codex;
    private readonly PlayerDeeds _deeds;
    private readonly RecordBook _records;

    public PlotReaping(
        FieldClimate climate,
        HarvestRoll roll,
        WorldTables tables,
        RewardDelivery delivery,
        CodexDiscoveries codex,
        PlayerDeeds deeds,
        RecordBook records)
    {
        _climate = climate;
        _roll = roll;
        _tables = tables;
        _delivery = delivery;
        _codex = codex;
        _deeds = deeds;
        _records = records;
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
        // The hand that harvests tells the bag, with whatever else its work changed.
        if (!_delivery.TryPutAll(state, [crops, seeds]))
        {
            return OpStatus.InventoryFull;
        }

        _codex.RecordItemDiscoveredLocked(state, crops.ItemId);
        // ADR-121 D2: a guest harvesting somebody else's plot is not the goal.
        if (_records.IsOwnedBy(plot.TileX, plot.TileY, StructureOwners.OwnerIdOf(state.SourceCharacter.Id)))
        {
            _deeds.RecordQuestDeed(state, PlayerDeed.Harvest, 0U);
        }

        _ = plot.Harvest(_climate.Now());
        return OpStatus.Ok;
    }
}
