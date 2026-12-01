// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Zero-allocation RimWorld-style room role classifier: flood-fills an enclosed interior up to
/// <see cref="RoomDetector.DefaultMaxRoomTiles"/> using pooled scratch buffers and infers
/// <see cref="RoomRole"/> from the intact stations and furniture inside (ADR-046 D4).
/// </summary>
public static class RoomRoleClassifier
{
    /// <summary>
    /// Classifies the enclosed room containing (<paramref name="tileX"/>, <paramref name="tileY"/>),
    /// or inspects the room adjacent to a station/bed tile when (<paramref name="tileX"/>, <paramref name="tileY"/>)
    /// is itself a non-boundary tile.
    /// </summary>
    public static RoomStats Classify(
        BuildingGrid grid,
        int tileX,
        int tileY,
        int maxRoomTiles = RoomDetector.DefaultMaxRoomTiles)
    {
        ArgumentNullException.ThrowIfNull(grid);

        if (maxRoomTiles < 1 || grid.IsRoomBoundaryAt(tileX, tileY))
        {
            return default;
        }

        int requiredQueue = maxRoomTiles + 2;
        int tableSize = NextPowerOfTwo(requiredQueue * 8);
        int tableMask = tableSize - 1;

        int[] queueX = ArrayPool<int>.Shared.Rent(requiredQueue);
        int[] queueY = ArrayPool<int>.Shared.Rent(requiredQueue);
        long[] keys = ArrayPool<long>.Shared.Rent(tableSize);
        byte[] occupied = ArrayPool<byte>.Shared.Rent(tableSize);

        try
        {
            occupied.AsSpan(0, tableSize).Clear();

            int head = 0;
            int tail = 0;
            _ = TryMarkVisited(tileX, tileY, keys, occupied, tableMask);
            queueX[tail] = tileX;
            queueY[tail] = tileY;
            tail++;

            int area = 0;
            int bedCount = 0;
            int stationCount = 0;
            int stoveCount = 0;
            int storageCount = 0;
            int floorCount = 0;

            while (head < tail)
            {
                int cx = queueX[head];
                int cy = queueY[head];
                head++;
                area++;

                if (area > maxRoomTiles)
                {
                    return default;
                }

                if (grid.TryGetStructure(cx, cy, out StructureTile structure) && structure.IsOccupied && !structure.IsDestroyed)
                {
                    if (structure.Category == StructureCategory.Floor)
                    {
                        floorCount++;
                    }

                    if (structure.Type == StructureType.WoodBed)
                    {
                        bedCount++;
                    }
                    else if (structure.Type is StructureType.Workbench or StructureType.ForgeAnvil or StructureType.Furnace)
                    {
                        stationCount++;
                    }
                    else if (structure.Type == StructureType.Stove)
                    {
                        stoveCount++;
                    }
                    else if (structure.Type is StructureType.WoodChest or StructureType.WoodShelf)
                    {
                        storageCount++;
                    }
                }

                if (!TryEnqueue(cx, cy - 1, grid, keys, occupied, tableMask, queueX, queueY, ref tail, maxRoomTiles) ||
                    !TryEnqueue(cx + 1, cy, grid, keys, occupied, tableMask, queueX, queueY, ref tail, maxRoomTiles) ||
                    !TryEnqueue(cx, cy + 1, grid, keys, occupied, tableMask, queueX, queueY, ref tail, maxRoomTiles) ||
                    !TryEnqueue(cx - 1, cy, grid, keys, occupied, tableMask, queueX, queueY, ref tail, maxRoomTiles))
                {
                    return default;
                }
            }

            // Priority order mirrors RimWorld's most impact-specific roles first:
            // Workshop -> Kitchen -> Bedroom -> Storeroom.
            RoomRole role = RoomRole.None;
            if (stationCount > 0)
            {
                role = RoomRole.Workshop;
            }
            else if (stoveCount > 0)
            {
                role = RoomRole.Kitchen;
            }
            else if (bedCount > 0)
            {
                role = RoomRole.Bedroom;
            }
            else if (storageCount >= 2)
            {
                role = RoomRole.Storeroom;
            }

            return new RoomStats(
                IsEnclosed: true,
                AreaTiles: area,
                Role: role,
                BedCount: bedCount,
                StationCount: stationCount,
                StoveCount: stoveCount,
                StorageCount: storageCount,
                FloorCount: floorCount);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(queueX);
            ArrayPool<int>.Shared.Return(queueY);
            ArrayPool<long>.Shared.Return(keys);
            ArrayPool<byte>.Shared.Return(occupied);
        }
    }

    private static bool TryEnqueue(
        int nx,
        int ny,
        BuildingGrid grid,
        long[] keys,
        byte[] occupied,
        int tableMask,
        int[] queueX,
        int[] queueY,
        ref int tail,
        int maxRoomTiles)
    {
        if (!TryMarkVisited(nx, ny, keys, occupied, tableMask))
        {
            return true;
        }

        if (grid.IsRoomBoundaryAt(nx, ny))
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

    private static bool TryMarkVisited(int x, int y, long[] keys, byte[] occupied, int mask)
    {
        long packed = ((long)x << 32) | (uint)y;
        int slot = ((x * 73856093) ^ (y * 19349663)) & mask;

        while (true)
        {
            if (occupied[slot] == 0)
            {
                occupied[slot] = 1;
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

    private static int NextPowerOfTwo(int value)
    {
        int capacity = 64;
        while (capacity < value)
        {
            capacity <<= 1;
        }

        return capacity;
    }
}
