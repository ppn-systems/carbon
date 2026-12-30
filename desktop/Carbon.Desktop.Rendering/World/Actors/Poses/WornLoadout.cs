// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>The loadout the local player's figure shows: the worn armour with its forge sheen and enchant aura.</summary>
internal static class WornLoadout
{
    /// <summary>Returns the armour the player wears, with what they hold in the hand.</summary>
    public static VisualEquipmentLoadout Of(IWorldReadModel world, ushort heldId, byte heldLevel, byte heldGlow)
    {
        ItemSlot head = world.GetInventorySlot(PlayerInventoryLayout.HeadSlot);
        ItemSlot chest = world.GetInventorySlot(PlayerInventoryLayout.ChestSlot);
        ItemSlot legs = world.GetInventorySlot(PlayerInventoryLayout.LegsSlot);
        ItemSlot feet = world.GetInventorySlot(PlayerInventoryLayout.FeetSlot);
        EnchantmentCatalog enchants = world.Items.Rules.Enchantments;
        ArmorVfx glow = new(
            Level(in head),
            Glow(enchants, in head),
            Level(in chest),
            Glow(enchants, in chest),
            Level(in legs),
            Glow(enchants, in legs),
            Level(in feet),
            Glow(enchants, in feet));
        return new VisualEquipmentLoadout((ushort)head.ItemId, (ushort)chest.ItemId, (ushort)legs.ItemId, (ushort)feet.ItemId, heldId, heldLevel, heldGlow, glow);
    }

    private static byte Level(in ItemSlot slot) => slot.IsEmpty ? (byte)0 : slot.UpgradeLevel;

    private static byte Glow(EnchantmentCatalog enchants, in ItemSlot slot) =>
        slot.IsEmpty ? (byte)0 : enchants.GetGlow(slot.Enchantments).Pack();
}
