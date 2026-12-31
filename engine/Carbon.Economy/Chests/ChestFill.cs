// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Chests;

/// <summary>One filling of one chest: where it stands and when it is filled, which its roll is derived from.</summary>
/// <param name="TileX">World tile X of the chest.</param>
/// <param name="TileY">World tile Y of the chest.</param>
/// <param name="Tick">Server tick, which picks the roll key.</param>
/// <param name="FilledAtUnixMs">Fill time, so that two fills of one chest differ (ADR-126 D4).</param>
public readonly record struct ChestFill(int TileX, int TileY, ulong Tick, long FilledAtUnixMs);
