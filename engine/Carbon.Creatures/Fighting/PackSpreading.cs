// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Tactics;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Fighting;

/// <summary>
/// Spreads a melee pack around its target: who is crowded, which place of the ring is free and how to walk there.
/// </summary>
internal sealed class PackSpreading
{
    private const float ProbeDistance = 24f;
    private const float GroundDistance = 12f;
    private const float ArrivalDistance = 4f;
    private const float CrowdRadiusFactor = 2.2f;
    private const int MaxNeighbors = 16;

    private readonly Entity[] _neighbors = new Entity[MaxNeighbors];

    /// <summary>Whether the fighter is one that claims a place around its target.</summary>
    public static bool Surrounds(MonsterBehaviorDefinition behavior) =>
        behavior.Role == MonsterRole.Melee && behavior.SurroundRadius > 0f;

    /// <summary>
    /// The velocity that takes a fighter crowded by a closer or lower id ally to a free place; zero when it is not
    /// crowded, is already there, or terrain and walls leave it no way.
    /// </summary>
    public Vector2 MakeRoom(WorldSimulation world, in Fighter fighter) =>
        this.IsCrowded(world, in fighter) ? this.TowardsPlace(world, in fighter, fighter.Speed, Vector2.Zero) : Vector2.Zero;

    /// <summary>
    /// The velocity at <paramref name="speed"/> towards the fighter's place on the ring; along
    /// <paramref name="otherwise"/> when it is there or cannot get there.
    /// </summary>
    public Vector2 TowardsPlace(WorldSimulation world, in Fighter fighter, float speed, Vector2 otherwise)
    {
        Vector2 place = AiSteering.ComputeSurroundPoint(
            world, fighter.Entity, fighter.Position, fighter.Target, fighter.TargetPosition, fighter.Behavior.SurroundRadius, _neighbors);
        Vector2 toPlace = place - fighter.Position;
        float distanceSquared = toPlace.LengthSquared();
        if (distanceSquared > ArrivalDistance * ArrivalDistance)
        {
            float side = (fighter.Entity.Id & 1) == 0 ? 1f : -1f;
            SteeredBody body = SteeredBody.Of(world.Entities, fighter.Entity, fighter.Position) with { GroundReach = GroundDistance };
            if (OpenDirection.TryFind(world, in body, toPlace / MathF.Sqrt(distanceSquared), ProbeDistance, side, out Vector2 way))
            {
                return way * speed;
            }
        }

        return otherwise == Vector2.Zero ? Vector2.Zero : otherwise * speed;
    }

    private bool IsCrowded(WorldSimulation world, in Fighter fighter)
    {
        EntityRegistry entities = world.Entities;
        Entity self = fighter.Entity;
        float ownDistanceSquared = fighter.Distance * fighter.Distance;
        float radius = entities.HasCollider(self) ? entities.GetCollider(self).Radius : 8f;
        world.Overlaps.Circle(fighter.Position, radius * CrowdRadiusFactor, _neighbors, out int count);
        for (int i = 0; i < count; i++)
        {
            Entity other = _neighbors[i];
            if (other == self ||
                !entities.HasTransform(other) ||
                !entities.TryGetComponent(other, out AiBrainComponent brain) ||
                brain.TargetEntity != fighter.Target)
            {
                continue;
            }

            float otherDistanceSquared = Vector2.DistanceSquared(entities.GetTransform(other).Position, fighter.TargetPosition);
            if (otherDistanceSquared < ownDistanceSquared - 4f ||
                (MathF.Abs(otherDistanceSquared - ownDistanceSquared) <= 4f && other.Id < self.Id))
            {
                return true;
            }
        }

        return false;
    }
}
