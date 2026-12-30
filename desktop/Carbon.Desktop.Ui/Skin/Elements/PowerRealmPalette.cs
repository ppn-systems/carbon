// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Skin.Elements;

/// <summary>
/// Dark Fantasy tier accent palette for the 12 Power Realms (ADR-080).
/// Shared across nameplates, character sheet, target card, and breakthrough banner.
/// </summary>
public static class PowerRealmPalette
{
    /// <summary>Returns the tier-colored accent for <paramref name="tier"/> (<c>1..12</c>).</summary>
    public static ColorRgba Accent(byte tier) => tier switch
    {
        1 => new ColorRgba(164, 170, 182, 255),
        2 => new ColorRgba(232, 228, 216, 255),
        3 => new ColorRgba(134, 224, 166, 255),
        4 => new ColorRgba(96, 172, 248, 255),
        5 => new ColorRgba(72, 218, 250, 255),
        6 => new ColorRgba(182, 132, 252, 255),
        7 => new ColorRgba(156, 92, 246, 255),
        8 => new ColorRgba(246, 194, 74, 255),
        9 => new ColorRgba(252, 138, 56, 255),
        10 => new ColorRgba(244, 72, 88, 255),
        11 => new ColorRgba(255, 96, 68, 255),
        >= 12 => new ColorRgba(255, 224, 102, 255),
        _ => new ColorRgba(164, 170, 182, 255),
    };
}
