// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>Dark cells through the item with a glow beside them.</summary>
internal readonly struct CrackShade : ICellShade
{
    private readonly CrackPath _path;
    private readonly int _steps;
    private readonly float _closed;
    private readonly HeatShade _heat;

    public CrackShade(CrackPath path, int steps, float closed, float heat)
    {
        _path = path;
        _steps = steps;
        _closed = closed;
        _heat = new HeatShade(heat);
    }

    public ColorRgba Shade(ItemCells cells, int column, int row, CellKind kind, ColorRgba color)
    {
        if (kind == CellKind.Rim)
        {
            return color;
        }

        return _path.Distance(column, row, _steps, _closed) switch
        {
            0 => ForgePalette.Ink,
            1 when kind == CellKind.Body => ForgePalette.Fire,
            _ => _heat.Shade(cells, column, row, kind, color),
        };
    }
}
