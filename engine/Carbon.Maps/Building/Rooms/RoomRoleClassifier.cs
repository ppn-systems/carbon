// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building.Rooms;

/// <summary>
/// Zero-allocation colony-style room role classifier: flood-fills an enclosed interior up to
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
        int tableSize = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(64, requiredQueue * 8));
        int tableMask = tableSize - 1;

        int[] queueX = ArrayPool<int>.Shared.Rent(requiredQueue);
        int[] queueY = ArrayPool<int>.Shared.Rent(requiredQueue);
        long[] keys = ArrayPool<long>.Shared.Rent(tableSize);
        byte[] occupied = ArrayPool<byte>.Shared.Rent(tableSize);

        try
        {
            occupied.AsSpan(0, tableSize).Clear();

            RoomFlood flood = new()
            {
                Grid = grid,
                Keys = keys,
                Occupied = occupied,
                TableMask = tableMask,
                QueueX = queueX,
                QueueY = queueY,
                MaxRoomTiles = maxRoomTiles,
            };
            int head = 0;
            _ = TryMarkVisited(tileX, tileY, keys, occupied, tableMask);
            queueX[flood.Tail] = tileX;
            queueY[flood.Tail] = tileY;
            flood.Tail++;

            int area = 0;
            int bedCount = 0;
            int stationCount = 0;
            int stoveCount = 0;
            int storageCount = 0;
            int floorCount = 0;

            while (head < flood.Tail)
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

                    if (structure.Type == StructureKind.WoodBed)
                    {
                        bedCount++;
                    }
                    else if (structure.Type is StructureKind.Workbench or StructureKind.ForgeAnvil or StructureKind.Furnace or StructureKind.AlchemyBench)
                    {
                        stationCount++;
                    }
                    else if (structure.Type is StructureKind.Stove or StructureKind.CookingPot)
                    {
                        stoveCount++;
                    }
                    else if (structure.Type is StructureKind.WoodChest or StructureKind.WoodShelf)
                    {
                        storageCount++;
                    }
                }

                if (!flood.TryEnqueue(cx, cy - 1) ||
                    !flood.TryEnqueue(cx + 1, cy) ||
                    !flood.TryEnqueue(cx, cy + 1) ||
                    !flood.TryEnqueue(cx - 1, cy))
                {
                    return default;
                }
            }

            // Priority order evaluates most specific functional roles first:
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

    private static bool TryMarkVisited(int x, int y, long[] keys, byte[] occupied, int mask)
    {
        long packed = TileKey.Pack(x, y);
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

    // The fill of one classification: its grid, its rented buffers and how many tiles it has queued.
    private struct RoomFlood
    {
        public BuildingGrid Grid;
        public long[] Keys;
        public byte[] Occupied;
        public int TableMask;
        public int[] QueueX;
        public int[] QueueY;
        public int MaxRoomTiles;
        public int Tail;

        public bool TryEnqueue(int nx, int ny)
        {
            if (!TryMarkVisited(nx, ny, Keys, Occupied, TableMask))
            {
                return true;
            }

            if (Grid.IsRoomBoundaryAt(nx, ny))
            {
                return true;
            }

            if (Tail > MaxRoomTiles)
            {
                return false;
            }

            QueueX[Tail] = nx;
            QueueY[Tail] = ny;
            Tail++;
            return true;
        }
    }
}
