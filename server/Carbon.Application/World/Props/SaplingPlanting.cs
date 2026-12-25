// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Props;

/// <summary>Where a sapling may go into the ground, and planting it there (ADR-040 D1).</summary>
internal sealed class SaplingPlanting(PropRegrowthService regrowth, ArrivalGround? arrivals, bool isBuildingForbidden)
{
    /// <summary>Plants from the active hotbar slot; takes the world lock.</summary>
    public OpStatus TryPlantSapling(ulong connectionId, int tileX, int tileY) =>
        isBuildingForbidden || this.IsArrivalGround(tileX, tileY)
            ? OpStatus.Forbidden
            : regrowth.TryPlantSapling(connectionId, tileX, tileY);

    /// <summary>The same for a player who acts inside the tick. Call under the world lock.</summary>
    public OpStatus PlantSapling(PlayerState state, int tileX, int tileY) =>
        this.IsArrivalGround(tileX, tileY)
            ? OpStatus.Forbidden
            : regrowth.PlantSaplingLocked(state, tileX, tileY);

    private bool IsArrivalGround(int tileX, int tileY) =>
        arrivals?.IsClosed(tileX, tileY, StructureKind.None, StructureRotation.North) == true;
}
