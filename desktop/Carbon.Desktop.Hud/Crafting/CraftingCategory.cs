// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The category tabs of the crafting window, in the order they stand.</summary>
internal enum CraftingCategory : byte
{
    /// <summary>Every recipe.</summary>
    All = 0,

    /// <summary>What is made to fight with.</summary>
    Weapons = 1,

    /// <summary>What is worn.</summary>
    Armor = 2,

    /// <summary>What is worked with.</summary>
    Tools = 3,

    /// <summary>What is placed, and the tools that build.</summary>
    Build = 4,

    /// <summary>What is used up.</summary>
    Potions = 5,
}
