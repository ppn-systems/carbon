// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>Active destination currently tracked by HUD and minimap navigation arrows.</summary>
public readonly record struct MapNavigationTarget(
    float TileX,
    float TileY,
    MapPinIconKind Icon,
    string Label,
    bool IsDeathMarker);
