// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Collections.Immutable;
using Carbon.Maps.Biomes;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>Everything one kind of mine holds (ADR-194 D3).</summary>
public sealed class MineRow
{
    private readonly ImmutableArray<MineOreTable> _ores;

    internal MineRow(
        MineKind kind,
        ImmutableArray<BiomeKind> biomes,
        ImmutableArray<MineOreTable> ores,
        ImmutableArray<MineScatter> scatter,
        ImmutableArray<MineScatter> traps,
        IReadOnlyDictionary<string, float> monsters)
    {
        this.Kind = kind;
        this.Biomes = biomes;
        _ores = ores;
        this.Scatter = scatter;
        this.Traps = traps;
        this.Monsters = monsters;
    }

    /// <summary>Gets the kind this row is of.</summary>
    public MineKind Kind { get; }

    /// <summary>Gets the lands this kind lies under.</summary>
    public ImmutableArray<BiomeKind> Biomes { get; }

    /// <summary>Gets what lies about the floor, apart from ore and traps.</summary>
    public ImmutableArray<MineScatter> Scatter { get; }

    /// <summary>Gets the traps of this kind and how often each lies in the first land.</summary>
    public ImmutableArray<MineScatter> Traps { get; }

    /// <summary>Gets the weight species gain here over what every mine gives them, by monster id.</summary>
    public IReadOnlyDictionary<string, float> Monsters { get; }

    /// <summary>Gets the ore table of a tier.</summary>
    public MineOreTable OresAt(int tier)
    {
        for (int i = _ores.Length - 1; i > 0; i--)
        {
            if (tier >= _ores[i].MinTier)
            {
                return _ores[i];
            }
        }

        return _ores[0];
    }

    /// <summary>Gets the ore tables of every band.</summary>
    public ImmutableArray<MineOreTable> Bands => _ores;
}
