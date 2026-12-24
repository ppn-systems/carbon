// Copyright (c) 2026 PPN Systems. All rights reserved.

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
}
