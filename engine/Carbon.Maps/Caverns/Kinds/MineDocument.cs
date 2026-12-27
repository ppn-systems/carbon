// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>The data of <c>mines.json</c>: what the five kinds of mine hold (ADR-194).</summary>
internal sealed class MineDocument
{
    public int Version { get; init; }

    public float TrapDamageFirstLand { get; init; }

    public float TrapDamageLastLand { get; init; }

    public float TrapDensityLastLand { get; init; }

    public float FavourFactor { get; init; }

    public List<MineBandDocument>? Bands { get; init; }

    public List<MineTrapDocument>? Traps { get; init; }

    public List<MineRowDocument>? Kinds { get; init; }
}

/// <summary>The ores of the mines of one band of tiers, with their weights.</summary>
internal sealed class MineBandDocument
{
    public int MinTier { get; init; }

    public Dictionary<string, float>? Ores { get; init; }
}

/// <summary>What a floor trap does to who steps on it.</summary>
internal sealed class MineTrapDocument
{
    public string? Prop { get; init; }

    public string? Status { get; init; }

    public float Seconds { get; init; }

    /// <summary>The share of the tier's trap damage this trap takes.</summary>
    public float Damage { get; init; }
}

/// <summary>One kind of mine.</summary>
internal sealed class MineRowDocument
{
    public string? Id { get; init; }

    public List<string>? Biomes { get; init; }

    /// <summary>One favoured ore for each band.</summary>
    public List<string>? Favours { get; init; }

    public List<MineReplaceDocument>? Replaces { get; init; }

    public List<MineScatterDocument>? Scatter { get; init; }

    public List<MineRowTrapDocument>? Traps { get; init; }

    /// <summary>The weight a species gains in this kind's mines, over what every mine gives it.</summary>
    public Dictionary<string, float>? Monsters { get; init; }
}

/// <summary>An ore this kind shows in place of another.</summary>
internal sealed class MineReplaceDocument
{
    public string? From { get; init; }

    public string? To { get; init; }

    public int MinTier { get; init; }
}

/// <summary>Something lying about a kind's floor.</summary>
internal sealed class MineScatterDocument
{
    public string? Prop { get; init; }

    public float Chance { get; init; }

    public bool NearWall { get; init; }
}

/// <summary>How often a kind lays one trap, in the first land.</summary>
internal sealed class MineRowTrapDocument
{
    public string? Prop { get; init; }

    public float Chance { get; init; }
}
