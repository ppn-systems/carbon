// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Treasure;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Caverns;

/// <summary>A monster on its way out of a great rock.</summary>
/// <param name="DueTick">When it comes.</param>
/// <param name="TileX">The rock's tile.</param>
/// <param name="TileY">The rock's tile.</param>
/// <param name="Quarry">Who broke the rock.</param>
/// <param name="Fallback">What lies there instead if none can come.</param>
internal readonly record struct GreatRockCall(ulong DueTick, int TileX, int TileY, Entity Quarry, GreatRockContent Fallback);
