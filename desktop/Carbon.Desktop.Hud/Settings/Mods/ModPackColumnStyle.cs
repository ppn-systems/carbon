// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>
/// The measures of a column of packs besides its rows (<see cref="ModPackRowStyle"/>): its header, its scrollbar and the
/// words it says when it holds no pack.
/// </summary>
internal readonly record struct ModPackColumnStyle
{
    public required float HeaderScale { get; init; }

    public required float TrackRight { get; init; }

    public required float TrackInset { get; init; }

    public required float EmptyInset { get; init; }

    public required float EmptyTop { get; init; }

    public required float EmptyHeight { get; init; }

    public required float EmptyScale { get; init; }

    /// <summary>Gets whether the chosen column says it is empty, as the available one always does.</summary>
    public required bool ChosenSaysEmpty { get; init; }

    /// <summary>Gets the column of the full-screen Mods screen.</summary>
    public static ModPackColumnStyle Screen { get; } = new()
    {
        HeaderScale = 0.98f,
        TrackRight = 10f,
        TrackInset = 8f,
        EmptyInset = 18f,
        EmptyTop = 24f,
        EmptyHeight = 60f,
        EmptyScale = 0.90f,
        ChosenSaysEmpty = true,
    };

    /// <summary>Gets the column of the Mods page of the settings window.</summary>
    public static ModPackColumnStyle Window { get; } = new()
    {
        HeaderScale = 0.90f,
        TrackRight = 9f,
        TrackInset = 6f,
        EmptyInset = 16f,
        EmptyTop = 20f,
        EmptyHeight = 52f,
        EmptyScale = 0.82f,
        ChosenSaysEmpty = false,
    };
}
