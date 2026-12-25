// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Navigation;
using Carbon.AI.Systems;
using Carbon.Physics.Shapes;
using Carbon.Simulation.World;

namespace Carbon.AI.Steering;

/// <summary>What an actor sees from where it stands: whether a target shows, and whether the way to it is wide enough.</summary>
internal sealed class AiSight
{
    private readonly float _tileSize;

    public AiSight(float tileSize) => _tileSize = tileSize;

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
        return world.WorldPhysics?.Raycast(in ray, out _) != true;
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
        if (world.WorldPhysics?.Raycast(in center, out _) == true)
        {
            return false;
        }

        float shoulder = MathF.Min(MathF.Max(entityRadius * 0.85f, 3f), 9f);
        Vector2 perp = new(-dir.Y * shoulder, dir.X * shoulder);
        Ray2D left = new(from + perp, dir, dist);
        if (world.WorldPhysics?.Raycast(in left, out _) == true)
        {
            return false;
        }

        Ray2D right = new(from - perp, dir, dist);
        return world.WorldPhysics?.Raycast(in right, out _) != true;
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
}
