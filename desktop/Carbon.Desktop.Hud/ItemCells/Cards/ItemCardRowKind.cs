// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>What a row of the item card is.</summary>
internal enum ItemCardRowKind : byte
{
    /// <summary>The hairline that opens a group.</summary>
    Rule = 0,

    /// <summary>A small 12u line.</summary>
    Note = 1,

    /// <summary>A wrapped 14u line.</summary>
    Text = 2,

    /// <summary>A label, its value and perhaps a difference.</summary>
    Stat = 3,
}
