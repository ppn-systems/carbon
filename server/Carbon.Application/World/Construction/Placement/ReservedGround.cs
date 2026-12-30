// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.WorldBoss;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>Where nobody builds: the event boss's ground, and the ground players arrive on. Call under the world lock.</summary>
internal sealed class ReservedGround(WorldBossGround worldBoss, ArrivalGround arrivals)
{
    public bool IsReserved(int tileX, int tileY, StructureKind type, StructureRotation rotation) =>
        worldBoss.IsHeldLocked(tileX, tileY, type, rotation) || arrivals.IsClosed(tileX, tileY, type, rotation);
}
