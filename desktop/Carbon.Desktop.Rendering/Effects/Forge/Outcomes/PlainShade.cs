// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>The item as it is.</summary>
internal readonly struct PlainShade : ICellShade
{
    public ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color) => color;
}
