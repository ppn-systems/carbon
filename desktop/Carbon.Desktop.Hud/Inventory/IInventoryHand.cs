// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>What the inventory window draws of what the player is doing in it.</summary>
internal interface IInventoryHand
{
    /// <summary>Gets the creative catalogue's category, search and carried item.</summary>
    CreativeCatalogState Creative { get; }

    /// <summary>Gets the slot whose stack the pointer carries, or -1.</summary>
    int CarriedSlot { get; }
}
