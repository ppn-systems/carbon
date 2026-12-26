// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Underground;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// Where the landmarks of a cave stand: one to a square of 24 tiles, on the longest tall wall of the square that faces
/// south and is four tiles long or more. A pure function of which tiles are rock, so it is the same whatever is baked first.
/// </summary>
internal static class CaveLandmarks
{
    /// <summary>The side of a square that holds at most one landmark, in tiles.</summary>
    public const int Square = 24;

    /// <summary>The shortest wall that takes one, and how wide the landmark is.</summary>
    public const int Width = 4;

    private const uint KindSalt = 43u;

    /// <summary>Finds the landmark of a square of the tile grid.</summary>
    /// <param name="squareX">Column of the square.</param>
    /// <param name="squareY">Row of the square.</param>
    /// <param name="isRock">Whether a tile is rock.</param>
    /// <param name="landmark">The landmark.</param>
    public static bool TryFind<TRock>(int squareX, int squareY, in TRock isRock, out CaveLandmark landmark)
        where TRock : struct, IRockMap
    {
        int left = squareX * Square;
        int top = squareY * Square;
        int best = 0;
        int bestX = 0;
        int bestY = 0;
        for (int y = top; y < top + Square; y++)
        {
            int run = 0;
            for (int x = left; x < left + Square; x++)
            {
                run = isRock.IsRock(x, y) && !isRock.IsRock(x, y + 1) && isRock.IsRock(x, y - 1) ? run + 1 : 0;
                if (run > best)
                {
                    best = run;
                    bestX = x - run + 1;
                    bestY = y;
                }
            }
        }

        if (best < Width)
        {
            landmark = default;
            return false;
        }

        CaveLandmarkKind kind = (CaveLandmarkKind)(CellHash.Of(squareX, squareY, KindSalt) % 4u);
        landmark = new CaveLandmark(kind, bestX + ((best - Width) / 2), bestY, Width);
        return true;
    }
}
