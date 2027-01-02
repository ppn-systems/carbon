// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Where the ways cut the ring of a great temple. Each way that meets it leaves one opening, from the first tile of the
/// ring it crosses to the last, with a pillar on the wall tile at each side. Reading it allocates nothing.
/// </summary>
internal static class GreatTempleGates
{
    /// <summary>The narrowest opening in tiles: one tile between two solids would be a slot, not a gate.</summary>
    private const int Narrowest = 2;

    /// <summary>What stands on a tile of the ring.</summary>
    public enum RingTile : byte
    {
        Wall = 0,
        Gone = 1,
        Pillar = 2,
    }

    /// <summary>
    /// Says what stands on each tile of a ring, given in order round the middle.
    /// </summary>
    /// <returns>The index of the middle tile of the first opening, or -1 where no way meets the ring.</returns>
    public static int Lay(in UnderworldCell cell, int middleX, int middleY, ReadOnlySpan<RuinPiece> ring, Span<RingTile> tiles)
    {
        tiles.Clear();
        Span<(int First, int Length)> openings = stackalloc (int, int)[cell.Ways.Length];
        Span<bool> crossed = stackalloc bool[ring.Length];
        int found = 0;
        foreach (UnderworldWay way in cell.Ways)
        {
            for (int i = 0; i < ring.Length; i++)
            {
                Vector2 place = new(middleX + ring[i].X + 0.5f, middleY + ring[i].Y + 0.5f);
                crossed[i] = way.Passes(place, UnderworldGround.WayHalfWidth);
            }

            if (TrySpan(crossed, out int first, out int length))
            {
                length = Math.Max(length, Narrowest);
                openings[found++] = (first, length);
                for (int i = 0; i < length; i++)
                {
                    tiles[(first + i) % ring.Length] = RingTile.Gone;
                }
            }
        }

        // Only once every opening is cut: two ways that share one leave it one pair.
        for (int i = 0; i < found; i++)
        {
            (int first, int length) = openings[i];
            Raise(tiles, (first + ring.Length - 1) % ring.Length);
            Raise(tiles, (first + length) % ring.Length);
        }

        return found > 0 ? (openings[0].First + (openings[0].Length / 2)) % ring.Length : -1;
    }

    private static void Raise(Span<RingTile> tiles, int index)
    {
        if (tiles[index] == RingTile.Wall)
        {
            tiles[index] = RingTile.Pillar;
        }
    }

    // The shortest run of the ring that holds every crossed tile: all of it but the longest stretch that holds none.
    private static bool TrySpan(ReadOnlySpan<bool> crossed, out int first, out int length)
    {
        int count = crossed.Length;
        int longest = 0;
        int after = -1;
        int clear = 0;
        for (int i = 0; i < 2 * count; i++)
        {
            if (!crossed[i % count])
            {
                clear++;
                continue;
            }

            if (i >= count && clear >= longest)
            {
                longest = clear;
                after = i % count;
            }

            clear = 0;
        }

        first = after;
        length = count - longest;
        return after >= 0;
    }
}
