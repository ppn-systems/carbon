// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>Active destination currently tracked by HUD and minimap navigation arrows.</summary>
/// <param name="TileX">Tile X.</param>
/// <param name="TileY">Tile Y.</param>
/// <param name="Icon">Marker icon.</param>
/// <param name="Label">Name shown.</param>
/// <param name="IsDeathMarker">Whether it is the place of the last death.</param>
/// <param name="SecondsLeft">Countdown of the dropped loot; 0 when there is none.</param>
/// <param name="OtherWorldId">The world it is in when that is not this one; no arrow points at it.</param>
public readonly record struct MapNavigationTarget(
    float TileX,
    float TileY,
    MapPinIconKind Icon,
    string Label,
    bool IsDeathMarker,
    int SecondsLeft = 0,
    string? OtherWorldId = null);
