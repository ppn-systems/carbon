// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>Fisher-Yates shuffle driven by a building's seed: the same seed gives the same order.</summary>
internal static class SeededShuffle
{
    /// <summary>Shuffles <paramref name="list"/> in place.</summary>
    /// <param name="list">Items to shuffle.</param>
    /// <param name="rng">The building's random, advanced by one draw per item after the first.</param>
    public static void Apply<T>(List<T> list, ref DeterministicRandom rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
