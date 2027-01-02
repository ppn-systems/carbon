// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Caverns.Hidden;

/// <summary>
/// Whether a hidden chamber is still closed (ADR-228 D11), read from its wall: closed while every tile of the wall stands.
/// Breaking one is kept as any broken stone is, so a chamber stays open. Allocates nothing.
/// </summary>
public static class HiddenChambers
{
    /// <summary>
    /// Gets whether the chamber's wall still stands. A wall whose chunk is not there is read from what was recorded of it: a
    /// broken tile of it is down, and otherwise it counts as standing.
    /// </summary>
    public static bool IsClosed(ChunkWorld2D world, HiddenChamberSite site)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(site);
        foreach ((int x, int y) in site.Wall)
        {
            bool down = world.Chunks.TryGet(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out _)
                ? !world.Props.TryPeekPropAt(x, y, out MapProp prop) || prop.Type != MapPropKind.CrackedWall || prop.Destructibility.IsDestroyed
                : IsRecordedBroken(world, x, y);
            if (down)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsRecordedBroken(ChunkWorld2D world, int x, int y) =>
        world.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta) &&
        delta!.Props.PropStates.TryGetValue(
            ChunkDelta.ToLocalIndex(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y)), out PropDestructibility state) &&
        state.IsDestroyed;

    /// <summary>
    /// Gets whether a tile lies behind a wall that still stands, so that no map, radar or picture of the world shows what is
    /// there. Always <see langword="false"/> where nothing lies under the ground.
    /// </summary>
    public static bool Hides(ChunkWorld2D world, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.Generator is not ICavernPocketSites sites)
        {
            return false;
        }

        HiddenChamberSite? site = sites.HiddenChamberOf(
            DeterministicMath.FloorDiv(tileX, sites.PocketStride), DeterministicMath.FloorDiv(tileY, sites.PocketStride));
        return site is not null && site.Contains(tileX, tileY) && IsClosed(world, site);
    }

    /// <summary>Gets whether a point of the world lies on a hidden tile (see <see cref="Hides"/>).</summary>
    public static bool HidesPoint(ChunkWorld2D world, System.Numerics.Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(world);
        (int x, int y) = TileSpace.TileOf(position, world.TileSize);
        return Hides(world, x, y);
    }
}
