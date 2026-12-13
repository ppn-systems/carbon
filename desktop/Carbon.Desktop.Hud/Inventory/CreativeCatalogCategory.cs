// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Category tabs shown in the Creative Mode item catalog (ADR-078).
/// </summary>
internal enum CreativeCatalogCategory : byte
{
    /// <summary>All synced items.</summary>
    All = 0,

    /// <summary>Weapons and gathering/building tools.</summary>
    WeaponsAndTools = 1,

    /// <summary>Armor pieces and accessories.</summary>
    ArmorAndAccessories = 2,

    /// <summary>Placeable stations, furniture, and structures.</summary>
    BuildingAndStations = 3,

    /// <summary>Ores, ingots, wood, stone, and crafting materials.</summary>
    MaterialsAndOres = 4,

    /// <summary>Food, potions, and alchemy elixirs.</summary>
    FoodAndAlchemy = 5,

    /// <summary>Skill tomes, scrolls, quest items, and uncategorized curiosities.</summary>
    TomesAndSpecial = 6,
}
