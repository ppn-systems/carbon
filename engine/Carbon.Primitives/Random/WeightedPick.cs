// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Primitives.Random;

/// <summary>
/// One pick of an entry by its weight: a number below the total of the weights, which the entries then use up in their
/// order. The caller walks its own entries, so no table is built and nothing is allocated, and what a caller leaves out
/// of the total it leaves out of the walk.
/// </summary>
public struct WeightedPick
{
    private int _left;

    /// <summary>Initializes a new instance of the <see cref="WeightedPick"/> struct.</summary>
    /// <param name="roll">The number to walk down, from zero to below the total of the weights.</param>
    public WeightedPick(int roll) => _left = roll;

    /// <summary>Draws a pick, with exactly one number of <paramref name="random"/>.</summary>
    /// <param name="totalWeight">The total of the weights to be walked; above zero.</param>
    /// <param name="random">Roll stream.</param>
    /// <returns>The pick.</returns>
    public static WeightedPick Draw(int totalWeight, ref DeterministicRandom random) => new(random.NextInt(0, totalWeight));

    /// <summary>
    /// Whether the next entry, of this weight, is the picked one. Offer the entries in order and stop at the first that
    /// is taken.
    /// </summary>
    /// <param name="weight">The entry's weight; not negative. An entry of weight zero is never taken.</param>
    /// <returns><see langword="true"/> when the pick falls on this entry.</returns>
    public bool Takes(int weight)
    {
        _left -= weight;
        return _left < 0;
    }
}
