// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>The 7x7 pixel signs of the windows.</summary>
internal enum UiPixelGlyph : byte
{
    Tick = 0,
    Minus = 1,
    Plus = 2,
    ArrowUp = 3,
    ArrowDown = 4,
    ArrowLeft = 5,
    ArrowRight = 6,
    Cross = 7,
    Magnifier = 8,
    Coin = 9,
    Diamond = 10,
    Star = 11,

    /// <summary>A crown: the leader of a guild.</summary>
    Crown = 12,

    /// <summary>Two chevrons: an officer of a guild.</summary>
    Chevron = 13,

    /// <summary>A banner on a pole: a guild or a war.</summary>
    Flag = 14,

    /// <summary>Head and shoulders: a person.</summary>
    Person = 15,

    /// <summary>A flame: the Potential a hero has to spend.</summary>
    Potential = 16,

    /// <summary>An open book: the class skills.</summary>
    OpenBook = 17,

    /// <summary>An arrow down into a chest: quick stack.</summary>
    IntoChest = 18,

    /// <summary>Bars of falling length beside an arrow: sort.</summary>
    SortBars = 19,
}
