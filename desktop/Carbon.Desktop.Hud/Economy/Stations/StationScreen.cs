// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.Stations;

/// <summary>A window a station serves, in the order the switch shows them.</summary>
public enum StationScreen : byte
{
    /// <summary>The crafting window.</summary>
    Craft = 0,

    /// <summary>The forge window.</summary>
    Enhance = 1,

    /// <summary>The repair window.</summary>
    Repair = 2,
}
