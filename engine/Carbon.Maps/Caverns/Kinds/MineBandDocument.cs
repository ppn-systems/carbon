// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>The ores of the mines of one band of tiers, with their weights.</summary>
internal sealed class MineBandDocument
{
    public int MinTier { get; init; }

    public Dictionary<string, float>? Ores { get; init; }
}
