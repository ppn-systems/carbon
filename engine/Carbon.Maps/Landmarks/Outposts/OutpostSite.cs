// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>The outpost of one cell, or none (ADR-205 D2). The tile is the banner's.</summary>
/// <param name="Exists">Whether the cell has an outpost.</param>
/// <param name="TileX">The banner's world tile X.</param>
/// <param name="TileY">The banner's world tile Y.</param>
/// <param name="Kind">What holds it.</param>
/// <param name="Variant">Which layout of the kind.</param>
/// <param name="Orientation">Quarter turns in bits 0-1, mirrored in bit 2.</param>
public readonly record struct OutpostSite(bool Exists, int TileX, int TileY, OutpostKind Kind, byte Variant, byte Orientation);
