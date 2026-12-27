// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>The place a tile lies in.</summary>
/// <param name="Place">Which kind of place.</param>
/// <param name="Room">The number of a rift room from 1; 0 elsewhere.</param>
internal readonly record struct UndergroundSpot(UndergroundPlace Place, int Room);
