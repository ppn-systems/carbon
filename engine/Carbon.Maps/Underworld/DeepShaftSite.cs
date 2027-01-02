// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Underworld;

/// <summary>
/// The way down of one cell (ADR-227 D1, D2): the tile of the mine's shaft, which is the tile of the ascent below it. It is
/// all that is kept of a cell's mine.
/// </summary>
/// <param name="Exists">Whether the cell has a mine, and with it a shaft.</param>
/// <param name="TileX">World tile X.</param>
/// <param name="TileY">World tile Y.</param>
internal readonly record struct DeepShaftSite(bool Exists, int TileX, int TileY);
