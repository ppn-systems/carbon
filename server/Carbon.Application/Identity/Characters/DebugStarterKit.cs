// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Configuration;
using Carbon.Creatures.Pets;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;

namespace Carbon.Application.Identity.Characters;

/// <summary>
/// Review items a Debug host grants new characters (screenshot review). Set only from the <c>CARBON_DEBUG_*</c> host
/// options; <see cref="None"/> otherwise, so every character starts with nothing (ADR-030).
/// </summary>
public sealed class DebugStarterKit
{
    /// <summary>Gold a character starts with when <see cref="ForgeKit"/> is on.</summary>
    public const long ForgeKitGold = 50_000L;

    /// <summary>Gets the empty kit (release hosts).</summary>
    public static DebugStarterKit None { get; } = new();

    /// <summary>Gets extra items added to the bag (<c>CARBON_DEBUG_STARTER_ITEMS</c>, ADR-020).</summary>
    public IReadOnlyList<DebugStarterItem> StarterItems { get; init; } = [];

    /// <summary>
    /// Gets whether new characters receive the forge review kit (<c>CARBON_DEBUG_FORGE_KIT</c>): a +8 iron sword in the
    /// selected hotbar slot, enhancement materials, protection scrolls and gold.
    /// </summary>
    public bool ForgeKit { get; init; }

    /// <summary>
    /// Gets whether the gear the kits grant starts worn to 40 % durability (<c>CARBON_DEBUG_WORN_GEAR</c>), for review of
    /// the blacksmith's repair mode.
    /// </summary>
    public bool WornGear { get; init; }

    /// <summary>
    /// Gets the durability shares (percent of max) the kits' durable items start at, in slot order with the last
    /// repeating (<c>CARBON_DEBUG_WORN_GEAR=p1,p2,...</c>), for review of the ADR-035 warning colours.
    /// </summary>
    public IReadOnlyList<int> WornGearPercents { get; init; } = [];

    /// <summary>Gets the forge level of the worn iron armour new characters start in (<c>CARBON_DEBUG_ARMOR_FX</c>, ADR-055).</summary>
    public byte ArmorFxLevel { get; init; }

    /// <summary>Gets the defense enchant lines on each worn armour piece (see <see cref="ArmorFxLevel"/>).</summary>
    public byte ArmorFxLines { get; init; }

    /// <summary>Gets whether new characters start with pets (<c>CARBON_DEBUG_PETS</c>), for review of ADR-104.</summary>
    public bool PetKit { get; init; }

    /// <summary>Gets the saved stable a new character starts with: three grown pets, the first one out.</summary>
    public byte[]? StartingPets
    {
        get
        {
            if (!this.PetKit)
            {
                return null;
            }

            PetRoster roster = new();
            foreach ((ushort species, byte level) in (ReadOnlySpan<(ushort, byte)>)[(131, 22), (101, 3), (123, 12)])
            {
                _ = roster.TryAdd(new PetRecord(species, level, fullness: 90f - ((roster.Count + 1) * 12f)));
            }

            _ = roster.TryChoose(0);
            return roster.Serialize();
        }
    }

    /// <summary>Gets the gold a new character starts with.</summary>
    public long StartingGold => this.ForgeKit ? ForgeKitGold : 0L;

    /// <summary>Puts the kit into a new character's inventory.</summary>
    public void Apply(ItemRules rules, InventoryContainer inventory, byte selectedSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        this.GrantStarterItems(rules, inventory);
        if (this.ForgeKit)
        {
            GrantForgeKit(rules, inventory, selectedSlot);
        }

        if (this.WornGear)
        {
            WearGear(inventory);
        }
        else if (this.WornGearPercents.Count > 0)
        {
            WearGearTo(inventory, this.WornGearPercents);
        }

        if (this.ArmorFxLevel > 0 || this.ArmorFxLines > 0)
        {
            this.WearForgedArmor(rules, inventory);
        }
    }

    private void GrantStarterItems(ItemRules rules, InventoryContainer inventory)
    {
        foreach (DebugStarterItem extra in this.StarterItems)
        {
            if (!rules.Items.TryGet(extra.ItemId, out ItemArchetype? def))
            {
                continue;
            }

            ItemSlot slot = new(extra.ItemId, extra.Quantity, 0UL, def.MaxDurability);
            if (extra.UpgradeLevel > 0)
            {
                slot = ItemEnhancementPolicy.WithUpgradeLevel(in slot, extra.UpgradeLevel) with
                {
                    Durability = ItemEnhancementRules.GetEffectiveMaxDurability(rules, def, extra.UpgradeLevel),
                };
            }

            _ = PlayerInventoryLayout.TryAddBagItem(inventory, in slot, rules.GetMaxStackSize(extra.ItemId));
        }
    }

    private void WearForgedArmor(ItemRules rules, InventoryContainer inv)
    {
        (int Slot, uint ItemId)[] pieces =
        [
            (PlayerInventoryLayout.HeadSlot, StarterGameCatalog.IronHelmet),
            (PlayerInventoryLayout.ChestSlot, StarterGameCatalog.IronChestplate),
            (PlayerInventoryLayout.LegsSlot, StarterGameCatalog.IronLeggings),
            (PlayerInventoryLayout.FeetSlot, StarterGameCatalog.IronBoots),
        ];
        foreach ((int slotIndex, uint itemId) in pieces)
        {
            if (!rules.Items.TryGet(itemId, out ItemArchetype? def))
            {
                continue;
            }

            ItemSlot slot = new(itemId, 1, 0UL, def.MaxDurability);
            if (this.ArmorFxLevel > 0)
            {
                slot = ItemEnhancementPolicy.WithUpgradeLevel(in slot, this.ArmorFxLevel);
            }

            ItemEnchantments lines = default;
            int added = 0;
            foreach (EnchantDefinition enchant in rules.Enchantments.All)
            {
                if (added >= this.ArmorFxLines)
                {
                    break;
                }

                if (enchant.Category == EnchantCategory.Defense && lines.TryAppend(new EnchantLine(enchant.Id, 1), out ItemEnchantments next))
                {
                    lines = next;
                    added++;
                }
            }

            inv.SetSlot(slotIndex, slot with { Enchantments = lines });
        }
    }

    private static void WearGearTo(InventoryContainer inv, IReadOnlyList<int> percents)
    {
        int next = 0;
        for (int i = 0; i < inv.Capacity; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (!slot.IsEmpty && slot.Durability > 0f)
            {
                int percent = percents[Math.Min(next++, percents.Count - 1)];
                inv.SetSlot(i, slot with { Durability = slot.Durability * percent / 100f });
            }
        }
    }

    private static void WearGear(InventoryContainer inv)
    {
        for (int i = 0; i < inv.Capacity; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (!slot.IsEmpty && slot.Durability > 0f)
            {
                inv.SetSlot(i, slot with { Durability = slot.Durability * 0.4f });
            }
        }
    }

    private static void GrantForgeKit(ItemRules rules, InventoryContainer inv, byte selectedSlot)
    {
        ItemCatalog items = rules.ItemCatalog;
        uint sword = items.ResolveId("iron_sword");
        float durability = rules.Items.TryGet(sword, out ItemArchetype? def) ? ItemEnhancementRules.GetEffectiveMaxDurability(rules, def, 8) : 0f;
        inv.SetSlot(selectedSlot, new ItemSlot(sword, 1, Durability: durability, UpgradeLevel: 8));
        foreach ((string code, int quantity) in (ReadOnlySpan<(string, int)>)[("iron_ingot", 40), ("mana_crystal", 60), ("stone_core", 10), ("forge_ward_scroll", 5), ("blessed_forge_scroll", 3)])
        {
            _ = PlayerInventoryLayout.TryAddBagItem(inv, new ItemSlot(items.ResolveId(code), quantity), items.GetMaxStack(items.ResolveId(code)));
        }

        DrillFirstSockets(rules, inv);
    }

    // Each piece the kit holds has its first socket drilled, so both states of the gem tab can be reviewed (ADR-197).
    private static void DrillFirstSockets(ItemRules rules, InventoryContainer inv)
    {
        for (int i = 0; i < inv.Capacity; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (!slot.IsEmpty && slot.Sockets.IsEmpty && rules.Gems.GetSocketCount(slot.ItemId) > 0)
            {
                inv.SetSlot(i, slot with { Sockets = slot.Sockets.DrillNext() });
            }
        }
    }
}
