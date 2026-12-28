// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>The distances and the time a place moves by.</summary>
/// <param name="RaiseTiles">A player this near raises the garrison.</param>
/// <param name="ViewTiles">A player this near can see the place.</param>
/// <param name="LeaveTiles">With every player farther than this the garrison leaves.</param>
/// <param name="RefillTicks">Ticks after the latest loss before a garrison is whole again.</param>
public readonly record struct OutpostTiming(float RaiseTiles, float ViewTiles, float LeaveTiles, ulong RefillTicks);
