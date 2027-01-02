// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Landmarks;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The one place where a way passes from a cell into its neighbour (ADR-227 D5), hashed from the border itself, so that
/// both cells find it without asking each other. It lies on the line between two rows or columns of tiles.
/// </summary>
internal static class UnderworldGate
{
    /// <summary>How near a corner of the cells a gate may lie, in tiles.</summary>
    public const int CornerClear = 64;

    private const int Size = CaveEntranceResolver.CellSize;
    private const int Span = Size - (2 * CornerClear);
    private const ulong WestSalt = 0x7D3A1F9C5E284B61UL;
    private const ulong NorthSalt = 0x1B6E9D42F8C3A570UL;

    /// <summary>The gate in the west border of a cell, which is the east border of the cell before it.</summary>
    public static Vector2 West(ulong seed, int cellX, int cellY) =>
        new(cellX * Size, (cellY * Size) + Along(seed ^ WestSalt, cellX, cellY));

    /// <summary>The gate in the north border of a cell, which is the south border of the cell above it.</summary>
    public static Vector2 North(ulong seed, int cellX, int cellY) =>
        new((cellX * Size) + Along(seed ^ NorthSalt, cellX, cellY), cellY * Size);

    private static float Along(ulong seed, int cellX, int cellY) =>
        CornerClear + (int)(SpatialHash.Hash(seed, cellX, cellY) % Span) + 0.5f;
}
