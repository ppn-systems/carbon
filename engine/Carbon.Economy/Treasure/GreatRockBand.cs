// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Treasure;

/// <summary>What the great rocks of one band of strength may hold (ADR-228 D3).</summary>
public sealed class GreatRockBand
{
    private readonly int _totalWeight;

    internal GreatRockBand(int minTier, ImmutableArray<GreatRockContent> contents, GreatRockContent fallback)
    {
        this.MinTier = minTier;
        this.Contents = contents;
        this.Fallback = fallback;
        foreach (GreatRockContent content in contents)
        {
            _totalWeight += content.Weight;
        }
    }

    /// <summary>Gets the lowest zone tier the band serves.</summary>
    public int MinTier { get; }

    /// <summary>Gets the things one of which a rock holds.</summary>
    public ImmutableArray<GreatRockContent> Contents { get; }

    /// <summary>Gets what a rock gives when no monster can come out of it.</summary>
    public GreatRockContent Fallback { get; }

    /// <summary>Gets the sum of the weights of <see cref="Contents"/>.</summary>
    public int TotalWeight => _totalWeight;

    /// <summary>Draws what one rock holds.</summary>
    public GreatRockContent Roll(ref DeterministicRandom random)
    {
        WeightedPick pick = WeightedPick.Draw(_totalWeight, ref random);
        foreach (GreatRockContent content in this.Contents)
        {
            if (pick.Takes(content.Weight))
            {
                return content;
            }
        }

        return default;
    }
}
