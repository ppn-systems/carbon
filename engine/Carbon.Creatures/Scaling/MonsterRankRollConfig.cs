// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// One rank roll: each chance is tested in order on what is left of the roll, and <see cref="Fallback"/> wins when
/// none hits.
/// </summary>
public sealed record MonsterRankRollConfig
{
    /// <summary>Gets the chances, tested in order.</summary>
    [JsonInclude]
    public IReadOnlyList<MonsterRankChanceConfig> Chances { get; internal set; } = [];

    /// <summary>Gets the rank when no chance hits.</summary>
    public MonsterRank Fallback { get; init; }
}
