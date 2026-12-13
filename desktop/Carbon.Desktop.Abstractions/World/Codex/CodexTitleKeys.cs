// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Codex;

/// <summary>
/// Localization key mapping for the 12 unlockable Codex titles (ADR-079).
/// Explicit literal <see langword="switch"/> expressions keep static localization audits accurate.
/// </summary>
public static class CodexTitleKeys
{
    /// <summary>Highest valid Codex title ID.</summary>
    public const ushort MaxTitleId = 12;

    /// <summary>Returns the localization key for the display name of <paramref name="titleId"/>.</summary>
    public static string GetNameKey(ushort titleId) =>
        titleId switch
        {
            1 => "codex.title.1.name",
            2 => "codex.title.2.name",
            3 => "codex.title.3.name",
            4 => "codex.title.4.name",
            5 => "codex.title.5.name",
            6 => "codex.title.6.name",
            7 => "codex.title.7.name",
            8 => "codex.title.8.name",
            9 => "codex.title.9.name",
            10 => "codex.title.10.name",
            11 => "codex.title.11.name",
            12 => "codex.title.12.name",
            _ => string.Empty,
        };

    /// <summary>Returns the localization key for the unlock requirement of <paramref name="titleId"/>.</summary>
    public static string GetRequirementKey(ushort titleId) =>
        titleId switch
        {
            1 => "codex.title.1.requirement",
            2 => "codex.title.2.requirement",
            3 => "codex.title.3.requirement",
            4 => "codex.title.4.requirement",
            5 => "codex.title.5.requirement",
            6 => "codex.title.6.requirement",
            7 => "codex.title.7.requirement",
            8 => "codex.title.8.requirement",
            9 => "codex.title.9.requirement",
            10 => "codex.title.10.requirement",
            11 => "codex.title.11.requirement",
            12 => "codex.title.12.requirement",
            _ => string.Empty,
        };
}
