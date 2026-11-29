// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud.Minimap;

/// <summary>Player-selectable marker icon shown on the World Map and Minimap.</summary>
public enum MapPinIcon : byte
{
    /// <summary>Target / flag waypoint.</summary>
    Target = 0,

    /// <summary>Home / base camp.</summary>
    Home = 1,

    /// <summary>Danger / boss / threat zone.</summary>
    Danger = 2,

    /// <summary>Treasure / resource vein.</summary>
    Treasure = 3,

    /// <summary>Star / landmark highlight.</summary>
    Star = 4,
}
