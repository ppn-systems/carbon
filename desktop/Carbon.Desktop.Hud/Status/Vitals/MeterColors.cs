// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Status.Vitals;

/// <summary>The three hard bands of a meter and the bright line at the end of its fill.</summary>
internal readonly record struct MeterColors(ColorRgba Light, ColorRgba Mid, ColorRgba Dark, ColorRgba Edge)
{
    internal static readonly MeterColors Health = new(new(210, 64, 76), new(160, 32, 44), new(110, 20, 32), new(255, 154, 160));

    internal static readonly MeterColors Mana = new(new(92, 150, 232), new(52, 108, 194), new(35, 74, 140), new(168, 204, 255));

    internal static readonly MeterColors Stamina = new(new(111, 203, 142), new(63, 156, 102), new(42, 107, 71), new(190, 244, 208));

    internal static readonly MeterColors Exhausted = new(new(176, 154, 92), new(138, 116, 62), new(96, 80, 42), new(214, 196, 134));
}
