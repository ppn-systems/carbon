// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud.Smelting;

/// <summary>What the cursor is over in the furnace window (ADR-053).</summary>
public enum FurnaceTarget : byte
{
    /// <summary>Nothing that reacts.</summary>
    None = 0,

    /// <summary>The ore (input) slot.</summary>
    Input = 1,

    /// <summary>The fuel slot.</summary>
    Fuel = 2,

    /// <summary>The ingot (output) slot.</summary>
    Output = 3,

    /// <summary>A bag slot (hotbar or backpack); the index says which.</summary>
    Bag = 4,

    /// <summary>The close button.</summary>
    Close = 5,
}
