// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;

namespace Carbon.AI.Steering;

/// <summary>
/// Per-entity collision mask and walkability grids captured on the stack for a single AI update step.
/// </summary>
internal readonly record struct AiActorTerrain(
    uint Mask,
    ITileWalkabilityGrid? EntityGrid,
    ITileWalkabilityGrid? BaseGrid)
{
    public static AiActorTerrain Resolve(EntityRegistry entities, Entity aiEntity, ITileWalkabilityGrid? baseGrid)
    {
        uint mask = entities.HasCollider(aiEntity) ? entities.GetCollider(aiEntity).Mask : uint.MaxValue;
        uint navMask = TerrainMask.IsWaterBound(mask) ? mask : (mask & ~TerrainMask.Grounded);
        return new AiActorTerrain(mask, baseGrid?.ForTerrainMask(navMask), baseGrid);
    }

    public bool IsWaterBound => TerrainMask.IsWaterBound(this.Mask);
}
