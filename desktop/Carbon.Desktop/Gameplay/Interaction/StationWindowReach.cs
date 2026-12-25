// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>How far the player may walk from a station's tile before the window it opened closes.</summary>
internal static class StationWindowReach
{
    // Past the reach that opens the window, so a step at the edge does not shut it.
    private const float CloseSlackTiles = 0.5f;

    /// <summary>Gets whether the player stands close enough to the tile, whatever lies between.</summary>
    internal static bool IsWithin(IWorldSession session, int tileX, int tileY)
    {
        float tile = session.ChunkWorld.TileSize;
        Vector2 me = session.LocalPlayerInterpolatedPosition;
        float reach = StationReach.StructureTiles + CloseSlackTiles;
        return MathF.Abs((me.X / tile) - (tileX + 0.5f)) <= reach && MathF.Abs((me.Y / tile) - (tileY + 0.5f)) <= reach;
    }

    /// <summary>Gets whether the player is close enough to the tile and no wall or closed door is in the way.</summary>
    internal static bool CanStillReach(IWorldSession session, int tileX, int tileY) =>
        IsWithin(session, tileX, tileY) &&
        StationReach.CanReachTile(
            session.ChunkWorld.Buildings,
            session.LocalPlayerInterpolatedPosition,
            session.ChunkWorld.TileSize,
            tileX,
            tileY,
            (int)MathF.Ceiling(StationReach.StructureTiles + CloseSlackTiles));

    /// <summary>Gets whether a window at a thing with a reach of its own stays open: close enough and nothing in the way.</summary>
    internal static bool CanStillReach(IWorldSession session, int tileX, int tileY, ThingReach reach)
    {
        ThingReach open = reach.Widened(CloseSlackTiles);
        return open.Covers(session.LocalPlayerInterpolatedPosition, session.ChunkWorld.TileSize, tileX, tileY) &&
            StationReach.CanReachTile(
                session.ChunkWorld.Buildings,
                session.LocalPlayerInterpolatedPosition,
                session.ChunkWorld.TileSize,
                tileX,
                tileY,
                open.WholeTiles);
    }
}
