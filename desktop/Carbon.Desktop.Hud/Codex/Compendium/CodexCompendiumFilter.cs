// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Codex.Compendium;

/// <summary>Category filter chips for the Compendium tab of the <c>[J]</c> Codex modal (ADR-079).</summary>
public enum CodexCompendiumFilter : byte
{
    /// <summary>All valid catalog items.</summary>
    All = 0,

    /// <summary>Weapons, armor, tools, and accessories.</summary>
    Gear = 1,

    /// <summary>Foods, potions, elixirs, and skill scrolls.</summary>
    Consumables = 2,

    /// <summary>Resources, ores, ingots, placeables, and quest items.</summary>
    Materials = 3,
}
