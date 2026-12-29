// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;

namespace Carbon.Application.World.Players;

/// <summary>One item of a <see cref="GearSignature"/>.</summary>
internal readonly record struct GearPiece(uint ItemId, ulong InstanceId, byte UpgradeLevel, ItemEnchantments Enchantments, ItemSockets Sockets)
{
    /// <summary>Reads slot <paramref name="index"/>; an empty or missing slot is the default.</summary>
    public static GearPiece At(InventoryContainer inventory, int index)
    {
        if ((uint)index >= (uint)inventory.Capacity)
        {
            return default;
        }

        ItemSlot slot = inventory.GetSlot(index);
        return slot.IsEmpty ? default : new GearPiece(slot.ItemId, slot.InstanceId, slot.UpgradeLevel, slot.Enchantments, slot.Sockets);
    }

    /// <summary>Gets whether <see cref="At"/> would read this very piece, without copying the slot.</summary>
    public bool IsAt(ReadOnlySpan<ItemSlot> slots, int index)
    {
        if ((uint)index >= (uint)slots.Length || slots[index].IsEmpty)
        {
            return this == default;
        }

        ref readonly ItemSlot slot = ref slots[index];
        return slot.ItemId == this.ItemId && slot.InstanceId == this.InstanceId && slot.UpgradeLevel == this.UpgradeLevel &&
            slot.Enchantments == this.Enchantments && slot.Sockets == this.Sockets;
    }
}
