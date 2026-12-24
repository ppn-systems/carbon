// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Navigation;
using Carbon.AI.Tactics;
using Carbon.Maps.Navigation;
using Carbon.Maps.Topography;
using Carbon.Physics.Shapes;
using Carbon.Primitives.Math;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.AI.Systems;

/// <summary>
/// Allocation-free steering, line-of-sight, clearance checking, patrol waypoint selection, and A* pathing collaborator
/// for <see cref="AiBehaviorSystem"/>.
/// </summary>
internal sealed class AiNavigationSteerer
{
    /// <summary>How near a patrol waypoint counts as reached by an actor that thinks every tick.</summary>
    public const float PatrolArrivalRadius = 4f;

    private const uint ChaseRepathIntervalTicks = 10;
    private const uint ReturnRepathIntervalTicks = 15;
    private const float SurroundEngageRingFactor = 6f;
    private const uint FailedSearchWaitFactor = 2;
    private const float FailedGoalMoveTiles = 4f;

    private readonly GridPathfinder _pathfinder = new();
    private readonly float _tileSize;
    private readonly uint _separationLayerMask;

    public AiNavigationSteerer(float tileSize, uint separationLayerMask = uint.MaxValue)
    {
        _tileSize = tileSize;
        _separationLayerMask = separationLayerMask;
    }

    public bool HasLineOfSight(WorldSimulation world, in AiActorTerrain terrain, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist <= 1e-3f)
        {
            return true;
        }

        if (terrain.IsWaterBound && terrain.EntityGrid is not null)
        {
            // Deep water is solid to the terrain raycast, so a water creature looks along the grids instead: only what
            // blocks both it and a walker (cliffs, props, structures) hides a target. Its water and the shore do not.
            return WaterSight.IsClear(terrain.EntityGrid, terrain.BaseGrid!, from, to, _tileSize);
        }

        Ray2D ray = new(from, delta / dist, dist);
        return !world.Raycast(in ray, out _);
    }

    public bool HasNavigationClearance(WorldSimulation world, in AiActorTerrain terrain, Vector2 from, Vector2 to, float entityRadius)
    {
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist <= 1e-3f)
        {
            return true;
        }

        if (terrain.IsWaterBound && terrain.EntityGrid is not null)
        {
            // A water creature's walls are the tiers it does not live in, which the terrain raycast cannot see.
            return this.HasWaterClearance(in terrain, from, to, dist);
        }

        Vector2 dir = delta / dist;
        Ray2D center = new(from, dir, dist);
        if (world.Raycast(in center, out _))
        {
            return false;
        }

        float shoulder = MathF.Min(MathF.Max(entityRadius * 0.85f, 3f), 9f);
        Vector2 perp = new(-dir.Y * shoulder, dir.X * shoulder);
        Ray2D left = new(from + perp, dir, dist);
        if (world.Raycast(in left, out _))
        {
            return false;
        }

        Ray2D right = new(from - perp, dir, dist);
        return !world.Raycast(in right, out _);
    }

    public Vector2 ComputeChaseDirection(
        WorldSimulation world,
        Entity aiEntity,
        Vector2 pos,
        Vector2 targetPos,
        bool hasClearance,
        in AiActorTerrain terrain,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        ref AiBrainComponent brain,
        in AiTacticsComponent tactics,
        float directDistSq,
        Vector2 directDelta,
        Span<Entity> neighborScratch,
        ref AiPathBudget budget)
    {
        Vector2 desiredDir;
        if (!hasClearance && terrain.EntityGrid is not null)
        {
            PathWaypointBuffer buffer = pathStore.GetOrAdd(aiEntity, static () => new PathWaypointBuffer());
            if (this.IsRepathDue(buffer, targetPos, brain.RepathCooldownTicks))
            {
                this.TryRepath(terrain.EntityGrid, buffer, pos, targetPos, ChaseRepathIntervalTicks, ref brain, ref budget);
            }

            if (buffer.TryGetSteeringDirection(pos, _tileSize, _tileSize * 0.45f, out Vector2 pathDir))
            {
                desiredDir = pathDir;
            }
            else
            {
                desiredDir = directDistSq > 1e-6f ? (directDelta / MathF.Sqrt(directDistSq)) : Vector2.Zero;
            }
        }
        else
        {
            if (pathStore.TryGet(aiEntity, out PathWaypointBuffer? existingPath) && existingPath.HasPath)
            {
                existingPath.Clear();
            }

            desiredDir = directDistSq > 1e-6f ? (directDelta / MathF.Sqrt(directDistSq)) : Vector2.Zero;
            float flankThreshold = brain.AttackRange * 1.6f;
            float surroundEngage = MathF.Max(brain.AttackRange * 2f, tactics.SurroundRadius * SurroundEngageRingFactor);
            if (tactics.SurroundRadius > 0f && hasClearance && directDistSq <= surroundEngage * surroundEngage)
            {
                // Melee packs claim distinct slots on a ring around the target instead of converging on one point.
                Vector2 slot = AiSteering.ComputeSurroundPoint(
                    world,
                    aiEntity,
                    pos,
                    brain.TargetEntity,
                    targetPos,
                    tactics.SurroundRadius,
                    neighborScratch);
                Vector2 toSlot = slot - pos;
                float toSlotSq = toSlot.LengthSquared();
                if (toSlotSq > 1f)
                {
                    desiredDir = toSlot / MathF.Sqrt(toSlotSq);
                }
            }
            else if (hasClearance && directDistSq > flankThreshold * flankThreshold && desiredDir != Vector2.Zero)
            {
                float flankSign = (aiEntity.Id & 1) == 0 ? 1f : -1f;
                Vector2 perp = new(-desiredDir.Y, desiredDir.X);
                desiredDir += perp * (flankSign * 0.20f);
            }
        }

        if (desiredDir == Vector2.Zero)
        {
            return Vector2.Zero;
        }

        Vector2 separation = ComputeCrowdSeparation(world, aiEntity, pos, neighborScratch, _separationLayerMask);
        Vector2 combined = desiredDir + separation;
        float combinedLenSq = combined.LengthSquared();
        return combinedLenSq > 1e-6f ? combined / MathF.Sqrt(combinedLenSq) : desiredDir;
    }

    public Vector2 ComputeReturnDirection(
        WorldSimulation world,
        Entity aiEntity,
        float entityRadius,
        Vector2 pos,
        Vector2 homePos,
        in AiActorTerrain terrain,
        EntityAttachmentStore<PathWaypointBuffer> pathStore,
        ref AiBrainComponent brain,
        float homeDistSq,
        Vector2 toHome,
        ref AiPathBudget budget)
    {
        if (!this.HasNavigationClearance(world, in terrain, pos, homePos, entityRadius) && terrain.EntityGrid is not null)
        {
            PathWaypointBuffer buffer = pathStore.GetOrAdd(aiEntity, static () => new PathWaypointBuffer());
            if (this.IsRepathDue(buffer, homePos, brain.RepathCooldownTicks))
            {
                this.TryRepath(terrain.EntityGrid, buffer, pos, homePos, ReturnRepathIntervalTicks, ref brain, ref budget);
            }

            if (buffer.TryGetSteeringDirection(pos, _tileSize, _tileSize * 0.45f, out Vector2 pathDir))
            {
                return pathDir;
            }
        }
        else if (pathStore.TryGet(aiEntity, out PathWaypointBuffer? existingPath) && existingPath.HasPath)
        {
            existingPath.Clear();
        }

        return homeDistSq > 1e-6f ? (toHome / MathF.Sqrt(homeDistSq)) : Vector2.Zero;
    }

    public bool TryGetPatrolDirection(
        WorldSimulation world,
        Vector2 pos,
        float entityRadius,
        Vector2 destination,
        float arrivalRadius,
        in AiActorTerrain terrain,
        out Vector2 moveDirection)
    {
        Vector2 toDest = destination - pos;
        float distSq = toDest.LengthSquared();
        if (destination == default || distSq <= arrivalRadius * arrivalRadius || !this.HasNavigationClearance(world, in terrain, pos, destination, entityRadius))
        {
            moveDirection = Vector2.Zero;
            return false;
        }

        moveDirection = toDest / MathF.Sqrt(distSq);
        return true;
    }

    public Vector2 SelectPatrolWaypoint(
        WorldSimulation world,
        Entity aiEntity,
        Vector2 pos,
        float entityRadius,
        Vector2 homePosition,
        float patrolRadius,
        in AiActorTerrain terrain,
        ulong tickIndex)
    {
        // Pick a deterministic walkable patrol waypoint inside PatrolRadius around HomePosition.
        Vector2 chosen = homePosition;
        uint baseHash = (uint)(tickIndex * 2654435761UL) ^ (uint)(aiEntity.Id * 73856093);

        for (int attempt = 0; attempt < 6; attempt++)
        {
            uint hash = baseHash ^ (uint)(attempt * 0x9E3779B9U);
            float angle = (hash & 0xFFFF) * (6.2831853f / 65535f);
            float radialFraction = 0.35f + (0.65f * (((hash >> 16) & 0xFFFF) / 65535f));
            Vector2 candidate = homePosition + (new Vector2(DeterministicMath.Cos(angle), DeterministicMath.Sin(angle)) * (patrolRadius * radialFraction));

            int tx = (int)MathF.Floor(candidate.X / _tileSize);
            int ty = (int)MathF.Floor(candidate.Y / _tileSize);
            if (terrain.EntityGrid is not null && !terrain.EntityGrid.IsWalkable(tx, ty))
            {
                continue;
            }

            if (this.HasNavigationClearance(world, in terrain, pos, candidate, entityRadius))
            {
                chosen = candidate;
                break;
            }
        }

        return chosen;
    }

    private void TryRepath(
        ITileWalkabilityGrid grid,
        PathWaypointBuffer buffer,
        Vector2 from,
        Vector2 to,
        uint intervalTicks,
        ref AiBrainComponent brain,
        ref AiPathBudget budget)
    {
        if (budget.SearchesUsed >= budget.MaxSearchesPerTick)
        {
            // Over this tick's CPU budget: keep the previous path (if any) and retry next tick.
            budget.SearchesDeferred++;
            return;
        }

        budget.SearchesUsed++;
        int nodeBudget = Math.Clamp(budget.MaxNodesPerSearch, 1, _pathfinder.MaxNodes);
        _ = buffer.TryComputePath(_pathfinder, grid, from, to, _tileSize, nodeBudget);
        brain = brain with { RepathCooldownTicks = buffer.LastSearchFailed ? intervalTicks * FailedSearchWaitFactor : intervalTicks };
    }

    // A used-up path is replaced at once. A search that found none is not run again until its wait is over, or the
    // goal has moved far enough for the answer to differ; otherwise hopeless chasers eat the whole tick budget.
    private bool IsRepathDue(PathWaypointBuffer buffer, Vector2 goal, uint cooldownTicks)
    {
        if (cooldownTicks == 0)
        {
            return true;
        }

        if (buffer.HasPath)
        {
            return false;
        }

        float moved = _tileSize * FailedGoalMoveTiles;
        return !buffer.LastSearchFailed || Vector2.DistanceSquared(goal, buffer.LastSearchGoal) > moved * moved;
    }

    private static Vector2 ComputeCrowdSeparation(
        WorldSimulation world,
        Entity self,
        Vector2 pos,
        Span<Entity> scratch,
        uint separationLayerMask)
    {
        const float SeparationRadius = 26f;
        world.OverlapCircle(pos, SeparationRadius, scratch, out int neighborCount, separationLayerMask);
        Vector2 push = Vector2.Zero;

        for (int i = 0; i < neighborCount; i++)
        {
            Entity other = scratch[i];
            if (other == self ||
                !world.Entities.IsAlive(other) ||
                !world.Entities.HasTransform(other) ||
                !world.Entities.HasComponent<AiBrainComponent>(other))
            {
                continue;
            }

            Vector2 away = pos - world.Entities.GetTransform(other).Position;
            float distSq = away.LengthSquared();
            if (distSq > 1e-4f && distSq < SeparationRadius * SeparationRadius)
            {
                float dist = MathF.Sqrt(distSq);
                float strength = (SeparationRadius - dist) / SeparationRadius;
                push += away / dist * (strength * 0.65f);
            }
        }

        return push;
    }

    private bool HasWaterClearance(in AiActorTerrain terrain, Vector2 from, Vector2 to, float dist)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / (_tileSize * 0.5f)));
        for (int step = 1; step <= steps; step++)
        {
            Vector2 at = Vector2.Lerp(from, to, step / (float)steps);
            if (!terrain.EntityGrid!.IsWalkable((int)MathF.Floor(at.X / _tileSize), (int)MathF.Floor(at.Y / _tileSize)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Probes one step ahead along <paramref name="velocity"/> and starts a jump if a non-water-bound AI actor is
    /// about to step across a single-level (<c>±1 HeightLevel</c>) cliff transition.
    /// </summary>
    public void TryJumpAcrossCliff(
        WorldSimulation world,
        Entity aiEntity,
        Vector2 pos,
        float entityRadius,
        in AiActorTerrain terrain,
        Vector2 velocity)
    {
        if (terrain.IsWaterBound || terrain.BaseGrid is null || velocity.LengthSquared() < 1f)
        {
            return;
        }

        int curX = (int)MathF.Floor(pos.X / _tileSize);
        int curY = (int)MathF.Floor(pos.Y / _tileSize);
        Vector2 dir = Vector2.Normalize(velocity);
        float southCliffAllowance = dir.Y > 0f ? dir.Y * TopographyRules.CliffFaceHeight : 0f;
        Vector2 probe = pos + (dir * (entityRadius + (_tileSize * 0.45f) + southCliffAllowance));
        int aheadX = (int)MathF.Floor(probe.X / _tileSize);
        int aheadY = (int)MathF.Floor(probe.Y / _tileSize);
        byte curHeight = terrain.BaseGrid.GetSurfaceHeightLevel(pos.X, pos.Y, _tileSize);
        byte aheadHeight = terrain.BaseGrid.GetSurfaceHeightLevel(probe.X, probe.Y, _tileSize);
        if (curHeight == aheadHeight || Math.Abs(curHeight - aheadHeight) > 1)
        {
            return;
        }

        if (curX == aheadX && curY == aheadY)
        {
            // Diagonal chamfer cut-away crossing stays inside the same tile while changing surface height.
            if (!terrain.BaseGrid.IsWalkable(curX, curY))
            {
                return;
            }
        }
        else
        {
            ITileWalkabilityGrid checkGrid = terrain.EntityGrid ?? terrain.BaseGrid;
            if (!checkGrid.CanTraverse(curX, curY, aheadX, aheadY))
            {
                return;
            }
        }

        _ = Carbon.Simulation.ECS.Systems.JumpSystem.TryStartJump(world.Entities, aiEntity);
    }
}
