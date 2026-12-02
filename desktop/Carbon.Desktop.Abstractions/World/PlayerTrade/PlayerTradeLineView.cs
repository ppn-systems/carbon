// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.World.PlayerTrade;

/// <summary>One offered line (ADR-059): the owner's bag slot and the exact item, with the offered units.</summary>
/// <param name="BagSlot">Slot in its owner's bag.</param>
/// <param name="Item">The item (forge level, durability and enchant lines included).</param>
public readonly record struct PlayerTradeLineView(ushort BagSlot, ItemSlot Item);
