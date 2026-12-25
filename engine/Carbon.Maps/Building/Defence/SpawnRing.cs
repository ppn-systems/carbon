// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Math;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Building.Defence;

/// <summary>The ring around a guard post that monsters appear on (ADR-096).</summary>
public static class SpawnRing
{
    private const int Attempts = 32;

    /// <summary>
    /// Draws tiles of the ring until one is open: an angle and a distance per attempt. After the last attempt the tile
    /// drawn last is taken as it is.
    /// </summary>
    public static (int X, int Y) Pick(DefenceRules rules, int postX, int postY, ref DeterministicRandom random, Func<int, int, bool> isOpen)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(isOpen);
        int tileX = postX;
        int tileY = postY;
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            float angle = random.NextFloat() * MathF.Tau;
            float distance = rules.SpawnMinTiles + (random.NextFloat() * (rules.SpawnMaxTiles - rules.SpawnMinTiles));
            tileX = postX + (int)MathF.Round(DeterministicMath.Cos(angle) * distance);
            tileY = postY + (int)MathF.Round(DeterministicMath.Sin(angle) * distance);
            if (isOpen(tileX, tileY))
            {
                break;
            }
        }

        return (tileX, tileY);
    }
}
