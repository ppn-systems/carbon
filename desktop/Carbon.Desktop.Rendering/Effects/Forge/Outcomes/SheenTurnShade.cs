// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>
/// An item turning to its new sheen: a bright band crosses it from the upper left, and behind the band the cells are the
/// new level's. It starts out hot and cools.
/// </summary>
internal readonly struct SheenTurnShade : ICellShade
{
    private readonly ItemCells _new;
    private readonly float _edge;
    private readonly HeatShade _heat;

    /// <param name="turned">The item at its new level.</param>
    /// <param name="share">How far the band has crossed, <c>0..1</c>.</param>
    /// <param name="heat">The heat still in the metal.</param>
    public SheenTurnShade(ItemCells turned, float share, float heat)
    {
        _new = turned;
        _heat = new HeatShade(heat);
        _edge = float.Lerp(turned.Left + turned.Top - 2f, turned.Right + turned.Bottom + 1f, share);
    }

    public ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color)
    {
        float behind = _edge - (column + row);
        if (behind < 0f || kind == CellKind.Rim)
        {
            return _heat.Shade(cells, column, row, kind, color);
        }

        ColorRgba turned = _new.KindAt(column, row) == CellKind.Empty ? color : _new.ColorAt(column, row);
        return behind < 3f && kind == CellKind.Body
            ? ColorRgba.MixKeepingAlpha(turned, ForgePalette.GoldPale, behind < 1.5f ? 0.9f : 0.5f)
            : turned;
    }
}
