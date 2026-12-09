// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>A permanently discovered landmark recorded when the player explores its chunk.</summary>
public readonly record struct MapLandmark(int TileX, int TileY, PointOfInterestKind Type);
