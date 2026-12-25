// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>The colours of a cell sign's letters; a second trio colours lower case letters.</summary>
internal readonly record struct CellColors(ColorRgba Lit, ColorRgba Body, ColorRgba Shade, ColorRgba LowLit = default, ColorRgba LowShade = default)
{
    public ColorRgba Of(char cell) => cell switch
    {
        'L' => this.Lit,
        'B' => this.Body,
        'S' => this.Shade,
        'l' => this.LowLit,
        's' => this.LowShade,
        _ => CellArt.Outline,
    };
}
