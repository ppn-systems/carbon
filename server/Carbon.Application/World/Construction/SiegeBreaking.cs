// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World.Actors;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>A chasing monster breaks the solid piece that stands between it and what it chases. Call under the world lock.</summary>
internal sealed class SiegeBreaking(WorldSimulation simulation, BuildingGrid buildings, StructureStrikes strikes, float tileSize)
{
    private const float LeastDamage = 10f;

    public void Break(NpcActorProfile monster, Entity entity, Vector2 position)
    {
        if (monster.IsBattleMonster ||
            !simulation.Entities.TryGetComponent(entity, out AiBrainComponent brain) ||
            brain.State != AiState.Chase ||
            !brain.TargetEntity.IsValid ||
            !simulation.Entities.HasTransform(brain.TargetEntity))
        {
            return;
        }

        Vector2 delta = simulation.Entities.GetTransform(brain.TargetEntity).Position - position;
        int stepX = MathF.Abs(delta.X) >= MathF.Abs(delta.Y) ? Math.Sign(delta.X) : 0;
        int stepY = MathF.Abs(delta.Y) > MathF.Abs(delta.X) ? Math.Sign(delta.Y) : 0;
        if (stepX == 0 && stepY == 0)
        {
            return;
        }

        float invTile = 1f / tileSize;
        int x = (int)MathF.Floor(position.X * invTile) + stepX;
        int y = (int)MathF.Floor(position.Y * invTile) + stepY;
        if (buildings.TryGetStructure(x, y, out StructureTile standing) &&
            standing.IsSolid &&
            standing.Category != StructureCategory.Door)
        {
            _ = strikes.ByMonster(x, y, MathF.Max(LeastDamage, monster.AttackDamage));
        }
    }
}
