// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Containers;

/// <summary>One offered item line of a player trade (ADR-059).</summary>
/// <param name="BagSlot">Slot in its owner's bag.</param>
/// <param name="Item">The item, with the offered quantity.</param>
public readonly record struct PlayerTradeLine(ushort BagSlot, ItemSlot Item);
