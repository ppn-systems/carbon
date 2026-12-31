// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>How far the player may walk from a station's tile before the window it opened closes.</summary>
internal static class StationWindowReach
{
    // Past the reach that opens the window, so a step at the edge does not shut it.
    private const float CloseSlackTiles = 0.5f;

    /// <summary>Gets whether the player stands close enough to the tile, by distance alone.</summary>
    private static bool IsWithin(IWorldTerrainView terrain, int tileX, int tileY)
    {
        float tile = terrain.ChunkWorld.TileSize;
        Vector2 me = terrain.LocalPlayerInterpolatedPosition;
        float reach = InteractionReach.Station.Tiles + CloseSlackTiles;
        return MathF.Abs((me.X / tile) - (tileX + 0.5f)) <= reach && MathF.Abs((me.Y / tile) - (tileY + 0.5f)) <= reach;
    }

    /// <summary>Gets whether the player is close enough to the tile and the hand still reaches it (ADR-174).</summary>
    internal static bool CanStillReach(IWorldTerrainView terrain, int tileX, int tileY) =>
        IsWithin(terrain, tileX, tileY) &&
        terrain.ChunkWorld.Hand.ReachesTile(
            terrain.LocalPlayerInterpolatedPosition, tileX, tileY,
            new ThingReach(MathF.Ceiling(InteractionReach.Station.Tiles + CloseSlackTiles), ReachMeasure.TileSquare));

    /// <summary>Gets whether a window at a thing with a reach of its own stays open: close enough and nothing in the way.</summary>
    internal static bool CanStillReach(IWorldTerrainView terrain, int tileX, int tileY, ThingReach reach) =>
        terrain.ChunkWorld.Hand.ReachesTile(terrain.LocalPlayerInterpolatedPosition, tileX, tileY, reach.Widened(CloseSlackTiles));
}
