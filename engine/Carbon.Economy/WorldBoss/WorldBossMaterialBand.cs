// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Economy.WorldBoss;

/// <summary>Materials of one stage range.</summary>
public sealed class WorldBossMaterialBand
{
    /// <summary>Lowest player stage of the band.</summary>
    public int MinStage { get; init; }

    /// <summary>Item codes, rolled evenly.</summary>
    [JsonInclude]
    public IReadOnlyList<string> Items { get; internal set; } = [];
}
