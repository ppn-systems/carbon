// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.WorldBoss;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction;

/// <summary>Where nobody builds: the event boss's ground, and the ground players arrive on. Call under the world lock.</summary>
internal sealed class ReservedGround(WorldBossService worldBoss, ArrivalGround? arrivals)
{
    public bool IsReserved(int tileX, int tileY, StructureKind type, StructureRotation rotation) =>
        worldBoss.IsGroundHeldLocked(tileX, tileY, type, rotation) || arrivals?.IsClosed(tileX, tileY, type, rotation) == true;
}
