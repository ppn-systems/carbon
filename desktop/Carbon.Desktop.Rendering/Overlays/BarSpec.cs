// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>One bar for <see cref="BarPainter"/>, in whole window pixels.</summary>
/// <param name="Inner">The track, inside the rim.</param>
/// <param name="Fill">How full it is, 0 to 1.</param>
/// <param name="Color">The colour of the fill.</param>
internal readonly record struct BarSpec(RectangleF Inner, float Fill, ColorRgba Color)
{
    /// <summary>Gets how full it was before what was just lost, 0 to 1.</summary>
    public float Lost { get; init; }

    public ColorRgba Rim { get; init; } = UiPalette.BarRim;

    public float Alpha { get; init; } = 1f;

    /// <summary>Gets whether quarter marks stand on it.</summary>
    public bool Quarters { get; init; }
}
