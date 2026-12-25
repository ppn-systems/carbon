// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Defence;

/// <summary>
/// The blows of a raid (ADR-096 D2, D4): once a second each battle monster strikes the plot structure in its way, or the
/// post beside it. Call under the world lock.
/// </summary>
internal sealed class RaidSiege(
    WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actors, ChunkWorld2D chunkWorld, ConstructionService construction,
    DefenceGrounds grounds, float tileSize)
{
    private const float LeastDamage = 10f;

    /// <summary>One second of blows.</summary>
    public void Strike(DefenceBattle battle)
    {
        for (int i = 0; i < battle.Monsters.Count; i++)
        {
            Entity monster = battle.Monsters[i];
            if (!simulation.Entities.IsAlive(monster) ||
                !simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity) ||
                !actors.TryGetValue(identity.NetworkId, out NpcActorProfile meta))
            {
                continue;
            }

            Vector2 position = simulation.Entities.GetTransform(monster).Position;
            int tileX = (int)MathF.Floor(position.X / tileSize);
            int tileY = (int)MathF.Floor(position.Y / tileSize);
            float damage = MathF.Max(LeastDamage, meta.AttackDamage);
            if (DefencePlots.IsBeside(battle.PostX, battle.PostY, tileX, tileY))
            {
                _ = construction.DamageStructureFromMonster(battle.PostX, battle.PostY, damage);
                continue;
            }

            Vector2 toGoal = this.GoalOf(monster, battle) - position;
            int stepX = Math.Sign(toGoal.X);
            int stepY = Math.Sign(toGoal.Y);
            bool xFirst = MathF.Abs(toGoal.X) >= MathF.Abs(toGoal.Y);
            if (!this.TryStrike(tileX + (xFirst ? stepX : 0), tileY + (xFirst ? 0 : stepY), damage) &&
                !this.TryStrike(tileX + (xFirst ? 0 : stepX), tileY + (xFirst ? stepY : 0), damage))
            {
                _ = this.TryStrike(tileX + stepX, tileY + stepY, damage);
            }
        }
    }

    // Who it chases, else the post it marches on.
    private Vector2 GoalOf(Entity monster, DefenceBattle battle)
    {
        AiBrainComponent brain = simulation.Entities.GetComponent<AiBrainComponent>(monster);
        return brain.State == AiState.Chase && brain.TargetEntity.IsValid && simulation.Entities.IsAlive(brain.TargetEntity) &&
            simulation.Entities.HasTransform(brain.TargetEntity)
                ? simulation.Entities.GetTransform(brain.TargetEntity).Position
                : new Vector2((battle.PostX + 0.5f) * tileSize, (battle.PostY + 0.5f) * tileSize);
    }

    private bool TryStrike(int tileX, int tileY, float damage) =>
        chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) &&
        SiegeRules.MayBeStruck(in tile) &&
        grounds.PlotAt(tileX, tileY) is not null &&
        construction.DamageStructureFromMonster(tileX, tileY, damage) == BuildOutcomeCode.Ok;
}
