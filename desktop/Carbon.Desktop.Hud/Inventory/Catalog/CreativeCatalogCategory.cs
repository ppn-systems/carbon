// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Inventory.Catalog;

/// <summary>
/// Tabs along the top border of the Minecraft-style Creative Mode inventory (ADR-078).
/// Tabs <c>0..5</c> sit on the top-left; <see cref="All"/> (Search) and <see cref="SurvivalInventory"/> sit on the top-right.
/// </summary>
internal enum CreativeCatalogCategory : byte
{
    /// <summary>Placeable stations, furniture, walls, and structures.</summary>
    BuildingAndStations = 0,

    /// <summary>Weapons and gathering/building tools.</summary>
    WeaponsAndTools = 1,

    /// <summary>Armor pieces and accessories.</summary>
    ArmorAndAccessories = 2,

    /// <summary>Ores, ingots, wood, stone, and crafting materials.</summary>
    MaterialsAndOres = 3,

    /// <summary>Food, potions, and alchemy elixirs (excluding scrolls).</summary>
    FoodAndAlchemy = 4,

    /// <summary>Skill scrolls, enchantment scrolls, tomes, quest items, and curiosities.</summary>
    TomesAndSpecial = 5,

    /// <summary>All synced items with instant search.</summary>
    All = 6,

    /// <summary>Full 42-slot Survival Bag/Armor/Hotbar view inside the Creative window.</summary>
    SurvivalInventory = 7,
}
