// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The colours that carry a meaning on the column's plates (docs/art/look.md).</summary>
internal static class HudCardColors
{
    public static readonly ColorRgba Brass = new(224, 202, 152, 255);
    public static readonly ColorRgba Good = new(96, 168, 128, 255);
    public static readonly ColorRgba Bad = new(188, 76, 82, 255);

    /// <summary>Behind a portrait of a creature or another player.</summary>
    public static readonly ColorRgba Well = new(24, 32, 48, 255);

    /// <summary>Behind the hero's own portrait: lighter and warm, so that black hair shows.</summary>
    public static readonly ColorRgba HeroWell = new(112, 98, 86, 255);

    /// <summary>The empty track of a card's bar.</summary>
    public static readonly ColorRgba Track = new(255, 255, 255, 22);
}
