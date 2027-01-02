// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using System.IO;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>
/// The five kinds of mine, as <c>mines.json</c> tells them (ADR-194). The server and every client read the same copy,
/// so that both lay a mine out alike.
/// </summary>
public sealed class MineCatalog
{
    /// <summary>Manifest resource name of the embedded <c>mines.json</c>.</summary>
    public const string EmbeddedResourceName = "Carbon.Maps.Caverns.mines.json";

    /// <summary>The zone tier at which a mine's traps are at their worst.</summary>
    public const int LastTier = 3;

    private static readonly Lazy<MineCatalog> s_shipped = new(ReadEmbedded);

    private readonly ImmutableArray<MineRow> _rows;
    private readonly ImmutableArray<MineKind> _kindOfBiome;
    private readonly ImmutableArray<MineTrap> _traps;
    private readonly float _damageFirst;
    private readonly float _damageLast;
    private readonly float _densityLast;

    internal MineCatalog(
        ImmutableArray<MineRow> rows,
        ImmutableArray<MineKind> kindOfBiome,
        ImmutableArray<MineTrap> traps,
        (float First, float Last) damage,
        float densityLast,
        int motherlodeChancePercent,
        int chamberCacheChancePercent)
    {
        this.ChamberCacheChancePercent = chamberCacheChancePercent;
        this.MotherlodeChancePercent = motherlodeChancePercent;
        _rows = rows;
        _kindOfBiome = kindOfBiome;
        _traps = traps;
        (_damageFirst, _damageLast) = damage;
        _densityLast = densityLast;
    }

    /// <summary>Gets how many of a hundred mines of a band with motherlodes have one (ADR-194 D7).</summary>
    public int MotherlodeChancePercent { get; }

    /// <summary>Gets how many of a hundred hidden chambers hold a miner's cache (ADR-228 D11).</summary>
    public int ChamberCacheChancePercent { get; }

    /// <summary>Gets the shipped table.</summary>
    public static MineCatalog Shipped => s_shipped.Value;

    /// <summary>Gets the rows, in the order of <see cref="MineKind"/>.</summary>
    public ImmutableArray<MineRow> Rows => _rows;

    /// <summary>Gets the floor traps there are.</summary>
    public ImmutableArray<MineTrap> Traps => _traps;

    /// <summary>Gets the row of a kind.</summary>
    public MineRow this[MineKind kind] => _rows[(int)kind];

    /// <summary>Gets the kind of the mine under a land; a land that holds no entrance counts as stone.</summary>
    public MineKind KindOf(BiomeKind surface) => _kindOfBiome[(int)surface];

    /// <summary>Gets the share of the victim's full health a trap of damage one takes at a tier.</summary>
    public float TrapDamageShare(int tier) => Between(_damageFirst, _damageLast, tier);

    /// <summary>Gets how much thicker traps lie at a tier than in the first land.</summary>
    public float TrapDensity(int tier) => Between(1f, _densityLast, tier);

    /// <summary>Looks up what a trap does.</summary>
    public bool TryGetTrap(MapPropKind prop, out MineTrap trap)
    {
        foreach (MineTrap candidate in _traps)
        {
            if (candidate.Prop == prop)
            {
                trap = candidate;
                return true;
            }
        }

        trap = default;
        return false;
    }

    private static float Between(float first, float last, int tier) =>
        first + ((last - first) * Math.Clamp(tier, 0, LastTier) / LastTier);

    private static MineCatalog ReadEmbedded()
    {
        using Stream stream = typeof(MineCatalog).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException("Embedded default config 'mines.json' is missing.");
        using StreamReader reader = new(stream);
        return MineCompiler.Compile(reader.ReadToEnd());
    }
}
