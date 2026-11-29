// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Rendering.Hud.Minimap;

/// <summary>A permanently discovered landmark recorded when the player explores its chunk.</summary>
public readonly record struct MapPoiRecord(int TileX, int TileY, PointOfInterestType Type);
