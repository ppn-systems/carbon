// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Systems;
using Carbon.Maps.Navigation;
using Carbon.Maps.Topography;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.AI.Steering;

/// <summary>Takes a single cliff in a jump.</summary>
internal sealed class CliffJump
{
    private readonly float _tileSize;

    public CliffJump(float tileSize) => _tileSize = tileSize;

    /// <summary>
    /// Probes one step ahead along <paramref name="velocity"/> and starts a jump if a non-water-bound actor is about to
    /// step across a single-level (<c>±1 HeightLevel</c>) cliff.
    /// </summary>
    public void TryStart(in AiStepContext context, Vector2 velocity)
    {
        ref readonly AiActorTerrain terrain = ref context.Terrain;
        if (terrain.IsWaterBound || terrain.BaseGrid is null || velocity.LengthSquared() < 1f)
        {
            return;
        }

        Vector2 position = context.Position;
        int curX = (int)MathF.Floor(position.X / _tileSize);
        int curY = (int)MathF.Floor(position.Y / _tileSize);
        Vector2 dir = Vector2.Normalize(velocity);
        float southCliffAllowance = dir.Y > 0f ? dir.Y * TopographyRules.CliffFaceHeight : 0f;
        Vector2 probe = position + (dir * (context.EntityRadius + (_tileSize * 0.45f) + southCliffAllowance));
        int aheadX = (int)MathF.Floor(probe.X / _tileSize);
        int aheadY = (int)MathF.Floor(probe.Y / _tileSize);
        byte curHeight = terrain.BaseGrid.GetSurfaceHeightLevel(position.X, position.Y, _tileSize);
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

        _ = JumpSystem.TryStartJump(context.World.Entities, context.Entity);
    }
}
