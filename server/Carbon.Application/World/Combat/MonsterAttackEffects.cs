// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Physics.Obstacles;
using Carbon.Maps.Streaming;
using Carbon.Maps.Navigation;
using System.Numerics;
using Carbon.AI.Navigation;
using Carbon.Application.World.Hosting;
using Carbon.Combat.Attacks;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>
/// What a monster's attack does to a player: a blow lands only where the attacker's sight reaches, and a shot is handed
/// to the damage rule. The damage rule is built after the creatures that strike through this, hence the <see cref="Late{T}"/>.
/// </summary>
internal sealed class MonsterAttackEffects(ChunkWorld2D chunks, Late<PlayerDamageService> damage, float tileSize) : IAttackEffects
{
    /// <inheritdoc/>
    public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float amount) =>
        this.Reaches(world, attacker, victim, origin) && damage.Value.ApplyMonsterHit(attacker, victim, amount);

    /// <inheritdoc/>
    public Entity LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request) =>
        damage.Value.LaunchMonsterProjectile(in request);

    // Walls stop a blow as they stop a player's: nothing is hit through a closed house.
    private bool Reaches(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin)
    {
        EntityRegistry entities = world.Entities;
        if (!entities.HasTransform(victim))
        {
            return false;
        }

        uint mask = entities.HasCollider(attacker) ? entities.GetCollider(attacker).Mask : uint.MaxValue;
        ITileWalkabilityGrid? land = TerrainMask.IsWaterBound(mask) ? chunks.NavGrid : null;
        ITileWalkabilityGrid? water = land?.ForTerrainMask(mask);

        // An aim point the attacker cannot see, or one led into a wall, would hide everybody on the attacker's side
        // of it: the blow then comes from the attacker.
        if (entities.HasTransform(attacker))
        {
            Vector2 from = entities.GetTransform(attacker).Position;
            if (origin != from && (!this.Sees(water, land, from, origin) || (water is null && IsInsideSolid(world, origin))))
            {
                origin = from;
            }
        }

        return this.Sees(water, land, origin, entities.GetTransform(victim).Position);
    }

    // Deep water is solid to the terrain raycast, so a water creature reads the grids, as it does for its sight.
    private bool Sees(ITileWalkabilityGrid? water, ITileWalkabilityGrid? land, Vector2 from, Vector2 to) =>
        water is not null
            ? WaterSight.IsClear(water, land!, from, to, tileSize)
            : CombatService.IsSightClear(chunks, from, to);

    // The sight rule stops short of its end, so a point just inside a wall still looks seen.
    private static bool IsInsideSolid(WorldSimulation world, Vector2 point)
    {
        Ray2D probe = new(point, Vector2.UnitX, 0.01f);
        return world.WorldPhysics?.Raycast(in probe, out _) == true;
    }
}
