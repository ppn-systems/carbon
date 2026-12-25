// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>The colours of ground nobody has explored, shared by the composed pictures and the plate under them.</summary>
internal static class MapColors
{
    /// <summary>The plate of unexplored ground.</summary>
    public static readonly ColorRgba Plate = UiPalette.CardSolid with { A = 255 };

    /// <summary>The body of a cloud on the plate.</summary>
    public static readonly ColorRgba Cloud = new(19, 27, 43, 255);

    /// <summary>The top and left of a cloud.</summary>
    public static readonly ColorRgba CloudLit = new(28, 39, 64, 255);

    /// <summary>The line where explored land ends.</summary>
    public static readonly ColorRgba Rim = new(42, 52, 72, 255);
}
