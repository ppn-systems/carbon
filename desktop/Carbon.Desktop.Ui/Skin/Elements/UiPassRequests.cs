// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Skin.Elements;

/// <summary>What the windows of a pass ask of those who draw them, apart from what each thing looks like.</summary>
public sealed class UiPassRequests
{
    /// <summary>
    /// Gets or sets whether the ornate panels draw flat (docs/art/hud-ui.md). Set it while a page shared with the start
    /// menus draws inside a world, and clear it afterwards: a button keeps its rectangle, a card loses its frame and the
    /// window panel is left to <see cref="UiWindowFrame"/>.
    /// </summary>
    public bool Flat { get; set; }

    /// <summary>
    /// Gets or sets the list a window collects its clickable rectangles into while it draws, for keyboard focus
    /// (<c>docs/art/hud-ui.md</c>); <see langword="null"/> collects nothing.
    /// </summary>
    public List<RectangleF>? ControlSink { get; set; }

    /// <summary>Gets or sets whether windows cast a soft shadow; off on the Low preset.</summary>
    public bool SoftShadows { get; set; } = true;

    /// <summary>Gets where the windows of the current pass were drawn.</summary>
    public WindowFootprint Footprint { get; } = new();
}
