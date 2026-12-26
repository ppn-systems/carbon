// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Balloons;

/// <summary>The moored balloon of one cell, or none (ADR-187 D10).</summary>
/// <param name="Exists">Whether the cell has a balloon.</param>
/// <param name="TileX">The balloon's world tile X.</param>
/// <param name="TileY">The balloon's world tile Y.</param>
public readonly record struct WildBalloonSite(bool Exists, int TileX, int TileY);
