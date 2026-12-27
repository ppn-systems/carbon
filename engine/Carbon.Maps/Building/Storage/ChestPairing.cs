// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Storage;

/// <summary>
/// Deterministic, zero-allocation pairing for adjacent <see cref="StructureKind.WoodChest"/> tiles (Minecraft rules:
/// orthogonal pairs merge into 54-slot double chests; horizontal pairs take precedence over vertical pairs so runs,
/// L-shapes, and 2×2 grids stay symmetric from either half without ever chaining 3 chests).
/// </summary>
public static class ChestPairing
{
    private const int MaxRunScan = 64;

    /// <summary>Resolves whether the chest at (<paramref name="tileX"/>, <paramref name="tileY"/>) pairs with an orthogonal neighbor.</summary>
    /// <param name="buildings">Placed world structures.</param>
    /// <param name="tileX">Queried chest tile X.</param>
    /// <param name="tileY">Queried chest tile Y.</param>
    /// <param name="ownerOf">Optional ownership lookup; when supplied, only chests with matching owner ids can pair.</param>
    public static ChestPair Resolve(BuildingGrid buildings, int tileX, int tileY, Func<int, int, ulong>? ownerOf = null)
    {
        ArgumentNullException.ThrowIfNull(buildings);

        if (!IsLiveChest(buildings, tileX, tileY))
        {
            return new ChestPair(tileX, tileY, tileX, tileY, false, ChestHalfKind.Standalone);
        }

        ulong expectedOwner = ownerOf is not null ? ownerOf(tileX, tileY) : 0UL;
        if (TryResolveHorizontal(buildings, tileX, tileY, expectedOwner, ownerOf, out int leftX, out int rightX))
        {
            ChestHalfKind half = tileX == leftX ? ChestHalfKind.HorizontalLeft : ChestHalfKind.HorizontalRight;
            return new ChestPair(leftX, tileY, rightX, tileY, true, half);
        }

        if (TryResolveVertical(buildings, tileX, tileY, expectedOwner, ownerOf, out int topY, out int bottomY))
        {
            ChestHalfKind half = tileY == topY ? ChestHalfKind.VerticalTop : ChestHalfKind.VerticalBottom;
            return new ChestPair(tileX, topY, tileX, bottomY, true, half);
        }

        return new ChestPair(tileX, tileY, tileX, tileY, false, ChestHalfKind.Standalone);
    }

    private static bool TryResolveHorizontal(
        BuildingGrid buildings,
        int tileX,
        int tileY,
        ulong expectedOwner,
        Func<int, int, ulong>? ownerOf,
        out int leftX,
        out int rightX)
    {
        if (!IsMatchingChest(buildings, tileX, tileY, expectedOwner, ownerOf))
        {
            leftX = tileX;
            rightX = tileX;
            return false;
        }

        int xStart = tileX;
        int steps = 0;
        while (steps < MaxRunScan && IsMatchingChest(buildings, xStart - 1, tileY, expectedOwner, ownerOf))
        {
            xStart--;
            steps++;
        }

        int offset = tileX - xStart;
        if ((offset & 1) == 0)
        {
            if (IsMatchingChest(buildings, tileX + 1, tileY, expectedOwner, ownerOf))
            {
                leftX = tileX;
                rightX = tileX + 1;
                return true;
            }

            leftX = tileX;
            rightX = tileX;
            return false;
        }

        leftX = tileX - 1;
        rightX = tileX;
        return true;
    }

    private static bool TryResolveVertical(
        BuildingGrid buildings,
        int tileX,
        int tileY,
        ulong expectedOwner,
        Func<int, int, ulong>? ownerOf,
        out int topY,
        out int bottomY)
    {
        int yStart = tileY;
        int steps = 0;
        while (steps < MaxRunScan && IsVerticalCandidate(buildings, tileX, yStart - 1, expectedOwner, ownerOf))
        {
            yStart--;
            steps++;
        }

        int offset = tileY - yStart;
        if ((offset & 1) == 0)
        {
            if (IsVerticalCandidate(buildings, tileX, tileY + 1, expectedOwner, ownerOf))
            {
                topY = tileY;
                bottomY = tileY + 1;
                return true;
            }

            topY = tileY;
            bottomY = tileY;
            return false;
        }

        topY = tileY - 1;
        bottomY = tileY;
        return true;
    }

    private static bool IsVerticalCandidate(
        BuildingGrid buildings,
        int tileX,
        int tileY,
        ulong expectedOwner,
        Func<int, int, ulong>? ownerOf) =>
        IsMatchingChest(buildings, tileX, tileY, expectedOwner, ownerOf) &&
        !TryResolveHorizontal(buildings, tileX, tileY, expectedOwner, ownerOf, out _, out _);

    private static bool IsMatchingChest(
        BuildingGrid buildings,
        int tileX,
        int tileY,
        ulong expectedOwner,
        Func<int, int, ulong>? ownerOf) =>
        IsLiveChest(buildings, tileX, tileY) &&
        (ownerOf is null || ownerOf(tileX, tileY) == expectedOwner);

    private static bool IsLiveChest(BuildingGrid buildings, int tileX, int tileY) =>
        buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
        structure.Type == StructureKind.WoodChest &&
        !structure.IsDestroyed;
}
