// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>
/// The cuts still open on a damaged item, and the one cool glint that runs along its edge when it is whole again.
/// </summary>
internal readonly struct MendShade : ICellShade
{
    private readonly Scratches _scratches;
    private readonly int _open;
    private readonly float _glint;

    /// <param name="scratches">The item's wear.</param>
    /// <param name="open">Cuts still open.</param>
    /// <param name="glint">Where the glint is across the item, <c>0..1</c>; outside that it does not show.</param>
    public MendShade(Scratches scratches, int open, float glint)
    {
        _scratches = scratches;
        _open = open;
        _glint = glint;
    }

    public ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color)
    {
        if (kind != CellKind.Body)
        {
            return color;
        }

        int cut = _scratches.CutAt(column, row);
        if (cut >= 0 && cut < _open)
        {
            return ColorRgba.MixKeepingAlpha(color, ForgePalette.Ink, 0.9f);
        }

        // The lit lip under a cut.
        if (_scratches.CutAt(column, row - 1) is var above && above >= 0 && above < _open)
        {
            return ColorRgba.MixKeepingAlpha(color, ForgePalette.Glint, 0.55f);
        }

        if (_glint is <= 0f or >= 1f)
        {
            return color;
        }

        float edge = float.Lerp(cells.Left + cells.Top - 4f, cells.Right + cells.Bottom + 3f, _glint);
        float off = MathF.Abs(column + row - edge);
        return off > 4f ? color
            : cells.DepthAt(column, row) <= 1 ? (off <= 2f ? ForgePalette.Glint : ForgePalette.GlintCool)
            : off <= 1.5f ? ColorRgba.MixKeepingAlpha(color, ForgePalette.GlintCool, 0.55f) : color;
    }
}
