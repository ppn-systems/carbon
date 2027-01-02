// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Where the ways cut the ring of a great temple. Each way that meets it leaves one opening, from the first tile of the
/// ring it crosses to the last, with a pillar on the wall tile at each side. Reading it allocates nothing.
/// </summary>
internal static class GreatTempleGates
{
    /// <summary>The narrowest opening in tiles: one tile between two solids would be a slot, not a gate.</summary>
    private const int Narrowest = 2;

    // A great temple's walls are one ring: each layout's, both ways round, in order. Never written once built.
    private static readonly RuinPiece[][] s_rings = Rings();

    /// <summary>What stands on a tile of the ring.</summary>
    public enum RingTile : byte
    {
        Wall = 0,
        Gone = 1,
        Pillar = 2,
    }

    /// <summary>
    /// Gets the walls of a great temple's layout in the order they are met going once round the middle: neighbours here are
    /// neighbours in the ring.
    /// </summary>
    public static ReadOnlySpan<RuinPiece> Ring(byte variant, bool mirrored) =>
        s_rings[(2 * (variant % RuinLayouts.CountOf(PlaceKind.GreatTemple))) + (mirrored ? 1 : 0)];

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

    // Whole numbers throughout, so client and server order a ring alike.
    private static RuinPiece[][] Rings()
    {
        RuinPiece[][] rings = new RuinPiece[2 * RuinLayouts.CountOf(PlaceKind.GreatTemple)][];
        for (int i = 0; i < rings.Length; i++)
        {
            RuinPiece[] pieces = RuinLayouts.Of(PlaceKind.GreatTemple, (byte)(i / 2)).Pieces(i % 2 == 1).ToArray();
            rings[i] = Array.FindAll(pieces, static piece => piece.Kind == StructureKind.RuinedWall);
            Array.Sort(rings[i], static (a, b) =>
            {
                int half = LowerHalf(a).CompareTo(LowerHalf(b));
                if (half != 0)
                {
                    return half;
                }

                int turn = (a.Y * b.X) - (a.X * b.Y);
                return turn != 0 ? turn : ((a.X * a.X) + (a.Y * a.Y)).CompareTo((b.X * b.X) + (b.Y * b.Y));
            });
        }

        return rings;
    }

    // Whether a piece is met in the second half of the turn, which starts due east.
    private static bool LowerHalf(RuinPiece piece) => piece.Y < 0 || (piece.Y == 0 && piece.X < 0);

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
