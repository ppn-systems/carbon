// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Items.Enchanting;

/// <summary>Which kinds of items an enchant may roll on (<c>enchantments.json</c> <c>appliesTo</c>).</summary>
[Flags]
public enum EnchantTargets : byte
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Weapons (melee, bows, staffs).</summary>
    Weapon = 1,

    /// <summary>Head, chest, legs and feet armor.</summary>
    Armor = 2,

    /// <summary>Rings and amulets.</summary>
    Accessory = 4,

    /// <summary>Axes, pickaxes and hammers.</summary>
    Tool = 8,

    /// <summary>Every enchantable item.</summary>
    Any = Weapon | Armor | Accessory | Tool,
}
