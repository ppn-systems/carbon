// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Composition;

/// <summary>
/// The orders the HUD is composed in: the element lists <see cref="HudOverlayRenderer"/> walks. When any window is open,
/// <see cref="MainHud"/> is hidden completely to keep the player focused on the window.
/// </summary>
internal sealed class HudComposition
{
    /// <summary>Gets the always-on elements drawn over the world, in Z order.</summary>
    public required HudElementView[] MainHud { get; init; }

    /// <summary>Gets the order elements advance their clocks in.</summary>
    public required HudElementView[] StepOrder { get; init; }

    /// <summary>Gets the order elements read the world in.</summary>
    public required HudElementView[] WorldReadOrder { get; init; }

    /// <summary>Gets the order elements lay themselves out in.</summary>
    public required HudElementView[] LayoutOrder { get; init; }

    /// <summary>Gets the veil drawn over everything while the player is dead, before <see cref="DeathScreen"/> (ADR-031).</summary>
    /// <summary>Gets what is drawn in place of the main HUD while the player only looks on.</summary>
    public required HudElementView[] LookingOn { get; init; }

    public required HudElementView[] DeathVeil { get; init; }

    /// <summary>Gets the death screen drawn on top of the veil while the player is dead (ADR-031).</summary>
    public required HudElementView[] DeathScreen { get; init; }

    /// <summary>
    /// Gets the notices drawn again over an open window or the death screen, which hide <see cref="MainHud"/>: a refusal
    /// must be readable while the player is still at the control that caused it.
    /// </summary>
    public required HudElementView[] CoveredNotices { get; init; }

    /// <summary>Gets the dark of a night being slept, over the HUD and every window (ADR-200).</summary>
    public required HudElementView[] NightVeil { get; init; }

    /// <summary>Gets the server link banner, drawn last so neither a window nor the death screen hides it.</summary>
    public required HudElementView[] ConnectionBanner { get; init; }

    /// <summary>Gets the server resource-pack download progress banner, drawn above HUD and windows.</summary>
    public required HudElementView[] ModAssetSyncBanner { get; init; }
}
