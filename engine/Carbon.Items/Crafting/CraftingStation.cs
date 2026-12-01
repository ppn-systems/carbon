// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Crafting;

/// <summary>
/// Workstation a recipe must be crafted at. Values are stable (append, never renumber).
/// </summary>
public enum CraftingStation : byte
{
    /// <summary>Hand-craftable anywhere.</summary>
    None = 0,

    /// <summary>Carpentry and general assembly bench.</summary>
    Workbench = 1,

    /// <summary>Anvil: forges gear from ingots. Smelting moved to <see cref="Furnace"/> (ADR-053).</summary>
    Forge = 2,

    /// <summary>Cooking stove / campfire.</summary>
    Stove = 3,

    /// <summary>Alchemy table for potions and enchanted gear.</summary>
    Alchemy = 4,

    /// <summary>Furnace: smelts one ore stack into ingots over time, burning fuel (ADR-053). Never an instant craft.</summary>
    Furnace = 5
}
