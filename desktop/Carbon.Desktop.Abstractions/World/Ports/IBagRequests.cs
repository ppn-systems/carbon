// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>The requests of the bag and the hotbar. Each only asks: the server decides.</summary>
public interface IBagRequests
{
    /// <summary>Selects a hotbar slot (<c>0..8</c>) and updates active tool/weapon harvest tier.</summary>
    void SelectHotbarSlot(byte slotIndex);

    /// <summary>Requests moving, swapping, merging, or equipping between inventory slots (<c>0..41</c>).</summary>
    bool TryMoveInventorySlot(ushort fromSlot, ushort toSlot);

    /// <summary>Right-click quick-equips armor or shuttles an item between backpack and hotbar.</summary>
    bool TryQuickMoveInventorySlot(ushort slotIndex);

    /// <summary>Drops <paramref name="quantity"/> units from <paramref name="slotIndex"/> onto the ground.</summary>
    bool TryDropInventoryItem(ushort slotIndex, int quantity);

    /// <summary>
    /// Requests moving <paramref name="quantity"/> units of the bag stack in <paramref name="fromSlot"/> into the first
    /// empty bag slot (ADR-020).
    /// </summary>
    bool TrySplitInventorySlot(ushort fromSlot, int quantity);

    /// <summary>Requests a server-side merge and sort of the backpack (ADR-020).</summary>
    bool TrySortInventory();

    /// <summary>Requests destroying <paramref name="quantity"/> units (<c>&lt;= 0</c> = all) of <paramref name="slotIndex"/> permanently (ADR-020).</summary>
    bool TryDestroyInventoryItem(ushort slotIndex, int quantity);

    /// <summary>Asks for an item of the catalog in the bag (creative mode).</summary>
    bool TryCreativeAdd(ushort itemId, ushort quantity);

    /// <summary>Asks to set one slot (creative mode).</summary>
    bool TryCreativeSetSlot(ushort itemId, ushort quantity, ushort targetSlot);

    /// <summary>Asks to empty the backpack (creative mode).</summary>
    bool TryCreativeClear();

    /// <summary>Attempts to craft <paramref name="quantity"/> instances of <paramref name="recipeId"/>.</summary>
    bool TryCraftRecipe(ushort recipeId, ushort quantity = 1);
}
