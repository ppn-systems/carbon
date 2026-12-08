// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Common;

/// <summary>
/// Single source of truth for line-based stdin control commands sent from the singleplayer desktop launcher
/// to the local host sidecar process (ADR-064 / ADR-065).
/// </summary>
public static class SidecarControlCommand
{
    private const string CheatsOn = "CHEATS 1";
    private const string CheatsOff = "CHEATS 0";

    /// <summary>Formats a live Allow Cheats state toggle line for <c>stdin</c>.</summary>
    public static string FormatCheats(bool enabled) => enabled ? CheatsOn : CheatsOff;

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
}
