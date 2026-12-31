// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Common.Frames;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>One drawn frame of a forge tab: what <see cref="HudWindowFrame"/> says, and what it does not.</summary>
/// <param name="Window">The frame of the window.</param>
/// <param name="Forge">What the tab works from.</param>
/// <param name="PointerDown">Whether the pointer's button is held.</param>
/// <param name="ReduceFlashes">Whether white and flares are dimmed.</param>
/// <param name="Sheen">The quality gear is drawn with.</param>
internal readonly record struct ForgeFrame(
    HudWindowFrame Window,
    ForgeContext Forge,
    bool PointerDown,
    bool ReduceFlashes,
    GraphicsQuality Sheen)
{
    /// <summary>Gets the left edge of what stands on the right of the header; the title stops before it.</summary>
    public float HeaderRight { get; init; }
}
