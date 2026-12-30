// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>
/// One row of the item card. <see cref="Sign"/> says whether the hovered piece has more (+1) or less (-1) than the worn one,
/// which <see cref="Better"/> judges: of some stats less is better.
/// </summary>
internal readonly record struct ItemCardRow(
    ItemCardRowKind Kind,
    string Text,
    ColorRgba Color,
    string Value = "",
    string Delta = "",
    int Sign = 0,
    bool Better = false);
