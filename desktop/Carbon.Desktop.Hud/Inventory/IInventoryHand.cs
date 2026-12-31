// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Inventory.Catalog;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>What the inventory window draws of what the player is doing in it.</summary>
/// <remarks>
/// No move was right: the tab that holds the hand runs the gestures of the windows, above the inventory that draws it.
/// </remarks>
internal interface IInventoryHand
{
    /// <summary>Gets the creative catalogue's category, search and carried item.</summary>
    CreativeCatalogState Creative { get; }

    /// <summary>Gets the slot whose stack the pointer carries, or -1.</summary>
    int CarriedSlot { get; }
}
