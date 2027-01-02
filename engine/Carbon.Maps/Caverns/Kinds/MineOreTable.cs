// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>The ores of one kind of mine in one band of tiers, with their shares of the whole.</summary>
public sealed class MineOreTable
{
    private readonly ImmutableArray<MapPropKind> _ores;
    private readonly ImmutableArray<float> _upTo;

    internal MineOreTable(int minTier, ImmutableArray<MapPropKind> ores, ImmutableArray<float> shares, MapPropKind motherlode,
        int chamberChancePercent, MapPropKind chamberOre)
    {
        this.ChamberChancePercent = chamberChancePercent;
        this.ChamberOre = chamberOre;
        this.MinTier = minTier;
        this.Motherlode = motherlode;
        _ores = ores;
        this.Shares = shares;
        ImmutableArray<float>.Builder upTo = ImmutableArray.CreateBuilder<float>(shares.Length);
        float total = 0f;
        foreach (float share in shares)
        {
            total += share;
            upTo.Add(total);
        }

        _upTo = upTo.MoveToImmutable();
    }

    /// <summary>Gets the lowest tier this table serves.</summary>
    public int MinTier { get; }

    /// <summary>Gets the ore of the motherlode of a mine of this band (ADR-194 D7); none when it has none.</summary>
    public MapPropKind Motherlode { get; }

    /// <summary>Gets how many of a hundred mines of this band have a chamber behind a cracked wall (ADR-228 D11).</summary>
    public int ChamberChancePercent { get; }

    /// <summary>Gets the best ore of the band, which a hidden chamber may hold.</summary>
    public MapPropKind ChamberOre { get; }

    /// <summary>Gets the ores, in the order of their shares.</summary>
    public ImmutableArray<MapPropKind> Ores => _ores;

    /// <summary>Gets the share of each ore; they sum to one.</summary>
    public ImmutableArray<float> Shares { get; }

    /// <summary>Picks the ore of a roll in <c>[0, 1)</c>.</summary>
    public MapPropKind Pick(float roll)
    {
        ReadOnlySpan<float> upTo = _upTo.AsSpan();
        for (int i = 0; i < upTo.Length - 1; i++)
        {
            if (roll < upTo[i])
            {
                return _ores[i];
            }
        }

        return _ores[upTo.Length - 1];
    }
}
