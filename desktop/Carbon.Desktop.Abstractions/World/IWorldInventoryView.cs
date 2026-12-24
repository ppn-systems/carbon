// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Read-only inventory, hotbar selection, and synced item/food catalog query port (ISP).
/// </summary>
public interface IWorldInventoryView
{
    /// <summary>Gets the session's server-synced item and recipe tables (names, stats, stack sizes, recipes).</summary>
    SyncedItemCatalog Items { get; }

    /// <summary>Gets the session's server-synced food catalog (<c>food.json</c>).</summary>
    SyncedFoodCatalog Foods { get; }

    /// <summary>Gets the active zero-based hotbar slot index (<c>0..8</c>).</summary>
    byte SelectedHotbarSlot { get; }

    /// <summary>Gets the local player's active inventory container.</summary>
    InventoryContainer Inventory { get; }

    /// <summary>Gets whether the local player is in Creative Mode with free instant building (ADR-078).</summary>
    bool IsCreativeBuildMode => false;

    /// <summary>
    /// Gets how many plain units of the item the chests in reach hold, as last told by the server (ADR-123); <c>0</c>
    /// while no crafting or build window is open.
    /// </summary>
    int CountInStorage(uint itemId) => 0;

    /// <summary>Gets a number that changes whenever <see cref="CountInStorage"/> may answer differently.</summary>
    int StorageRevision => 0;

    /// <summary>Gets whether the whole bag has arrived from the server since the last sync began.</summary>
    bool IsInventoryLoaded => true;

    /// <summary>Copies the player's inventory slots into <paramref name="destination"/> under session synchronization.</summary>
    void CopyInventorySlots(Span<ItemSlot> destination);

    /// <summary>Gets a single inventory slot by index without copying the entire container.</summary>
    ItemSlot GetInventorySlot(int slotIndex)
    {
        if ((uint)slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return ItemSlot.Empty;
        }

        Span<ItemSlot> temp = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        this.CopyInventorySlots(temp);
        return temp[slotIndex];
    }
}
