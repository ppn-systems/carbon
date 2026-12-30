// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Projectiles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Projectiles;

/// <summary>Which body lies first on the way of a shot's step.</summary>
internal sealed class ShotPath(WorldSimulation simulation, float entityRadius)
{
    /// <summary>Whether the body lies on the path and earlier along it than the best so far, which it then becomes.</summary>
    public bool IsNearer(Entity body, Vector2 segmentStart, Vector2 segmentEnd, ref float nearest)
    {
        float reach = entityRadius + 5f;
        if (!simulation.Entities.HasTransform(body) ||
            ProjectileService.DistancePointToSegmentSq(
                simulation.Entities.GetTransform(body).Position, segmentStart, segmentEnd, out float along) > reach * reach ||
            along >= nearest)
        {
            return false;
        }

        nearest = along;
        return true;
    }
}
