// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>The colours of a cell sign's marks: <c>+ % =</c> lit, body and shade, <c>^ -</c> a second lit and shade.</summary>
internal readonly record struct CellColors(ColorRgba Lit, ColorRgba Body, ColorRgba Shade, ColorRgba LowLit = default, ColorRgba LowShade = default)
{
    public ColorRgba Of(char cell) => cell switch
    {
        '+' => this.Lit,
        '%' => this.Body,
        '=' => this.Shade,
        '^' => this.LowLit,
        '-' => this.LowShade,
        _ => CellArt.Outline,
    };
}
