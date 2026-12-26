// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Which of the <see cref="Count"/> names a village has, the same on every machine (ADR-152 D1). The number follows from the
/// world's seed and the site of the village's centre: <c>a * (sx + 41 * sy) + b</c> modulo 48. Because <c>a</c> shares no
/// divisor with 48, two villages have one number only when their sites differ by a lattice step of at least 7 by 1, which is
/// more than 2,000 tiles. It is no gameplay roll (ADR-026).
/// </summary>
public static class VillageNaming
{
    /// <summary>How many names each land has.</summary>
    public const int Count = 48;

    // Sites are told apart along a row by 1 and between rows by 41 steps, which is coprime with 48 as well.
    private const int RowStep = 41;
    private const ulong Salt = 0x7C3A9D15E2B84F61UL;

    /// <summary>Gets the number, 0 to 47, of the village whose centre is on a world tile.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="centreTileX">World tile X of the centre.</param>
    /// <param name="centreTileY">World tile Y of the centre.</param>
    public static int Number(ulong seed, int centreTileX, int centreTileY)
    {
        int siteX = DeterministicMath.FloorDiv(centreTileX, PointOfInterestResolver.SiteSize);
        int siteY = DeterministicMath.FloorDiv(centreTileY, PointOfInterestResolver.SiteSize);
        ulong hash = SpatialHash.Hash(seed ^ Salt, 0, 0);
        long step = Units[(int)(hash % (ulong)Units.Length)];
        long shift = (long)((hash >> 32) % Count);
        long number = ((step * (siteX + ((long)RowStep * siteY))) + shift) % Count;
        return (int)(number < 0 ? number + Count : number);
    }

    // The numbers below 48 without a common divisor with it: each gives every name its turn.
    private static ReadOnlySpan<byte> Units => [1, 5, 7, 11, 13, 17, 19, 23, 25, 29, 31, 35, 37, 41, 43, 47];
}
