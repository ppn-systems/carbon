// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>Only the cells of one piece, its broken edges still hot.</summary>
internal readonly struct PieceShade : ICellShade
{
    private readonly ItemPieces _pieces;
    private readonly int _index;
    private readonly float _heat;
    private readonly float _alpha;

    public PieceShade(ItemPieces pieces, int index, float heat, float alpha)
    {
        _pieces = pieces;
        _index = index;
        _heat = heat;
        _alpha = alpha;
    }

    public ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color)
    {
        if (_pieces.OwnerAt(column, row) != _index)
        {
            return default;
        }

        bool broken = this.IsBreak(column - 1, row) || this.IsBreak(column + 1, row) || this.IsBreak(column, row - 1) || this.IsBreak(column, row + 1);
        ColorRgba shown = broken && kind == CellKind.Body
            ? ColorRgba.MixKeepingAlpha(color, ForgePalette.Fire, _heat)
            : color;
        return SmithMath.Fade(shown, _alpha);
    }

    private bool IsBreak(int column, int row)
    {
        int other = _pieces.OwnerAt(column, row);
        return other >= 0 && other != _index;
    }
}
