// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>The height levels beside a tile that decide its ledge.</summary>
internal readonly record struct LedgeHeights(byte North, byte TwoNorth, byte West, byte TwoWest, byte South, byte East);
