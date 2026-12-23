// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// How close a player must be to use a crafting station, shared by the server's checks and the client's predictions so
/// they agree (audit DUP-3): a built station counts within <see cref="StructureTiles"/> tiles of the player's tile, an
/// NPC artisan within <see cref="NpcPx"/> world units.
/// </summary>
public static class StationReach
{
    /// <summary>Tiles from the player's tile, on either axis, at which a built station (anvil, workbench, stove) counts.</summary>
    public const int StructureTiles = 5;

    /// <summary>World units from the player at which a station NPC (forge artisan, shrine keeper) counts.</summary>
    public const float NpcPx = 175f;

    /// <summary>Tiles within which a mailbox serves (ADR-110 D1).</summary>
    public const int MailboxTiles = 3;

    /// <summary>
    /// Returns whether (<paramref name="tileX"/>, <paramref name="tileY"/>) holds an intact room perimeter barrier (wall or door).
    /// </summary>
    public static bool IsRoomBarrier(IReadOnlyBuildingGrid grid, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(grid);
        return grid.TryGetStructure(tileX, tileY, out StructureTile st) &&
               !st.IsDestroyed &&
               (st.Category is StructureCategory.Wall or StructureCategory.Door);
    }

    /// <summary>
    /// Returns whether a player at <paramref name="playerPos"/> can reach tile (<paramref name="targetTileX"/>,
    /// <paramref name="targetTileY"/>) within <paramref name="reachTiles"/> tiles without crossing walls or closed/unentered doorways.
    /// </summary>
    public static bool CanReachTile(
        IReadOnlyBuildingGrid grid,
        Vector2 playerPos,
        float tileSize,
        int targetTileX,
        int targetTileY,
        int reachTiles = StructureTiles,
        bool allowTargetBarrier = false)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (tileSize <= 0f || reachTiles < 0)
        {
            return false;
        }

        int ptx = (int)MathF.Floor(playerPos.X / tileSize);
        int pty = (int)MathF.Floor(playerPos.Y / tileSize);
        if (Math.Abs(ptx - targetTileX) > reachTiles || Math.Abs(pty - targetTileY) > reachTiles)
        {
            return false;
        }

        if (ptx == targetTileX && pty == targetTileY)
        {
            return allowTargetBarrier || !IsRoomBarrier(grid, targetTileX, targetTileY);
        }

        if (!HasOrthogonalPath(grid, ptx, pty, targetTileX, targetTileY, reachTiles, allowTargetBarrier))
        {
            return false;
        }

        Vector2 targetCenter = new((targetTileX + 0.5f) * tileSize, (targetTileY + 0.5f) * tileSize);
        return HasLineOfSightWorld(grid, playerPos, targetCenter, tileSize, targetTileX, targetTileY, allowTargetBarrier);
    }

    /// <summary>
    /// Returns whether a player at <paramref name="playerPos"/> can reach <paramref name="targetPos"/> within
    /// <paramref name="maxRadiusPx"/> without crossing walls or doorways.
    /// </summary>
    public static bool CanReachPosition(
        IReadOnlyBuildingGrid grid,
        Vector2 playerPos,
        Vector2 targetPos,
        float tileSize,
        float maxRadiusPx)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (tileSize <= 0f || Vector2.DistanceSquared(playerPos, targetPos) > maxRadiusPx * maxRadiusPx)
        {
            return false;
        }

        int ptx = (int)MathF.Floor(playerPos.X / tileSize);
        int pty = (int)MathF.Floor(playerPos.Y / tileSize);
        int tx = (int)MathF.Floor(targetPos.X / tileSize);
        int ty = (int)MathF.Floor(targetPos.Y / tileSize);
        if (ptx == tx && pty == ty)
        {
            return !IsRoomBarrier(grid, tx, ty);
        }

        int reachTiles = Math.Clamp((int)MathF.Ceiling(maxRadiusPx / tileSize) + 1, 1, 12);
        return HasOrthogonalPath(grid, ptx, pty, tx, ty, reachTiles, allowTargetBarrier: false) &&
               HasLineOfSightWorld(grid, playerPos, targetPos, tileSize, tx, ty, allowTargetBarrier: false);
    }

    /// <summary>
    /// Returns whether an intact structure of type <paramref name="first"/> or <paramref name="second"/> stands within
    /// <paramref name="reachTiles"/> tiles of the tile under <paramref name="worldPos"/> with unobstructed reachability.
    /// </summary>
    /// <param name="grid">The building grid to search.</param>
    /// <param name="worldPos">The player's position in world units.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="first">A station type that counts.</param>
    /// <param name="second">Another station type that counts (pass <paramref name="first"/> again for one type).</param>
    /// <param name="reachTiles">Tiles on either axis; <see cref="StructureTiles"/> for crafting.</param>
    public static bool IsNearStructure(IReadOnlyBuildingGrid grid, Vector2 worldPos, float tileSize, StructureKind first, StructureKind second, int reachTiles)
    {
        ArgumentNullException.ThrowIfNull(grid);
        int ptx = (int)MathF.Floor(worldPos.X / tileSize);
        int pty = (int)MathF.Floor(worldPos.Y / tileSize);
        for (int dy = -reachTiles; dy <= reachTiles; dy++)
        {
            for (int dx = -reachTiles; dx <= reachTiles; dx++)
            {
                int wx = ptx + dx;
                int wy = pty + dy;
                if (grid.TryGetStructure(wx, wy, out StructureTile st) &&
                    (st.Type == first || st.Type == second) &&
                    !st.IsDestroyed &&
                    CanReachTile(grid, worldPos, tileSize, wx, wy, reachTiles))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasOrthogonalPath(
        IReadOnlyBuildingGrid grid,
        int startX,
        int startY,
        int targetX,
        int targetY,
        int reachTiles,
        bool allowTargetBarrier)
    {
        int boundedReach = Math.Clamp(reachTiles, 0, 12);
        int side = (boundedReach * 2) + 1;
        Span<ulong> visited = stackalloc ulong[10];
        Span<short> queue = stackalloc short[625];

        int head = 0;
        int tail = 0;
        short startIndex = (short)((boundedReach * side) + boundedReach);
        visited[startIndex >> 6] |= 1UL << (startIndex & 63);
        queue[tail++] = startIndex;

        while (head < tail)
        {
            short current = queue[head++];
            int ox = (current % side) - boundedReach;
            int oy = (current / side) - boundedReach;

            for (int dir = 0; dir < 4; dir++)
            {
                int nx = dir switch { 0 => ox + 1, 1 => ox - 1, _ => ox };
                int ny = dir switch { 2 => oy + 1, 3 => oy - 1, _ => oy };
                if (nx < -boundedReach || nx > boundedReach || ny < -boundedReach || ny > boundedReach)
                {
                    continue;
                }

                short nextIndex = (short)(((ny + boundedReach) * side) + nx + boundedReach);
                int word = nextIndex >> 6;
                ulong bit = 1UL << (nextIndex & 63);
                if ((visited[word] & bit) != 0)
                {
                    continue;
                }

                visited[word] |= bit;
                int wx = startX + nx;
                int wy = startY + ny;
                if (wx == targetX && wy == targetY)
                {
                    return allowTargetBarrier || !IsRoomBarrier(grid, wx, wy);
                }

                if (!IsRoomBarrier(grid, wx, wy))
                {
                    queue[tail++] = nextIndex;
                }
            }
        }

        return false;
    }

    private static bool HasLineOfSightWorld(
        IReadOnlyBuildingGrid grid,
        Vector2 fromWorld,
        Vector2 toWorld,
        float tileSize,
        int targetTileX,
        int targetTileY,
        bool allowTargetBarrier)
    {
        int cx = (int)MathF.Floor(fromWorld.X / tileSize);
        int cy = (int)MathF.Floor(fromWorld.Y / tileSize);
        if (cx == targetTileX && cy == targetTileY)
        {
            return allowTargetBarrier || !IsSightBlocked(grid, cx, cy, startIsDoor: false);
        }

        bool startIsDoor = grid.TryGetStructure(cx, cy, out StructureTile startSt) &&
                           !startSt.IsDestroyed &&
                           startSt.Category == StructureCategory.Door;
        float invTile = 1f / tileSize;
        float fx = fromWorld.X * invTile;
        float fy = fromWorld.Y * invTile;
        float rdx = (toWorld.X - fromWorld.X) * invTile;
        float rdy = (toWorld.Y - fromWorld.Y) * invTile;
        int stepX = rdx > 0f ? 1 : (rdx < 0f ? -1 : 0);
        int stepY = rdy > 0f ? 1 : (rdy < 0f ? -1 : 0);
        float tDeltaX = stepX != 0 ? MathF.Abs(1f / rdx) : float.PositiveInfinity;
        float tDeltaY = stepY != 0 ? MathF.Abs(1f / rdy) : float.PositiveInfinity;
        float tMaxX = stepX > 0 ? (cx + 1f - fx) * tDeltaX : stepX < 0 ? (fx - cx) * tDeltaX : float.PositiveInfinity;
        float tMaxY = stepY > 0 ? (cy + 1f - fy) * tDeltaY : stepY < 0 ? (fy - cy) * tDeltaY : float.PositiveInfinity;

        int maxSteps = Math.Abs(targetTileX - cx) + Math.Abs(targetTileY - cy) + 4;
        for (int s = 0; s < maxSteps; s++)
        {
            if (cx == targetTileX && cy == targetTileY)
            {
                return true;
            }

            if (MathF.Abs(tMaxX - tMaxY) <= 1e-5f && stepX != 0 && stepY != 0)
            {
                if (IsSightBlocked(grid, cx + stepX, cy, startIsDoor) && IsSightBlocked(grid, cx, cy + stepY, startIsDoor))
                {
                    return false;
                }

                cx += stepX;
                cy += stepY;
                tMaxX += tDeltaX;
                tMaxY += tDeltaY;
            }
            else if (tMaxX < tMaxY)
            {
                cx += stepX;
                tMaxX += tDeltaX;
            }
            else
            {
                cy += stepY;
                tMaxY += tDeltaY;
            }

            if (cx == targetTileX && cy == targetTileY)
            {
                return allowTargetBarrier || !IsSightBlocked(grid, cx, cy, startIsDoor);
            }

            if (IsSightBlocked(grid, cx, cy, startIsDoor))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSightBlocked(IReadOnlyBuildingGrid grid, int tileX, int tileY, bool startIsDoor)
    {
        if (!grid.TryGetStructure(tileX, tileY, out StructureTile st) || st.IsDestroyed)
        {
            return false;
        }

        if (st.Category == StructureCategory.Wall)
        {
            return true;
        }

        return st.Category == StructureCategory.Door && !(startIsDoor && st.DoorState != DoorState.Closed);
    }
}
