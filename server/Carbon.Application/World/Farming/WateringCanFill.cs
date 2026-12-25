// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Farming;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming;

/// <summary>Filling the watering can at open water. Call under the world lock.</summary>
internal sealed class WateringCanFill
{
    private readonly FarmingRules _rules;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly WorldTables _tables;
    private readonly HandBag _bag;

    public WateringCanFill(FarmingRules rules, ChunkWorld2D chunkWorld, WorldTables tables, HandBag bag, float tileSize)
    {
        _rules = rules;
        _chunkWorld = chunkWorld;
        _tileSize = tileSize;
        _tables = tables;
        _bag = bag;
    }

    public OpStatus Fill(PlayerState state, in HeldTool held, int tileX, int tileY)
    {
        if (!string.Equals(held.Code, _rules.WateringCan, StringComparison.Ordinal) ||
            _chunkWorld.GetWaterTierAt(new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize)) == WaterDepthTier.Dry ||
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
