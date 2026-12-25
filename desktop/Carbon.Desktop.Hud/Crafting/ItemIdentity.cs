// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>What tells one piece of gear from another; wear and quantity do not.</summary>
internal readonly record struct ItemIdentity(uint ItemId, ulong InstanceId, byte UpgradeLevel, ItemEnchantments Enchantments, ItemSockets Sockets)
{
    public static ItemIdentity Of(in ItemSlot slot) => new(slot.ItemId, slot.InstanceId, slot.UpgradeLevel, slot.Enchantments, slot.Sockets);
}
