// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Runtime session flags passed to <see cref="SettingsModalWidget"/> (singleplayer cheat state, ADR-064 / ADR-065).
/// </summary>
/// <param name="IsOwnWorld">Whether the active session hosts a local singleplayer world.</param>
/// <param name="LocalCheatsEnabled">Whether Allow Cheats is currently active.</param>
/// <param name="CheatsNever">Whether the world is one life, which never has cheats (ADR-202).</param>
/// <param name="LocalCheatsUsed">Whether cheats have already been activated once this world session.</param>
/// <param name="InWorld">Whether the settings are opened over a world, and so use the in-world frame (docs/art/hud-ui.md).</param>
/// <param name="Window">The game window the display rows act on; <see langword="null"/> shows the defaults and ignores clicks.</param>
/// <param name="OpenLogFolder">Opens the folder of the log; <see langword="null"/> ignores the press.</param>
/// <param name="ActiveGameMode">Current local world game mode (Survival or Creative, ADR-078).</param>
/// <param name="Lan">The door of the local world (ADR-203); <see langword="null"/> reads as closed.</param>
/// <param name="CopyText">Puts a text on the clipboard and tells whether it was taken; <see langword="null"/> offers no copy.</param>
internal readonly record struct SettingsModalContext(
    bool IsOwnWorld = false,
    bool LocalCheatsEnabled = false,
    bool LocalCheatsUsed = false,
    bool CheatsNever = false,
    Carbon.Contracts.Common.Sidecar.GameMode ActiveGameMode = Carbon.Contracts.Common.Sidecar.GameMode.Survival,
    bool InWorld = false,
    Carbon.Graphics.Windowing.Abstractions.IGameWindow? Window = null,
    System.Action? OpenLogFolder = null,
    Carbon.Desktop.Abstractions.Singleplayer.LanStatus? Lan = null,
    System.Func<string, bool>? CopyText = null)
{
    /// <summary>Gets whether another hero may be played here: in the owner's own world, unless it gives one life.</summary>
    public bool CanChangeHero => this.IsOwnWorld && !this.CheatsNever;
}
