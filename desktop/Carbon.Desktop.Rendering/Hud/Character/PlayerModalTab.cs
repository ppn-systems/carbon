// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.Hud.Character;

/// <summary>Primary player menu tabs hosted on the top of the unified fixed-size player window.</summary>
public enum PlayerModalTab : byte
{
    /// <summary>Minecraft-inspired compact backpack, hotbar, and armor equipment tab (<c>[I]</c>).</summary>
    Inventory = 0,

    /// <summary>Detailed hero info, telemetry, and attribute allocator tab (opened via Inventory <c>[I]</c>).</summary>
    Character = 1,

    /// <summary>Crafting workshop blueprint tab (<c>[C]</c>).</summary>
    Crafting = 2,

    /// <summary>Class skill mastery tab (<c>[K]</c>, shown only after class advancement).</summary>
    Skills = 3,
}
