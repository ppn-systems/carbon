// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud.Minimap;

/// <summary>Active destination currently tracked by HUD and minimap navigation arrows.</summary>
public readonly record struct MapNavigationTarget(
    float TileX,
    float TileY,
    MapPinIcon Icon,
    string Label,
    bool IsDeathMarker);
