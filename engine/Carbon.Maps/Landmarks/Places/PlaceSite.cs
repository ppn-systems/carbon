// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Places;

/// <summary>The place of one cell, or none (ADR-212 D1). The tile is the one a visitor stands on to enter.</summary>
/// <param name="Exists">Whether the cell has a place.</param>
/// <param name="TileX">World tile X.</param>
/// <param name="TileY">World tile Y.</param>
/// <param name="Variant">Which layout of the kind.</param>
public readonly record struct PlaceSite(bool Exists, int TileX, int TileY, byte Variant);
