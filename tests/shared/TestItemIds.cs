// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Testing;

/// <summary>Item ids of the shipped <c>items.json</c> that only tests name.</summary>
internal static class TestItemIds
{
    /// <summary>Stone mined from boulders and mountain rock.</summary>
    public const uint StoneChunk = 5;

    /// <summary>Raw iron ore mined from iron veins.</summary>
    public const uint IronOre = 6;

    /// <summary>Iron ingot smelted from iron ore in a furnace (ADR-053).</summary>
    public const uint IronIngot = 104;

    /// <summary>Refined mana crystal harvested from crystalline deposits.</summary>
    public const uint ManaCrystal = 7;

    /// <summary>Crystal pickaxe (Harvest tier 3).</summary>
    public const uint CrystalPickaxe = 12;

    /// <summary>Hearty roast haunch ration (+55 HP, +40 Stamina).</summary>
    public const uint RoastMeat = 29;

    /// <summary>Arcane berry pastry (+30 HP, +60 MP).</summary>
    public const uint ArcanePie = 30;

    /// <summary>Abyssal serrated demon cleaver (heavy melee crit weapon).</summary>
    public const uint DemonCleaver = 31;

    /// <summary>Tribal skull shaman staff (medium-high hex bolt caster, +40 MaxMP).</summary>
    public const uint ShamanStaff = 32;

    /// <summary>Tier 2 forged iron builder's hammer (unlocks stone, sandstone &amp; anvil construction).</summary>
    public const uint IronHammer = 220;

    /// <summary>Tier 3 crystal builder's hammer (unlocks metal &amp; advanced fortifications).</summary>
    public const uint CrystalHammer = 221;
}
