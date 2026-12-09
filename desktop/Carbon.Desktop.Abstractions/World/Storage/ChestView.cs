// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.World.Storage;

/// <summary>
/// Client-side read-only snapshot of an open storage chest (ADR-072).
/// </summary>
/// <param name="TileX">World tile X of the chest.</param>
/// <param name="TileY">World tile Y of the chest.</param>
/// <param name="Capacity">Slot capacity of the chest (18 for <c>WoodChest</c>).</param>
/// <param name="Slots">Fixed-length item slot array indexed by chest slot.</param>
public sealed record ChestView(
    int TileX,
    int TileY,
    int Capacity,
    ItemSlot[] Slots);
