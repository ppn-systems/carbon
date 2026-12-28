// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Common.Sidecar;

/// <summary>
/// Single source of truth for line-based stdin control commands sent from the singleplayer desktop launcher
/// to the local host sidecar process (ADR-064 / ADR-065).
/// </summary>
public static class SidecarControlCommand
{
    private const string CheatsOn = "CHEATS 1";
    private const string CheatsOff = "CHEATS 0";
    private const string GameModeSurvival = "GAMEMODE 0";
    private const string GameModeCreative = "GAMEMODE 1";
    private const string PauseOn = "PAUSE 1";
    private const string PauseOff = "PAUSE 0";

    /// <summary>Formats a live Allow Cheats state toggle line for <c>stdin</c>.</summary>
    public static string FormatCheats(bool enabled) => enabled ? CheatsOn : CheatsOff;

    /// <summary>Formats a live singleplayer <see cref="GameMode"/> switch line for <c>stdin</c> (ADR-078).</summary>
    public static string FormatGameMode(GameMode mode) => mode == GameMode.Creative ? GameModeCreative : GameModeSurvival;

    /// <summary>Formats a line for <c>stdin</c> that stops or starts the ticks of a local world (ADR-199).</summary>
    public static string FormatPause(bool paused) => paused ? PauseOn : PauseOff;

    /// <summary>Parses a <c>PAUSE 0|1</c> control line if recognized (ADR-199).</summary>
    public static bool TryParsePause(string? rawLine, out bool paused)
    {
        string trimmed = rawLine?.Trim() ?? string.Empty;
        paused = string.Equals(trimmed, PauseOn, StringComparison.OrdinalIgnoreCase);
        return paused || string.Equals(trimmed, PauseOff, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Parses a <c>CHEATS 0|1</c> control line if recognized.</summary>
    public static bool TryParseCheats(string? rawLine, out bool enabled)
    {
        if (string.IsNullOrWhiteSpace(rawLine))
        {
            enabled = false;
            return false;
        }

        string trimmed = rawLine.Trim();
        if (string.Equals(trimmed, CheatsOn, StringComparison.OrdinalIgnoreCase))
        {
            enabled = true;
            return true;
        }

        if (string.Equals(trimmed, CheatsOff, StringComparison.OrdinalIgnoreCase))
        {
            enabled = false;
            return true;
        }

        enabled = false;
        return false;
    }

    /// <summary>Parses a <c>GAMEMODE 0|1</c> control line if recognized (ADR-078).</summary>
    public static bool TryParseGameMode(string? rawLine, out GameMode mode)
    {
        if (string.IsNullOrWhiteSpace(rawLine))
        {
            mode = GameMode.Survival;
            return false;
        }

        string trimmed = rawLine.Trim();
        if (string.Equals(trimmed, GameModeCreative, StringComparison.OrdinalIgnoreCase))
        {
            mode = GameMode.Creative;
            return true;
        }

        if (string.Equals(trimmed, GameModeSurvival, StringComparison.OrdinalIgnoreCase))
        {
            mode = GameMode.Survival;
            return true;
        }

        mode = GameMode.Survival;
        return false;
    }
}
