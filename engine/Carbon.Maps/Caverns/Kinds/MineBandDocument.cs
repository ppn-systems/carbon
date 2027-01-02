// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>The ores of the mines of one band of tiers, with their weights.</summary>
internal sealed class MineBandDocument
{
    public int MinTier { get; init; }

    public Dictionary<string, float>? Ores { get; init; }

    /// <summary>Gets the ore of the motherlodes of this band; none when a band's mines have none.</summary>
    public string? Motherlode { get; init; }

    /// <summary>Gets how many of a hundred mines of this band have a chamber behind a cracked wall (ADR-228 D11).</summary>
    public int ChamberChancePercent { get; init; }

    /// <summary>Gets the best ore of the band, which a hidden chamber may hold.</summary>
    public string? ChamberOre { get; init; }
}
