// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>A button of the inventory window.</summary>
internal enum InventoryButton : byte
{
    /// <summary>Opens the character sheet, where potential is spent.</summary>
    Potentials = 0,

    /// <summary>Opens the class skills.</summary>
    Skills = 1,

    /// <summary>Sorts the bag.</summary>
    Sort = 2,

    /// <summary>Moves the bag's stacks into the chests in reach that hold the same.</summary>
    QuickStack = 3,

    /// <summary>Closes the window.</summary>
    Close = 4,
}
