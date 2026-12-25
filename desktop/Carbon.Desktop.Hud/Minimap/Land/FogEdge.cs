// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// The ragged edge the unexplored eats into explored land: <see cref="MinDepth"/> to <see cref="MaxDepth"/> tiles in blocks
/// of two or three, corners included. The depth follows the world place along a chunk border, so two chunks meet without a
/// step.
/// </summary>
internal static class FogEdge
{
    public const int MinDepth = 2;
    public const int MaxDepth = 6;

    private const int Size = Chunk2D.Size;
    private const int NorthSouthSalt = 11;
    private const int EastWestSalt = 23;

    /// <summary>
    /// Gets whether tile <c>(lx, ly)</c> of chunk <c>(chunkX, chunkY)</c> lies under the unexplored. The tile may be one
    /// step outside the chunk.
    /// </summary>
    public static bool IsUnder(int lx, int ly, int chunkX, int chunkY, ExploredNeighbours explored)
    {
        if (explored == ExploredNeighbours.All)
        {
            return false;
        }

        int bit = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                if ((explored & (ExploredNeighbours)(1 << bit++)) != 0)
                {
                    continue;
                }

                // Tiles between this one and the unexplored chunk, along each axis: -1 when they overlap on it.
                int gapX = Gap(lx, dx * Size);
                int gapY = Gap(ly, dy * Size);
                if (gapX < 0 && gapY < 0)
                {
                    return true;
                }

                // The border lines the unexplored chunk comes over, in world tiles.
                int borderX = (chunkX + (dx > 0 ? 1 : 0)) * Size;
                int borderY = (chunkY + (dy > 0 ? 1 : 0)) * Size;
                bool under = gapX < 0
                    ? gapY < Depth((chunkX * Size) + lx, borderY, NorthSouthSalt)
                    : gapY < 0
                        ? gapX < Depth((chunkY * Size) + ly, borderX, EastWestSalt)
                        : gapX < Depth(borderY, borderX, EastWestSalt) && gapY < Depth(borderX, borderY, NorthSouthSalt);
                if (under)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int Gap(int tile, int chunkStart) =>
        tile < chunkStart ? chunkStart - tile - 1 : tile >= chunkStart + Size ? tile - (chunkStart + Size) : -1;

    // Blocks of two and three tiles take turns along a border, each with its own depth.
    private static int Depth(int along, int border, int salt)
    {
        int group = (int)Math.Floor(along / 5.0);
        int block = (group * 2) + (along - (group * 5) >= 2 ? 1 : 0);
        return MinDepth + (int)(TileHash.At(block, border, salt) % (MaxDepth - MinDepth + 1));
    }
}
