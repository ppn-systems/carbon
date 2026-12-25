// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Items.Catalog;

/// <summary>
/// Stable item id constants and the starter loadout. Item stats and recipes are data (<c>items.json</c>,
/// <c>recipes.json</c>) and live in an <see cref="ItemRules"/> instance owned by the server world or the client session.
/// </summary>
public static class StarterGameCatalog
{
    /// <summary>Hand-made wood axe (Harvest tier 1).</summary>
    public const uint WoodAxe = 1;

    /// <summary>Stone pickaxe (Harvest tier 2).</summary>
    public const uint StonePickaxe = 2;

    /// <summary>Forged iron sword for close-quarters melee combat.</summary>
    public const uint IronSword = 3;

    /// <summary>Timber harvested from trees.</summary>
    public const uint WoodLog = 4;

    /// <summary>Restorative berry/mushroom consumable (+25 HP).</summary>
    public const uint BerryHerb = 8;

    /// <summary>Light stitched leather cap (Head armor).</summary>
    public const uint LeatherCap = 13;

    /// <summary>Light reinforced leather tunic (Chest armor).</summary>
    public const uint LeatherTunic = 14;

    /// <summary>Light stitched leather greaves (Leg armor).</summary>
    public const uint LeatherGreaves = 15;

    /// <summary>Light leather travel boots (Feet armor).</summary>
    public const uint LeatherBoots = 16;

    /// <summary>Forged vanguard iron helmet (Head armor).</summary>
    public const uint IronHelmet = 17;

    /// <summary>Forged vanguard iron chestplate (Chest armor).</summary>
    public const uint IronChestplate = 18;

    /// <summary>Forged vanguard iron leggings (Leg armor).</summary>
    public const uint IronLeggings = 19;

    /// <summary>Forged vanguard iron boots (Feet armor).</summary>
    public const uint IronBoots = 20;

    /// <summary>Arcane mana-infused crystal crown (Head armor).</summary>
    public const uint CrystalCrown = 21;

    /// <summary>Arcane crystal-weave battlemage robe (Chest armor).</summary>
    public const uint CrystalRobe = 22;

    /// <summary>Restorative mana &amp; stamina tonic (+45 MP, +30 Stamina).</summary>
    public const uint ManaTonic = 23;

    /// <summary>Hunter ashwood recurve bow (ranged physical projectiles).</summary>
    public const uint HuntingBow = 24;

    /// <summary>Crystal-tipped arcane mage staff (fires mana bolts, +30 MaxMP).</summary>
    public const uint ArcaneStaff = 25;

    /// <summary>Archmage astral crystal staff (+50 MaxMP, high-power mana bolts).</summary>
    public const uint CrystalStaff = 27;

    /// <summary>Tier 1 wooden builder's hammer (unifies basic wood/floor/furniture blueprint placement).</summary>
    public const uint WoodHammer = 219;

    /// <summary>
    /// Populates a fresh character inventory with default starter Vanguard gear.
    /// </summary>
    /// <param name="inventory">Target inventory container.</param>
    public static void GrantStarterLoadout(InventoryContainer inventory) =>
        GrantStarterLoadout(inventory, startingClass: 0);

    /// <summary>
    /// Populates a fresh character inventorytailored for <paramref name="startingClass"/>
    /// (<c>0</c>=Vanguard Sword, <c>1</c>=Ranger Bow, <c>2</c>=Arcanist Staff).
    /// </summary>
    /// <param name="inventory">Target inventory container.</param>
    /// <param name="startingClass">Selected starting hero class byte.</param>
    public static void GrantStarterLoadout(InventoryContainer inventory, byte startingClass)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        inventory.Clear();
        if (inventory.Capacity > 0)
        {
            inventory.SetSlot(0, new ItemSlot(WoodAxe, 1, 0, 80f));
        }

        if (inventory.Capacity > 1)
        {
            inventory.SetSlot(1, new ItemSlot(StonePickaxe, 1, 0, 160f));
        }

        if (inventory.Capacity > 2)
        {
            ItemSlot primaryWeapon = startingClass switch
            {
                1 => new ItemSlot(HuntingBow, 1, 0, 180f),
                2 => new ItemSlot(ArcaneStaff, 1, 0, 190f),
                _ => new ItemSlot(IronSword, 1, 0, 200f),
            };
            inventory.SetSlot(2, in primaryWeapon);
        }

        if (inventory.Capacity > 3)
        {
            inventory.SetSlot(3, new ItemSlot(BerryHerb, 5));
        }

        if (inventory.Capacity > 4)
        {
            inventory.SetSlot(4, new ItemSlot(WoodHammer, 1, 0, 120f));
        }

        if (inventory.Capacity > 6)
        {
            inventory.SetSlot(6, new ItemSlot(ManaTonic, startingClass == 2 ? 6 : 3));
        }

        if (inventory.Capacity > 7)
        {
            // Building materials: wall/door kits only select blueprints, so starters carry logs for six walls.
            inventory.SetSlot(7, new ItemSlot(WoodLog, 18));
        }

        if (inventory.Capacity > PlayerInventoryLayout.HeadSlot)
        {
            inventory.SetSlot(PlayerInventoryLayout.HeadSlot, new ItemSlot(LeatherCap, 1, 0, 120f));
        }

        if (inventory.Capacity > PlayerInventoryLayout.ChestSlot)
        {
            inventory.SetSlot(PlayerInventoryLayout.ChestSlot, new ItemSlot(LeatherTunic, 1, 0, 150f));
        }

        if (inventory.Capacity > PlayerInventoryLayout.FeetSlot)
        {
            inventory.SetSlot(PlayerInventoryLayout.FeetSlot, new ItemSlot(LeatherBoots, 1, 0, 120f));
        }
    }
}
