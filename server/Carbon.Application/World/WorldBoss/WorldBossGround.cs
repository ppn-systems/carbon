// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.WorldBoss;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.WorldBoss;

/// <summary>The ground the event boss keeps free of building. Call under the world lock.</summary>
internal sealed class WorldBossGround(WorldBossFight fight, StructureCatalog structures, WorldTables tables, float tileSize)
{
    // From the announcement until the end nothing is built around the spot, so the boss cannot be walled in (ADR-102 D7).
    public bool IsHeldLocked(int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        if (fight.Phase is not (WorldBossPhase.Announced or WorldBossPhase.Active) || tables.WorldBoss is not { } table)
        {
            return false;
        }

        (int width, int height) = structures.TryGet(type, out StructureDefinition def) ? def.GetFootprint(rotation) : (1, 1);
        int spotX = (int)MathF.Floor(fight.Spot.X / tileSize);
        int spotY = (int)MathF.Floor(fight.Spot.Y / tileSize);
        int nearestX = Math.Clamp(spotX, tileX, tileX + width - 1);
        int nearestY = Math.Clamp(spotY, tileY, tileY + height - 1);
        return WorldBossRules.IsInClearance(table.Settings, nearestX - spotX, nearestY - spotY);
    }
}
