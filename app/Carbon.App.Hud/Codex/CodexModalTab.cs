// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Codex;

/// <summary>Active tab of the <c>[J]</c> Codex modal (ADR-079).</summary>
public enum CodexModalTab : byte
{
    /// <summary>Monster Bestiary with 3 knowledge tiers and live portrait rigs.</summary>
    Bestiary = 0,

    /// <summary>World Atlas showing all 16 biomes and discovery status.</summary>
    Biomes = 1,

    /// <summary>What is built in the world, and what one does there.</summary>
    Places = 2,

    /// <summary>Status effects.</summary>
    Effects = 3,

    /// <summary>Consumables, food, weapons, and armor compendium.</summary>
    Compendium = 4,

    /// <summary>Achievement progress by group and the title to show (ADR-108).</summary>
    Achievements = 5,
}
