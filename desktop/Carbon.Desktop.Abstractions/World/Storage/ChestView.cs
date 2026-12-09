// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.World.Storage;

/// <summary>
/// Client-side read-only snapshot of an open storage chest (ADR-072).
/// </summary>
/// <param name="TileX">World tile X of the chest.</param>
/// <param name="TileY">World tile Y of the chest.</param>
/// <param name="Capacity">Slot capacity of the chest (27 for single <c>WoodChest</c>, 54 for a double chest).</param>
/// <param name="Slots">Fixed-length item slot array indexed by chest slot.</param>
public sealed record ChestView(
    int TileX,
    int TileY,
    int Capacity,
    ItemSlot[] Slots)
{
    /// <summary>Gets a value indicating whether this view represents a 54-slot paired double chest.</summary>
    public bool IsDouble => this.Capacity > 27;
}
