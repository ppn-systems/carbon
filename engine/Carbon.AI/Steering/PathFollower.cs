// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Navigation;
using Carbon.AI.Systems;
using Carbon.Maps.Navigation;

namespace Carbon.AI.Steering;

/// <summary>Leads an actor along a tile path, which it searches within the tick's budget.</summary>
internal sealed class PathFollower
{
    private const uint FailedSearchWaitFactor = 2;
    private const float FailedGoalMoveTiles = 4f;
    private const float WaypointArrivalShare = 0.45f;

    private readonly GridPathfinder _pathfinder = new();
    private readonly float _tileSize;

    public PathFollower(float tileSize) => _tileSize = tileSize;

    /// <summary>
    /// Gets the direction to the next waypoint on the way to <paramref name="goal"/>, searching anew every
    /// <paramref name="intervalTicks"/>. Without one the actor steers for itself.
    /// </summary>
    public bool TryFollow(
        in AiStepContext context,
        Vector2 goal,
        uint intervalTicks,
        ref AiBrainComponent brain,
        out Vector2 direction)
    {
        PathWaypointBuffer path = context.Entities.GetAttachmentStore<PathWaypointBuffer>()
            .GetOrAdd(context.Entity, static () => new PathWaypointBuffer());
        if (this.IsRepathDue(path, goal, brain.RepathCooldownTicks))
        {
            this.TryRepath(context.Terrain.EntityGrid!, path, context.Position, goal, intervalTicks, ref brain, ref context.Budget);
        }

        return path.TryGetSteeringDirection(context.Position, _tileSize, _tileSize * WaypointArrivalShare, out direction);
    }

    /// <summary>
    /// Drops a path the actor no longer needs. A buffer without one is left alone, so it keeps the wait after a
    /// failed search.
    /// </summary>
    public static void Drop(in AiStepContext context)
    {
        if (context.Entities.GetAttachmentStore<PathWaypointBuffer>().TryGet(context.Entity, out PathWaypointBuffer? path) && path.HasPath)
        {
            path.Clear();
        }
    }

    private void TryRepath(
        ITileWalkabilityGrid grid,
        PathWaypointBuffer path,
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
        _ = path.TryComputePath(_pathfinder, grid, from, to, _tileSize, nodeBudget);
        brain = brain with { RepathCooldownTicks = path.LastSearchFailed ? intervalTicks * FailedSearchWaitFactor : intervalTicks };
    }

    // A used-up path is replaced at once. A search that found none is not run again until its wait is over, or the
    // goal has moved far enough for the answer to differ; otherwise hopeless chasers eat the whole tick budget.
    private bool IsRepathDue(PathWaypointBuffer path, Vector2 goal, uint cooldownTicks)
    {
        if (cooldownTicks == 0)
        {
            return true;
        }

        if (path.HasPath)
        {
            return false;
        }

        float moved = _tileSize * FailedGoalMoveTiles;
        return !path.LastSearchFailed || Vector2.DistanceSquared(goal, path.LastSearchGoal) > moved * moved;
    }
}
