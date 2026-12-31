// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Caverns;

/// <summary>The spots of a pocket already taken, which the furniture keeps clear of. Tiles are counted from its corner.</summary>
/// <param name="Hall">The boss and chest of the grand hall, when the mine has one.</param>
/// <param name="Caches">The miner's caches.</param>
/// <param name="Motherlode">The motherlode, when the mine has one.</param>
internal readonly record struct CavernReservedSpots(GrandHallSites? Hall, (int X, int Y)[] Caches, (int X, int Y)? Motherlode);
