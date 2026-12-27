// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>The place a tile lies in.</summary>
/// <param name="Place">Which kind of place.</param>
/// <param name="Room">The number of a rift room from 1; 0 elsewhere.</param>
/// <param name="Mine">The kind of mine of a cave or a crypt; <see cref="MineKind.Stone"/> elsewhere.</param>
internal readonly record struct UndergroundSpot(UndergroundPlace Place, int Room, MineKind Mine = MineKind.Stone);
