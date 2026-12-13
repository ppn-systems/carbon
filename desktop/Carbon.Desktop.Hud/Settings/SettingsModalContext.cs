// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Runtime session flags passed to <see cref="SettingsModalWidget"/> (singleplayer cheat state, ADR-064 / ADR-065).
/// </summary>
/// <param name="IsSingleplayer">Whether the active session hosts a local singleplayer world.</param>
/// <param name="LocalCheatsEnabled">Whether Allow Cheats is currently active.</param>
/// <param name="LocalCheatsUsed">Whether cheats have already been activated once this world session.</param>
/// <param name="ActiveGameMode">Current local world game mode (Survival or Creative, ADR-078).</param>
internal readonly record struct SettingsModalContext(
    bool IsSingleplayer = false,
    bool LocalCheatsEnabled = false,
    bool LocalCheatsUsed = false,
    Carbon.Contracts.Common.GameMode ActiveGameMode = Carbon.Contracts.Common.GameMode.Survival);
