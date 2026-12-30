// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>
/// The item heating inside its own shape, from its edge inwards: dark red where the heat has just arrived, then orange,
/// then pale yellow. The outline stays near-black (docs/art/look.md rule 4).
/// </summary>
internal readonly struct HeatShade : ICellShade
{
    private readonly float _heat;

    /// <param name="heat">How far the item has heated, <c>0..1</c>.</param>
    public HeatShade(float heat) => _heat = heat;

    public ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color)
    {
        if (kind != CellKind.Body || _heat <= 0f)
        {
            return color;
        }

        float reach = _heat * (cells.MaxDepth + 2.5f);
        float here = reach - (cells.DepthAt(column, row) - 1);
        return here <= 0f ? color
            : here < 1f ? ColorRgba.MixKeepingAlpha(color, ForgePalette.EmberDeep, 0.85f)
            : here < 2.2f ? ColorRgba.MixKeepingAlpha(color, ForgePalette.Ember, 0.92f)
            : here < 3.6f ? ColorRgba.MixKeepingAlpha(color, ForgePalette.Fire, 0.95f)
            : ColorRgba.MixKeepingAlpha(color, ForgePalette.FireCore, 0.95f);
    }
}
