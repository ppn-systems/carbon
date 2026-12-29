// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Players;

/// <summary>
/// What of the held and worn items changes a player's stats, enchants and look. Quantity, durability and freshness
/// are left out, so wear or a spent arrow changes nothing.
/// </summary>
internal readonly record struct GearSignature(
    GearPiece Held,
    GearPiece Head,
    GearPiece Chest,
    GearPiece Legs,
    GearPiece Feet,
    GearPiece Accessory1,
    GearPiece Accessory2)
{
    /// <summary>Reads the signature of what <paramref name="state"/> holds and wears now.</summary>
    public static GearSignature Of(PlayerState state)
    {
        InventoryContainer inventory = state.Inventory;
        return new GearSignature(
            GearPiece.At(inventory, state.Session.SelectedHotbarSlot),
            GearPiece.At(inventory, PlayerInventoryLayout.HeadSlot),
            GearPiece.At(inventory, PlayerInventoryLayout.ChestSlot),
            GearPiece.At(inventory, PlayerInventoryLayout.LegsSlot),
            GearPiece.At(inventory, PlayerInventoryLayout.FeetSlot),
            GearPiece.At(inventory, PlayerInventoryLayout.Accessory1Slot),
            GearPiece.At(inventory, PlayerInventoryLayout.Accessory2Slot));
    }

    /// <summary>Gets whether <see cref="Of"/> would read this very signature.</summary>
    public bool Fits(PlayerState state)
    {
        ReadOnlySpan<ItemSlot> slots = state.Inventory.Slots;
        return this.Held.IsAt(slots, state.Session.SelectedHotbarSlot) &&
            this.Head.IsAt(slots, PlayerInventoryLayout.HeadSlot) &&
            this.Chest.IsAt(slots, PlayerInventoryLayout.ChestSlot) &&
            this.Legs.IsAt(slots, PlayerInventoryLayout.LegsSlot) &&
            this.Feet.IsAt(slots, PlayerInventoryLayout.FeetSlot) &&
            this.Accessory1.IsAt(slots, PlayerInventoryLayout.Accessory1Slot) &&
            this.Accessory2.IsAt(slots, PlayerInventoryLayout.Accessory2Slot);
    }
}
