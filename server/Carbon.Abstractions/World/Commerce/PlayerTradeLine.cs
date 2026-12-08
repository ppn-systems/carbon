// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>One offered item line (ADR-059).</summary>
/// <param name="BagSlot">Slot in its owner's bag.</param>
/// <param name="Item">The item, with the offered quantity.</param>
public readonly record struct PlayerTradeLine(ushort BagSlot, ItemSlot Item);
