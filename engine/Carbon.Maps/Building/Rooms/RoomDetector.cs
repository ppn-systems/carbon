// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building.Rooms;

/// <summary>
/// Stateless domain service for detecting enclosed indoor rooms and roof coverage spans.
/// Employs bounded flood-fill to identify rooms and Chebyshev roof support radii (6-tile rule).
/// </summary>
public static class RoomDetector
{
    /// <summary>
    /// Default maximum tile threshold for a sealed indoor room before considering it outdoor open terrain.
    /// </summary>
    public const int DefaultMaxRoomTiles = 300;

    /// <summary>
    /// Default maximum distance a constructed wall or pillar can support overhead roof tiles.
    /// </summary>
    public const int DefaultMaxRoofSpan = 6;

    /// <summary>
    /// How far a roof support changes the picture: the roofed state of a tile looks <see cref="DefaultMaxRoofSpan"/> for
    /// one, and a wall beside a roofed tile is roofed with it.
    /// </summary>
    public const int RoofTintReach = DefaultMaxRoofSpan + 1;

    /// <summary>
    /// Evaluates whether an interior tile is within the roof support radius of at least one supporting wall or pillar.
    /// By default, roofs can extend up to 6 tiles away from any support pillar or wall.
    /// </summary>
    /// <param name="tileX">Horizontal tile coordinate.</param>
    /// <param name="tileY">Vertical tile coordinate.</param>
    /// <param name="isRoofSupport">Predicate evaluating whether a tile is a roof-supporting wall or pillar.</param>
    /// <param name="maxRoofSpan">Maximum distance in tiles.</param>
    /// <returns>True if supported by a nearby wall/pillar; otherwise false.</returns>
    public static bool IsTileRoofed(
        int tileX,
        int tileY,
        Func<int, int, bool> isRoofSupport,
        int maxRoofSpan = DefaultMaxRoofSpan)
    {
        ArgumentNullException.ThrowIfNull(isRoofSupport);

        for (int dy = -maxRoofSpan; dy <= maxRoofSpan; dy++)
        {
            for (int dx = -maxRoofSpan; dx <= maxRoofSpan; dx++)
            {
                if (isRoofSupport(tileX + dx, tileY + dy))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [ThreadStatic]
    private static EnclosureScratch? s_enclosureScratch;

    /// <summary>
    /// Zero-allocation check determining whether an interior starting tile is part of a bounded enclosed room.
    /// Uses reusable thread-local BFS queue and stamped open-addressing visited table.
    /// </summary>
    /// <param name="startTileX">Starting horizontal tile coordinate.</param>
    /// <param name="startTileY">Starting vertical tile coordinate.</param>
    /// <param name="isWallOrDoor">Predicate evaluating whether a tile is a room boundary wall or door.</param>
    /// <param name="maxRoomTiles">Maximum interior tile limit before declaring the region outdoors.</param>
    /// <returns><c>true</c> if the interior tile is enclosed within <paramref name="maxRoomTiles"/>; otherwise <c>false</c>.</returns>
    public static bool IsTileEnclosed(
        int startTileX,
        int startTileY,
        Func<int, int, bool> isWallOrDoor,
        int maxRoomTiles = DefaultMaxRoomTiles)
    {
        ArgumentNullException.ThrowIfNull(isWallOrDoor);

        if (maxRoomTiles <= 0 || isWallOrDoor(startTileX, startTileY))
        {
            return false;
        }

        EnclosureScratch scratch = s_enclosureScratch ??= new EnclosureScratch();
        scratch.Prepare(maxRoomTiles);

        int stamp = scratch.Stamp;
        long[] keys = scratch.TableKeys;
        int[] stamps = scratch.TableStamps;
        int[] queueX = scratch.QueueX;
        int[] queueY = scratch.QueueY;
        int tableMask = keys.Length - 1;

        int head = 0;
        int tail = 0;
        int roomCount = 0;

        _ = TryMarkVisited(startTileX, startTileY, keys, stamps, tableMask, stamp);
        queueX[tail] = startTileX;
        queueY[tail] = startTileY;
        tail++;

        while (head < tail)
        {
            int cx = queueX[head];
            int cy = queueY[head];
            head++;
            roomCount++;

            if (roomCount > maxRoomTiles)
            {
                return false;
            }

            if (!TryEnqueueNeighborZeroAlloc(cx, cy - 1, isWallOrDoor, keys, stamps, tableMask, stamp, queueX, queueY, ref tail, maxRoomTiles) ||
                !TryEnqueueNeighborZeroAlloc(cx + 1, cy, isWallOrDoor, keys, stamps, tableMask, stamp, queueX, queueY, ref tail, maxRoomTiles) ||
                !TryEnqueueNeighborZeroAlloc(cx, cy + 1, isWallOrDoor, keys, stamps, tableMask, stamp, queueX, queueY, ref tail, maxRoomTiles) ||
                !TryEnqueueNeighborZeroAlloc(cx - 1, cy, isWallOrDoor, keys, stamps, tableMask, stamp, queueX, queueY, ref tail, maxRoomTiles))
            {
                return false;
            }
        }

        scratch.Count = tail;
        return true;
    }

    /// <summary>
    /// Appends the interior tiles of the enclosed room that holds the starting tile (<see cref="IsTileEnclosed"/>).
    /// Appends nothing when the start is a boundary or lies outdoors.
    /// </summary>
    /// <param name="startTileX">Starting horizontal tile coordinate.</param>
    /// <param name="startTileY">Starting vertical tile coordinate.</param>
    /// <param name="isWallOrDoor">Predicate evaluating whether a tile is a room boundary wall or door.</param>
    /// <param name="tiles">Receives the room's tiles.</param>
    public static void CollectRoom(int startTileX, int startTileY, Func<int, int, bool> isWallOrDoor, List<(int X, int Y)> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (!IsTileEnclosed(startTileX, startTileY, isWallOrDoor))
        {
            return;
        }

        // A successful fill leaves every tile of the room in the queue.
        EnclosureScratch scratch = s_enclosureScratch!;
        for (int i = 0; i < scratch.Count; i++)
        {
            tiles.Add((scratch.QueueX[i], scratch.QueueY[i]));
        }
    }

    /// <summary>
    /// Zero-allocation check whether the tiles reachable from the start are a closed area of at most
    /// <paramref name="maxTiles"/>, where <paramref name="boundary"/> judges every step between two neighbours. It is the
    /// fill of <see cref="IsTileEnclosed"/> for a boundary that depends on the side a tile is entered from.
    /// </summary>
    /// <typeparam name="TBoundary">The boundary rule, a struct so that nothing is boxed.</typeparam>
    /// <param name="startTileX">Starting horizontal tile coordinate.</param>
    /// <param name="startTileY">Starting vertical tile coordinate.</param>
    /// <param name="boundary">Judges the steps; it keeps what it learned on the way.</param>
    /// <param name="maxTiles">Maximum tiles of a closed area.</param>
    /// <returns><c>false</c> when the area is larger or has a way out.</returns>
    public static bool IsAreaClosed<TBoundary>(int startTileX, int startTileY, ref TBoundary boundary, int maxTiles = DefaultMaxRoomTiles)
        where TBoundary : struct, IAreaBoundary
    {
        if (maxTiles <= 0)
        {
            return false;
        }

        EnclosureScratch scratch = s_enclosureScratch ??= new EnclosureScratch();
        scratch.Prepare(maxTiles);
        int stamp = scratch.Stamp;
        long[] keys = scratch.TableKeys;
        int[] stamps = scratch.TableStamps;
        int[] queueX = scratch.QueueX;
        int[] queueY = scratch.QueueY;
        int tableMask = keys.Length - 1;

        _ = TryMarkVisited(startTileX, startTileY, keys, stamps, tableMask, stamp);
        queueX[0] = startTileX;
        queueY[0] = startTileY;
        int tail = 1;

        for (int head = 0; head < tail; head++)
        {
            int cx = queueX[head];
            int cy = queueY[head];
            for (int side = 0; side < 4; side++)
            {
                int nx = cx + (side == 1 ? 1 : side == 3 ? -1 : 0);
                int ny = cy + (side == 0 ? -1 : side == 2 ? 1 : 0);
                AreaStep step = boundary.Judge(cx, cy, nx, ny);
                if (step == AreaStep.WayOut)
                {
                    return false;
                }

                if (step == AreaStep.Closed || !TryMarkVisited(nx, ny, keys, stamps, tableMask, stamp))
                {
                    continue;
                }

                if (tail >= maxTiles)
                {
                    return false;
                }

                queueX[tail] = nx;
                queueY[tail] = ny;
                tail++;
            }
        }

        scratch.Count = tail;
        return true;
    }

    private static bool TryEnqueueNeighborZeroAlloc(
        int nx,
        int ny,
        Func<int, int, bool> isWallOrDoor,
        long[] keys,
        int[] stamps,
        int tableMask,
        int stamp,
        int[] queueX,
        int[] queueY,
        ref int tail,
        int maxRoomTiles)
    {
        if (!TryMarkVisited(nx, ny, keys, stamps, tableMask, stamp))
        {
            return true;
        }

        if (isWallOrDoor(nx, ny))
        {
            return true;
        }

        if (tail > maxRoomTiles)
        {
            return false;
        }

        queueX[tail] = nx;
        queueY[tail] = ny;
        tail++;
        return true;
    }

    private static bool TryMarkVisited(int x, int y, long[] keys, int[] stamps, int mask, int stamp)
    {
        long packed = TileKey.Pack(x, y);
        int slot = ((x * 73856093) ^ (y * 19349663)) & mask;

        while (true)
        {
            if (stamps[slot] != stamp)
            {
                stamps[slot] = stamp;
                keys[slot] = packed;
                return true;
            }

            if (keys[slot] == packed)
            {
                return false;
            }

            slot = (slot + 1) & mask;
        }
    }

    private sealed class EnclosureScratch
    {
        public int[] QueueX = [];
        public int[] QueueY = [];
        public long[] TableKeys = [];
        public int[] TableStamps = [];
        public int Stamp;
        public int Count;

        public void Prepare(int maxRoomTiles)
        {
            int requiredQueue = maxRoomTiles + 2;
            if (this.QueueX.Length < requiredQueue)
            {
                this.QueueX = new int[requiredQueue];
                this.QueueY = new int[requiredQueue];
            }

            int requiredTable = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(64, (maxRoomTiles + 2) * 8));
            if (this.TableKeys.Length < requiredTable)
            {
                this.TableKeys = new long[requiredTable];
                this.TableStamps = new int[requiredTable];
                this.Stamp = 0;
            }

            if (this.Stamp == int.MaxValue)
            {
                Array.Clear(this.TableStamps);
                this.Stamp = 1;
            }
            else
            {
                this.Stamp++;
            }
        }
    }
}
