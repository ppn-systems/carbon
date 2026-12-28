// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Caverns;

/// <summary>A pack that has been told and has not come out yet (ADR-194 D9).</summary>
internal readonly record struct MotherlodeCall(ulong DueTick, int TileX, int TileY, int Size, Entity Quarry);
