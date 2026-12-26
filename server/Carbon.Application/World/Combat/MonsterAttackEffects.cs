// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Combat.Attacks;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>
/// What a monster's attack does to a player: a blow lands only where the attacker's sight reaches, and a shot is handed
/// to the damage rule. The damage rule is built after the creatures that strike through this, hence the <see cref="Late{T}"/>.
/// </summary>
internal sealed class MonsterAttackEffects(IWorldPhysics2D terrain, Late<PlayerDamageService> damage) : IAttackEffects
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

        // An aim point the attacker cannot see, or one led into a wall, would hide everybody on the attacker's side
        // of it: the blow then comes from the attacker.
        if (entities.HasTransform(attacker))
        {
            Vector2 from = entities.GetTransform(attacker).Position;
            if (origin != from && (!LineOfSight.IsClear(terrain, from, origin) || this.IsInsideSolid(origin)))
            {
                origin = from;
            }
        }

        return LineOfSight.IsClear(terrain, origin, entities.GetTransform(victim).Position);
    }

    // The sight rule stops short of its end, so a point just inside a wall still looks seen.
    private bool IsInsideSolid(Vector2 point)
    {
        Ray2D probe = new(point, Vector2.UnitX, 0.01f);
        return terrain.RaycastSight(in probe, out _);
    }
}
