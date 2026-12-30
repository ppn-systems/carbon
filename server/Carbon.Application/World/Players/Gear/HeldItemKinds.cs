// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Players.Gear;

/// <summary>What kind of item a hand holds, where only some kinds may act.</summary>
internal sealed class HeldItemKinds(IBodyNeeds needs, WorldTables tables)
{
    private readonly IBodyNeeds _needs = needs ?? throw new ArgumentNullException(nameof(needs));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    /// <summary>Gets whether the item is eaten, drunk or placed, which a duel forbids (ADR-084 D7).</summary>
    public bool IsBarredFromDuel(in ItemSlot held) =>
        _needs.TryGetFoodCode(held.ItemId, out _) ||
        (_tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? item) && item.Category is ItemCategory.Consumable or ItemCategory.Placeable);

    /// <summary>Gets whether a hand may use the item in a town (<see cref="ConsumableRules.IsUsableInTown"/>).</summary>
    public bool IsUsableInTown(in ItemSlot held) =>
        _tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? item) && ConsumableRules.IsUsableInTown(item);
}
