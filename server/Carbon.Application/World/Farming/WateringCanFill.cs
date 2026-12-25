// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using Carbon.Application.World.Fishing;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Farming;
using Carbon.Maps.Hydrology;

namespace Carbon.Application.World.Farming;

/// <summary>Filling the watering can at open water. Call under the world lock.</summary>
internal sealed class WateringCanFill
{
    private readonly FarmingRules _rules;
    private readonly FishingService _fishing;
    private readonly WorldTables _tables;
    private readonly HandBag _bag;

    public WateringCanFill(FarmingRules rules, FishingService fishing, WorldTables tables, HandBag bag)
    {
        _rules = rules;
        _fishing = fishing;
        _tables = tables;
        _bag = bag;
    }

    public OpStatus Fill(PlayerState state, in HeldTool held, int tileX, int tileY)
    {
        if (!string.Equals(held.Code, _rules.WateringCan, StringComparison.Ordinal) ||
            _fishing.TierAt(tileX, tileY) == WaterDepthTier.Dry ||
            !_tables.ItemRules.Items.TryGet(held.Stack.ItemId, out ItemArchetype? can))
        {
            return OpStatus.NotFound;
        }

        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        state.Inventory.SetSlot(held.SlotIndex, held.Stack with { Durability = can.MaxDurability });
        _bag.Stage(state, before);
        return OpStatus.Ok;
    }
}
