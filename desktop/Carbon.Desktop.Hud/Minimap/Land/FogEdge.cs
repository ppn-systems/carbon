// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// Where the unexplored eats into explored land: in from each unexplored neighbour by the <see cref="EdgeWave"/> of that
/// border, round about its corners, with the land's own outer corners rounded by <see cref="CornerRadius"/> tiles. A tile
/// <see cref="Limit"/> tiles or more from the unexplored is never eaten, so two edges of one chunk do not meet; a marked
/// place holds the edge back (<see cref="PlaceClearance"/>).
/// </summary>
internal static class FogEdge
{
    public const int MinDepth = EdgeWave.MinDepth;
    public const int MaxDepth = EdgeWave.MaxDepth;
    public const int CornerRadius = 10;
    public const int Limit = Chunk2D.Size / 2;

    private const int Size = Chunk2D.Size;
    private const int NorthSouth = 101;
    private const int EastWest = 211;

    /// <summary>
    /// Gets whether tile <c>(lx, ly)</c> of chunk <c>(chunkX, chunkY)</c> lies under the unexplored. The tile may be a few
    /// steps outside the chunk.
    /// </summary>
    public static bool IsUnder(
        int lx, int ly, int chunkX, int chunkY, ExploredNeighbours explored, ReadOnlySpan<MapLandmark> places = default)
    {
        if (explored == ExploredNeighbours.All)
        {
            return false;
        }

        int worldX = (chunkX * Size) + lx;
        int worldY = (chunkY * Size) + ly;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (IsMissing(explored, dx, dy) && IsUnderSquare(lx, ly, chunkX, chunkY, dx, dy, explored, places))
                {
                    return true;
                }
            }
        }

        // A tile outside the chunk is never near enough to one of its own outer corners to count.
        return (uint)lx < Size && (uint)ly < Size && !PlaceClearance.Holds(worldX, worldY, places) &&
            IsOffARoundedCorner(lx, ly, chunkX, chunkY, explored);
    }

    // The chunk itself and what lies past its neighbours count as explored.
    private static bool IsMissing(ExploredNeighbours explored, int dx, int dy) =>
        dx is >= -1 and <= 1 && dy is >= -1 and <= 1 && (dx != 0 || dy != 0) && (explored & ExploredNeighbourOrder.At(dx, dy)) == 0;

    // Within the depth of one unexplored neighbour: straight in from its side, round about its corners.
    private static bool IsUnderSquare(
        int lx, int ly, int chunkX, int chunkY, int dx, int dy, ExploredNeighbours explored, ReadOnlySpan<MapLandmark> places)
    {
        // Tiles between this one and the unexplored chunk, along each axis: none where they overlap on it.
        int gapX = Gap(lx, dx * Size);
        int gapY = Gap(ly, dy * Size);
        if (gapX < 0 && gapY < 0)
        {
            return true;
        }

        // Which way the tile lies from the square. Where the square beside it on that side is unexplored too, that one is
        // nearer, and a corner here would only bend the straight edge the two make together.
        int towardX = gapX < 0 ? 0 : lx < dx * Size ? -1 : 1;
        int towardY = gapY < 0 ? 0 : ly < dy * Size ? -1 : 1;
        if ((towardX != 0 && IsMissing(explored, dx + towardX, dy)) || (towardY != 0 && IsMissing(explored, dx, dy + towardY)))
        {
            return false;
        }

        gapX = Math.Max(0, gapX);
        gapY = Math.Max(0, gapY);
        if (gapX >= MaxDepth || gapY >= MaxDepth)
        {
            return false;
        }

        // The border lines of the square that face the tile, and the nearest tile of each, in world tiles.
        int borderX = (chunkX + dx + (towardX > 0 ? 1 : 0)) * Size;
        int borderY = (chunkY + dy + (towardY > 0 ? 1 : 0)) * Size;
        int alongX = Math.Clamp((chunkX * Size) + lx, (chunkX + dx) * Size, ((chunkX + dx) * Size) + Size - 1);
        int alongY = Math.Clamp((chunkY * Size) + ly, (chunkY + dy) * Size, ((chunkY + dy) * Size) + Size - 1);
        int depth = towardX == 0
            ? EdgeWave.Depth(alongX, borderY, NorthSouth)
            : towardY == 0
                ? EdgeWave.Depth(alongY, borderX, EastWest)
                : Between(EdgeWave.Depth(alongX, borderY, NorthSouth), EdgeWave.Depth(alongY, borderX, EastWest), gapX, gapY);
        depth = PlaceClearance.Limit(depth, (chunkX * Size) + lx, (chunkY * Size) + ly, places);
        return (gapX * gapX) + (gapY * gapY) < depth * depth;
    }

    // Round a corner the depth turns from that of one side to that of the other.
    private static int Between(int acrossDepth, int alongDepth, int gapX, int gapY) =>
        gapX + gapY == 0 ? Math.Max(acrossDepth, alongDepth) : ((acrossDepth * gapY) + (alongDepth * gapX)) / (gapX + gapY);

    // Where two sides of the chunk are unexplored the land has an outer corner, which paint does not keep sharp.
    private static bool IsOffARoundedCorner(int lx, int ly, int chunkX, int chunkY, ExploredNeighbours explored)
    {
        for (int sy = -1; sy <= 1; sy += 2)
        {
            for (int sx = -1; sx <= 1; sx += 2)
            {
                if (!IsMissing(explored, sx, 0) || !IsMissing(explored, 0, sy))
                {
                    continue;
                }

                int fromSideX = sx < 0 ? lx : Size - 1 - lx;
                int fromSideY = sy < 0 ? ly : Size - 1 - ly;
                if (fromSideX < 0 || fromSideY < 0 || (fromSideX >= Limit && fromSideY >= Limit))
                {
                    continue;
                }

                // How far inside the two straight edges the tile stands.
                int inX = fromSideX - EdgeWave.Depth((chunkY * Size) + ly, (chunkX + (sx > 0 ? 1 : 0)) * Size, EastWest);
                int inY = fromSideY - EdgeWave.Depth((chunkX * Size) + lx, (chunkY + (sy > 0 ? 1 : 0)) * Size, NorthSouth);
                int shortX = CornerRadius - inX;
                int shortY = CornerRadius - inY;
                if (shortX > 0 && shortY > 0 && (shortX * shortX) + (shortY * shortY) > CornerRadius * CornerRadius)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int Gap(int tile, int chunkStart) =>
        tile < chunkStart ? chunkStart - tile - 1 : tile >= chunkStart + Size ? tile - (chunkStart + Size) : -1;
}
