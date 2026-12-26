// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>The colours of ground nobody has explored, shared by the composed pictures and the sheet under them.</summary>
internal static class MapColors
{
    /// <summary>The glass of the status strip and of the minimap.</summary>
    public static readonly ColorRgba Plate = UiPalette.CardSolid with { A = 255 };

    /// <summary>The unpainted paper of the World Map, where nothing is explored.</summary>
    public static readonly ColorRgba Paper = new(47, 42, 38, 255);

    /// <summary>The grain of the paper.</summary>
    public static readonly ColorRgba Grain = new(55, 49, 43, 255);

    /// <summary>The line of ink where explored land ends.</summary>
    public static readonly ColorRgba Ink = new(107, 86, 66, 255);
}
