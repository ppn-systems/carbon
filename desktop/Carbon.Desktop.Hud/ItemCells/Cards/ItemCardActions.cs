// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>What a click can do on the hovered cell; the card shows up to three of them.</summary>
[Flags]
internal enum ItemCardActions : byte
{
    None = 0,

    /// <summary>Shift+click moves the stack.</summary>
    QuickMove = 1,

    /// <summary>Ctrl+click splits it.</summary>
    Split = 2,

    /// <summary>Alt+click marks it as a favourite, or unmarks it.</summary>
    Favorite = 4,
}
