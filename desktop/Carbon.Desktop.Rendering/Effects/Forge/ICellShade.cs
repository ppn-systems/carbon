// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>
/// What an effect makes of one cell of an item's picture. Implemented by value types, so painting with one allocates
/// nothing; a transparent colour leaves the cell out.
/// </summary>
internal interface ICellShade
{
    ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color);
}

/// <summary>The item as it is.</summary>
internal readonly struct PlainShade : ICellShade
{
    public ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color) => color;
}
