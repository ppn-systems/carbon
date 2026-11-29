// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Fonts;

/// <summary>
/// Semantic typography roles baked cleanly per UI scale and locale.
/// </summary>
public enum GameFontRole : byte
{
    /// <summary>Primary legible UI font (<c>Inter</c>): Inventory, Settings, Chat, Tooltip, general HUD, and menus.</summary>
    Ui = 0,

    /// <summary>Imperial carved-serif display font (<c>Cinzel</c>): game title, region/biome names, bosses, and quests.</summary>
    Display = 1,

    /// <summary>Ancient uncial serif (<c>Uncial Antiqua</c>): magic skills, ancient relics/artifacts, and dungeons/shrines.</summary>
    Arcane = 2,

    /// <summary>Compact high-contrast numeric font (<c>Roboto Condensed</c>): damage numbers, combat log, status, and stats.</summary>
    Numeric = 3,
}
