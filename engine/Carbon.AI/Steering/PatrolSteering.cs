// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Systems;
using Carbon.Primitives.Math;

namespace Carbon.AI.Steering;

/// <summary>Where a patroller walks: the way to its waypoint, and the next one.</summary>
internal sealed class PatrolSteering
{
    /// <summary>How near a patrol waypoint counts as reached by an actor that thinks every tick.</summary>
    public const float ArrivalRadius = 4f;

    private const int Attempts = 6;

    private readonly AiSight _sight;
    private readonly float _tileSize;

    public PatrolSteering(AiSight sight, float tileSize)
    {
        _sight = sight;
        _tileSize = tileSize;
    }

    public bool TryGetDirection(in AiStepContext context, Vector2 destination, float arrivalRadius, out Vector2 direction)
    {
        Vector2 toDestination = destination - context.Position;
        float distanceSquared = toDestination.LengthSquared();
        if (destination == default || distanceSquared <= arrivalRadius * arrivalRadius ||
            !_sight.HasNavigationClearance(context.World, in context.Terrain, context.Position, destination, context.EntityRadius))
        {
            direction = Vector2.Zero;
            return false;
        }

        direction = toDestination / MathF.Sqrt(distanceSquared);
        return true;
    }

    /// <summary>Picks a deterministic walkable waypoint within the patrol radius around home; home when none is found.</summary>
    public Vector2 NextWaypoint(in AiStepContext context, Vector2 home, float patrolRadius)
    {
        uint baseHash = (uint)(context.TickIndex * 2654435761UL) ^ (uint)(context.Entity.Id * 73856093);

        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            uint hash = baseHash ^ (uint)(attempt * 0x9E3779B9U);
            float angle = (hash & 0xFFFF) * (6.2831853f / 65535f);
            float radialFraction = 0.35f + (0.65f * (((hash >> 16) & 0xFFFF) / 65535f));
            Vector2 candidate = home + (new Vector2(DeterministicMath.Cos(angle), DeterministicMath.Sin(angle)) * (patrolRadius * radialFraction));

            int tx = (int)MathF.Floor(candidate.X / _tileSize);
            int ty = (int)MathF.Floor(candidate.Y / _tileSize);
            if (context.Terrain.EntityGrid is not null && !context.Terrain.EntityGrid.IsWalkable(tx, ty))
            {
                continue;
            }

            if (_sight.HasNavigationClearance(context.World, in context.Terrain, context.Position, candidate, context.EntityRadius))
            {
                return candidate;
            }
        }

        return home;
    }
}
