// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Codex;

/// <summary>Active tab of the <c>[J]</c> Codex &amp; Cosmetic Wardrobe modal (ADR-079).</summary>
public enum CodexModalTab : byte
{
    /// <summary>Monster Bestiary with 3 knowledge tiers and live portrait rigs.</summary>
    Bestiary = 0,

    /// <summary>World Atlas showing all 16 biomes and discovery status.</summary>
    Biomes = 1,

    /// <summary>Consumables, food, weapons, and armor compendium.</summary>
    Compendium = 2,

    /// <summary>Cosmetic Wardrobe (4 vanity slots) and 12 unlockable Codex titles.</summary>
    Wardrobe = 3,
}
